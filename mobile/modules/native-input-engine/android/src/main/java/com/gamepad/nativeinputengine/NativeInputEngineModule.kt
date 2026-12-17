package com.gamepad.nativeinputengine

import android.content.Context
import android.net.wifi.WifiManager
import android.os.Build
import android.os.Process
import android.provider.Settings
import com.gamepad.nativeinputengine.engine.EngineRegistry
import com.gamepad.nativeinputengine.engine.InputEngine
import com.gamepad.nativeinputengine.net.ControlClient
import com.gamepad.nativeinputengine.net.ControlException
import com.gamepad.nativeinputengine.net.Discovery
import com.gamepad.nativeinputengine.protocol.ProtocolV1
import com.gamepad.nativeinputengine.touch.ControllerSurfaceView
import expo.modules.kotlin.exception.CodedException
import expo.modules.kotlin.modules.Module
import expo.modules.kotlin.modules.ModuleDefinition
import java.net.InetAddress
import java.util.UUID

/**
 * JS bridge of the native input engine (spec §4.4). Networking runs entirely in native code:
 * discovery, the TLS control channel, and the UDP engine. JS configures it and sends input calls;
 * in play mode the native [ControllerSurfaceView] calls the engine directly.
 */
class NativeInputEngineModule : Module() {
  private var discovery: Discovery? = null
  private var connection: Connection? = null
  private var wifiLock: WifiManager.WifiLock? = null

  private class Connection(val client: ControlClient, val engine: InputEngine, val monitor: Thread)

  private val context: Context
    get() = requireNotNull(appContext.reactContext) { "React context not available" }

  override fun definition() = ModuleDefinition {
    Name("NativeInputEngine")

    Events("onPcFound", "onPcLost", "onConnectionState", "onLatency")

    Constant("protocolVersion") { ProtocolV1.VERSION }
    Constant("packetSize") { ProtocolV1.PACKET_SIZE }

    /** Stable id of this installation, and a readable device name. */
    Function("getDeviceInfo") {
      val prefs = context.getSharedPreferences("gamepad", Context.MODE_PRIVATE)
      val id = prefs.getString("deviceId", null) ?: UUID.randomUUID().toString().also {
        prefs.edit().putString("deviceId", it).apply()
      }
      val name = Settings.Global.getString(context.contentResolver, Settings.Global.DEVICE_NAME) ?: Build.MODEL
      mapOf("deviceId" to id, "deviceName" to name)
    }

    Function("startDiscovery") {
      val d = discovery ?: Discovery(
        context,
        onFound = { pc ->
          sendEvent(
            "onPcFound",
            mapOf("name" to pc.name, "host" to pc.host, "port" to pc.port, "pcId" to pc.pcId, "fingerprint" to pc.fingerprint),
          )
        },
        onLost = { name -> sendEvent("onPcLost", mapOf("name" to name)) },
      ).also { discovery = it }
      d.start()
    }

    Function("stopDiscovery") { discovery?.stop() }

    /** Pairs with a PC. [expectedFingerprint] comes from the QR code; null for manual entry. */
    AsyncFunction("pair") { host: String, port: Int, expectedFingerprint: String?, code: String, deviceId: String, deviceName: String ->
      runControl {
        ControlClient.connect(host, port, expectedFingerprint?.let { ControlClient.unhex(it) }).use { client ->
          val pc = client.hello(deviceId, deviceName)
          val token = client.pair(code, deviceId)
          mapOf(
            "pcId" to pc.pcId,
            "pcName" to pc.pcName,
            "fingerprint" to ControlClient.hex(client.fingerprint),
            "deviceToken" to ControlClient.b64(token),
          )
        }
      }
    }

    /** Opens a session with a paired PC and starts sending input. */
    AsyncFunction("connect") { host: String, port: Int, fingerprint: String, deviceId: String, deviceName: String, deviceToken: String ->
      disconnect("replaced")
      runControl {
        val client = ControlClient.connect(host, port, ControlClient.unhex(fingerprint))
        try {
          client.hello(deviceId, deviceName)
          val (start, layout) = client.auth(ControlClient.unb64(deviceToken))
          val engine = InputEngine(
            InetAddress.getByName(host), start.udpPort, start.session, start.key,
            onLatency = { s ->
              sendEvent(
                "onLatency",
                mapOf("averageMs" to s.averageMs, "p95Ms" to s.p95Ms, "lastMs" to s.lastMs, "sent" to s.sent, "received" to s.received),
              )
            },
            threadSetup = { Process.setThreadPriority(Process.THREAD_PRIORITY_URGENT_DISPLAY) },
          )
          engine.start()
          acquireWifiLock()
          val monitor = Thread({
            val reason = client.awaitClose()
            onConnectionLost(reason)
          }, "gamepad-control")
          connection = Connection(client, engine, monitor)
          EngineRegistry.engine = engine
          monitor.start()
          sendEvent("onConnectionState", mapOf("state" to "connected"))
          mapOf(
            "session" to start.session.toDouble(),
            "layoutName" to layout.name,
            "labels" to layout.labels.mapKeys { it.key.toString() },
          )
        } catch (e: Exception) {
          client.close()
          throw e
        }
      }
    }

    Function("disconnect") { disconnect("user") }

    Function("setKey") { index: Int, down: Boolean -> connection?.engine?.setKey(index, down) }
    Function("setButton") { bit: Int, down: Boolean -> connection?.engine?.setButton(bit, down) }
    Function("move") { dx: Int, dy: Int -> connection?.engine?.move(dx, dy) }
    Function("scroll") { v: Int, h: Int -> connection?.engine?.scroll(v, h) }

    /** Play-mode touch surface; `layout` is the compiled layout JSON (see ControllerLayout). */
    View(ControllerSurfaceView::class) {
      Events("onActiveChange")
      Prop("layout") { view: ControllerSurfaceView, layout: String -> view.setLayout(layout) }
    }

    OnDestroy {
      disconnect("destroyed")
      discovery?.stop()
    }
  }

  private fun <T> runControl(block: () -> T): T =
    try {
      block()
    } catch (e: ControlException) {
      throw CodedException(e.code, e.message, e)
    } catch (e: java.net.ConnectException) {
      throw CodedException("unreachable", "Cannot reach the PC: is the GamePad companion running and the firewall open?", e)
    } catch (e: java.net.SocketTimeoutException) {
      throw CodedException("timeout", "The PC did not answer in time", e)
    } catch (e: java.io.IOException) {
      throw CodedException("network", e.message ?: "Network error", e)
    }

  @Synchronized
  private fun disconnect(reason: String) {
    val c = connection ?: return
    connection = null
    EngineRegistry.engine = null
    c.engine.stop()
    c.client.bye()
    c.client.close()
    releaseWifiLock()
    sendEvent("onConnectionState", mapOf("state" to "disconnected", "reason" to reason))
  }

  @Synchronized
  private fun onConnectionLost(reason: String) {
    val c = connection ?: return
    if (Thread.currentThread() !== c.monitor) return
    connection = null
    EngineRegistry.engine = null
    c.engine.stop()
    c.client.close()
    releaseWifiLock()
    sendEvent("onConnectionState", mapOf("state" to "disconnected", "reason" to reason))
  }

  /** Keeps Wi-Fi out of power save during a session (spec §2.1): low-latency mode on Android 10+. */
  private fun acquireWifiLock() {
    if (wifiLock?.isHeld == true) return
    val wifi = context.applicationContext.getSystemService(Context.WIFI_SERVICE) as WifiManager
    val mode = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
      WifiManager.WIFI_MODE_FULL_LOW_LATENCY
    } else {
      @Suppress("DEPRECATION")
      WifiManager.WIFI_MODE_FULL_HIGH_PERF
    }
    wifiLock = wifi.createWifiLock(mode, "gamepad:session").apply {
      setReferenceCounted(false)
      acquire()
    }
  }

  private fun releaseWifiLock() {
    wifiLock?.let { if (it.isHeld) it.release() }
    wifiLock = null
  }
}
