package com.gamepad.nativeinputengine

import com.gamepad.nativeinputengine.engine.InputEngine
import com.gamepad.nativeinputengine.protocol.PacketCrypto
import com.gamepad.nativeinputengine.protocol.ProbePacket
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetAddress
import java.net.SocketTimeoutException
import java.nio.ByteBuffer
import java.nio.ByteOrder
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

/** Runs the engine against a fake PC on localhost and checks what arrives. */
class InputEngineTest {
  private data class Received(val atNs: Long, val seq: Long, val keys: ByteArray, val buttons: Int, val moveX: Int)

  private val key = ByteArray(32) { it.toByte() }
  private val pc = DatagramSocket(0, InetAddress.getLoopbackAddress()).apply { soTimeout = 2000 }
  private val received = java.util.Collections.synchronizedList(mutableListOf<Received>())
  private val server = Thread {
    val crypto = PacketCrypto(key)
    val buf = ByteArray(256)
    while (!pc.isClosed) {
      try {
        val d = DatagramPacket(buf, buf.size)
        pc.receive(d)
        if (!crypto.open(buf, d.length)) continue
        if (buf[1].toInt() == 1) {
          val b = ByteBuffer.wrap(buf, 0, d.length).order(ByteOrder.LITTLE_ENDIAN)
          received += Received(System.nanoTime(), b.getInt(6).toLong() and 0xFFFFFFFFL, buf.copyOfRange(10, 42), buf[42].toInt(), b.getInt(43))
        } else if (buf[1].toInt() == ProbePacket.TYPE_PING) {
          val probe = ProbePacket.read(buf, d.length, ProbePacket.TYPE_PING)!!
          val pong = ByteArray(ProbePacket.SIZE)
          ProbePacket.write(ProbePacket.TYPE_PONG, 7, probe.first, probe.second, pong)
          crypto.seal(pong)
          pc.send(DatagramPacket(pong, pong.size, d.socketAddress))
        }
      } catch (_: SocketTimeoutException) {
      } catch (_: Exception) {
        if (pc.isClosed) return@Thread
      }
    }
  }.apply { start() }
  private val engine = InputEngine(InetAddress.getLoopbackAddress(), pc.localPort, 7, key).apply { start() }

  @After
  fun tearDown() {
    engine.stop()
    pc.close()
    server.join(2000)
  }

  private fun keyDown(r: Received, index: Int) = r.keys[index shr 3].toInt() and (1 shl (index and 7)) != 0

  private fun snapshot() = synchronized(received) { received.toList() }

  @Test
  fun idleRateIsAbout20Hz() {
    Thread.sleep(1000)
    val n = snapshot().size
    assertTrue("idle packets in 1 s: $n", n in 15..25)
  }

  @Test
  fun activeRateIsAbout125Hz() {
    engine.setKey(0x11, true)
    Thread.sleep(50)
    val start = snapshot().size
    Thread.sleep(1000)
    val n = snapshot().size - start
    engine.setKey(0x11, false)
    assertTrue("active packets in 1 s: $n", n in 100..135)
  }

  @Test
  fun keyChangeIsSentImmediately() {
    Thread.sleep(120) // idle: next periodic packet is up to 50 ms away
    val pressed = System.nanoTime()
    engine.setKey(0x11, true)
    Thread.sleep(30)
    val first = snapshot().first { keyDown(it, 0x11) }
    val delayMs = (first.atNs - pressed) / 1e6
    assertTrue("key reached the PC after $delayMs ms", delayMs < 10)
  }

  @Test
  fun tapIsHeldForAtLeast30ms() {
    Thread.sleep(150) // let the fake PC finish its first decrypt (crypto provider warm-up) so timestamps are accurate
    engine.setKey(0x12, true)
    engine.setKey(0x12, false) // released immediately
    Thread.sleep(120)
    // What the PC sees: the press, then the release at least 30 ms later (a few ms of slack for receive jitter)
    val packets = snapshot()
    val press = packets.indexOfFirst { keyDown(it, 0x12) }
    val release = packets.drop(press).indexOfFirst { !keyDown(it, 0x12) } + press
    assertTrue("press at $press, release at $release", press >= 0 && release > press)
    assertTrue("packets carrying the tap: ${release - press}", release - press >= 2)
    val heldMs = (packets[release].atNs - packets[press].atNs) / 1e6
    assertTrue("tap held for $heldMs ms", heldMs >= 27)
  }

  @Test
  fun movementIsCumulativeAndSequenceIncreases() {
    repeat(10) { engine.move(3, 0); Thread.sleep(5) }
    Thread.sleep(50)
    val packets = snapshot()
    assertEquals(30, packets.last().moveX)
    assertTrue(packets.zipWithNext().all { (a, b) -> b.seq > a.seq })
  }

  @Test
  fun stopSendsAnEmptyState() {
    engine.setKey(0x11, true)
    engine.setButton(1, true)
    Thread.sleep(60)
    engine.stop()
    Thread.sleep(50)
    val last = snapshot().last()
    assertTrue(!keyDown(last, 0x11))
    assertEquals(0, last.buttons)
  }

  @Test
  fun pingsMeasureRoundTrip() {
    Thread.sleep(2300)
    val stats = engine.latency()
    assertTrue("pongs: ${stats.received}", stats.received >= 1)
    assertTrue("rtt ${stats.averageMs} ms", stats.averageMs in 0.0..50.0)
  }
}
