package com.gamepad.nativeinputengine.engine

import com.gamepad.nativeinputengine.protocol.InputState
import com.gamepad.nativeinputengine.protocol.PacketCrypto
import com.gamepad.nativeinputengine.protocol.ProbePacket
import com.gamepad.nativeinputengine.protocol.ProtocolV1
import com.gamepad.nativeinputengine.protocol.StatePacketCodec
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetAddress
import java.net.SocketTimeoutException

data class LatencyStats(val averageMs: Double, val p95Ms: Double, val lastMs: Double, val sent: Int, val received: Int)

/**
 * Sends the input state to the PC (PROTOCOL.md §2.4): every 8 ms while active, every 50 ms when idle,
 * immediately on key/button changes; keeps short presses for at least 30 ms; measures RTT with PING/PONG.
 * Thread-safe: the setters may be called from any thread.
 */
class InputEngine(
  private val host: InetAddress,
  private val port: Int,
  private val session: Long,
  key: ByteArray,
  private val onLatency: (LatencyStats) -> Unit = {},
  private val threadSetup: () -> Unit = {},
) {
  private val lock = Object()
  private val state = InputState()
  private val keyPressedAt = LongArray(256)
  private val buttonPressedAt = LongArray(5)
  private val pendingKeyRelease = HashMap<Int, Long>()
  private val pendingButtonRelease = HashMap<Int, Long>()
  private var dirty = true
  private var lastMotionNs = 0L
  private var running = false

  private val sendCrypto = PacketCrypto(key)
  private val receiveCrypto = PacketCrypto(key)
  private val socket = DatagramSocket()
  private var sender: Thread? = null
  private var receiver: Thread? = null

  private val rtts = ArrayDeque<Double>()
  @Volatile private var pingsSent = 0
  @Volatile private var pongsReceived = 0

  fun start() {
    socket.connect(host, port)
    socket.soTimeout = 500
    synchronized(lock) { running = true }
    sender = Thread({ threadSetup(); sendLoop() }, "gamepad-udp-send").apply { start() }
    receiver = Thread({ receiveLoop() }, "gamepad-udp-receive").apply { isDaemon = true; start() }
  }

  /** Releases everything, tells the PC with a final empty state, and stops. */
  fun stop() {
    synchronized(lock) {
      if (!running) return
      pendingKeyRelease.clear()
      pendingButtonRelease.clear()
      state.releaseAll()
      dirty = true
      running = false
      lock.notifyAll()
    }
    sender?.join(1000)
    socket.close()
    receiver?.join(1000)
  }

  fun setKey(index: Int, down: Boolean) = synchronized(lock) {
    val now = System.nanoTime()
    if (down) {
      pendingKeyRelease.remove(index)
      if (!state.isKeyDown(index)) {
        state.setKey(index, true)
        keyPressedAt[index] = now
        markDirty()
      }
    } else if (state.isKeyDown(index) && !pendingKeyRelease.containsKey(index)) {
      val releaseAt = keyPressedAt[index] + MIN_PRESS_NS
      if (now >= releaseAt) {
        state.setKey(index, false)
        markDirty()
      } else {
        pendingKeyRelease[index] = releaseAt
        lock.notifyAll()
      }
    }
  }

  /** [bit] is a single button bit (ProtocolV1.BUTTON_*). */
  fun setButton(bit: Int, down: Boolean) = synchronized(lock) {
    val i = Integer.numberOfTrailingZeros(bit)
    require(i in 0..4 && bit == 1 shl i) { "one button bit expected: $bit" }
    val now = System.nanoTime()
    if (down) {
      pendingButtonRelease.remove(i)
      if (state.buttons and bit == 0) {
        state.buttons = state.buttons or bit
        buttonPressedAt[i] = now
        markDirty()
      }
    } else if (state.buttons and bit != 0 && !pendingButtonRelease.containsKey(i)) {
      val releaseAt = buttonPressedAt[i] + MIN_PRESS_NS
      if (now >= releaseAt) {
        state.buttons = state.buttons and bit.inv()
        markDirty()
      } else {
        pendingButtonRelease[i] = releaseAt
        lock.notifyAll()
      }
    }
  }

  fun move(dx: Int, dy: Int) = synchronized(lock) {
    if (dx == 0 && dy == 0) return
    val wasIdle = !isActive(System.nanoTime())
    state.addMove(dx, dy)
    lastMotionNs = System.nanoTime()
    if (wasIdle) markDirty() // start the 8 ms cadence now instead of waiting for the idle tick
  }

  fun scroll(v: Int, h: Int) = synchronized(lock) {
    state.addScroll(v, h)
    markDirty()
  }

  fun latency(): LatencyStats = synchronized(rtts) {
    val sorted = rtts.sorted()
    LatencyStats(
      averageMs = if (sorted.isEmpty()) 0.0 else sorted.average(),
      p95Ms = if (sorted.isEmpty()) 0.0 else sorted[((sorted.size - 1) * 0.95).toInt()],
      lastMs = rtts.lastOrNull() ?: 0.0,
      sent = pingsSent,
      received = pongsReceived,
    )
  }

  private fun markDirty() {
    dirty = true
    lock.notifyAll()
  }

  private fun isActive(now: Long) =
    !state.keyBitmapEmpty() || state.buttons != 0 || now - lastMotionNs < MOTION_ACTIVE_NS

  private fun sendLoop() {
    val packet = ByteArray(ProtocolV1.PACKET_SIZE)
    val probe = ByteArray(ProbePacket.SIZE)
    var seq = 0L
    var pingId = 0L
    var lastSent = 0L
    var lastPing = System.nanoTime()
    var finalPackets = 0

    while (true) {
      synchronized(lock) {
        while (true) {
          val now = System.nanoTime()
          applyDueReleases(now)
          if (!running) break
          val interval = if (isActive(now)) ACTIVE_NS else IDLE_NS
          var waitNs = if (dirty) 0 else lastSent + interval - now
          nextReleaseAt()?.let { waitNs = minOf(waitNs, it - now) }
          if (waitNs <= 0) break
          lock.wait(waitNs / 1_000_000, (waitNs % 1_000_000).toInt())
        }
        dirty = false
        seq++
        StatePacketCodec.write(session, seq, state, packet)
      }

      sendCrypto.seal(packet)
      send(packet)
      lastSent = System.nanoTime()

      val stopping = synchronized(lock) { !running }
      if (stopping) {
        // a second copy of the final empty state, in case the first is lost
        if (++finalPackets >= 2) return
        synchronized(lock) { dirty = true }
        continue
      }

      if (lastSent - lastPing >= PING_INTERVAL_NS) {
        lastPing = lastSent
        pingId++
        ProbePacket.write(ProbePacket.TYPE_PING, session, pingId, System.nanoTime(), probe)
        sendCrypto.seal(probe)
        send(probe)
        pingsSent++
      }
    }
  }

  private fun receiveLoop() {
    val buffer = ByteArray(256)
    val datagram = DatagramPacket(buffer, buffer.size)
    var lastReport = System.nanoTime()
    while (!socket.isClosed) {
      try {
        datagram.length = buffer.size
        socket.receive(datagram)
        if (receiveCrypto.open(buffer, datagram.length)) {
          val pong = ProbePacket.read(buffer, datagram.length, ProbePacket.TYPE_PONG)
          if (pong != null) {
            val rttMs = (System.nanoTime() - pong.second) / 1e6
            synchronized(rtts) {
              rtts.addLast(rttMs)
              while (rtts.size > 30) rtts.removeFirst()
            }
            pongsReceived++
          }
        }
      } catch (_: SocketTimeoutException) {
      } catch (_: Exception) {
        if (socket.isClosed) return
      }
      val now = System.nanoTime()
      if (now - lastReport >= 1_000_000_000L) {
        lastReport = now
        onLatency(latency())
      }
    }
  }

  private fun send(bytes: ByteArray) {
    try {
      socket.send(DatagramPacket(bytes, bytes.size))
    } catch (_: Exception) {
      // network briefly unavailable: the next packet carries the full state anyway
    }
  }

  private fun applyDueReleases(now: Long) {
    val keys = pendingKeyRelease.entries.iterator()
    while (keys.hasNext()) {
      val (index, at) = keys.next()
      if (now >= at) {
        state.setKey(index, false)
        keys.remove()
        dirty = true
      }
    }
    val buttons = pendingButtonRelease.entries.iterator()
    while (buttons.hasNext()) {
      val (i, at) = buttons.next()
      if (now >= at) {
        state.buttons = state.buttons and (1 shl i).inv()
        buttons.remove()
        dirty = true
      }
    }
  }

  private fun nextReleaseAt(): Long? =
    (pendingKeyRelease.values + pendingButtonRelease.values).minOrNull()

  companion object {
    const val ACTIVE_NS = ProtocolV1.ACTIVE_INTERVAL_MS * 1_000_000L
    const val IDLE_NS = ProtocolV1.IDLE_INTERVAL_MS * 1_000_000L
    const val MIN_PRESS_NS = ProtocolV1.MIN_PRESS_MS * 1_000_000L
    const val MOTION_ACTIVE_NS = 100_000_000L
    const val PING_INTERVAL_NS = 1_000_000_000L
  }
}
