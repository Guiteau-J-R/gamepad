package com.gamepad.nativeinputengine.net

import android.content.Context
import android.net.nsd.NsdManager
import android.net.nsd.NsdServiceInfo
import java.util.ArrayDeque

data class DiscoveredPc(val name: String, val host: String, val port: Int, val pcId: String?, val fingerprint: String?)

/** Finds GamePad companions on the local network (mDNS service _gamepad._tcp, PROTOCOL.md §1.1). */
class Discovery(
  context: Context,
  private val onFound: (DiscoveredPc) -> Unit,
  private val onLost: (String) -> Unit,
) {
  private val nsd = context.getSystemService(Context.NSD_SERVICE) as NsdManager
  private val resolveQueue = ArrayDeque<NsdServiceInfo>()
  private var resolving = false
  private var listener: NsdManager.DiscoveryListener? = null

  @Synchronized
  fun start() {
    if (listener != null) return
    val l = object : NsdManager.DiscoveryListener {
      override fun onDiscoveryStarted(serviceType: String) {}
      override fun onDiscoveryStopped(serviceType: String) {}
      override fun onStartDiscoveryFailed(serviceType: String, errorCode: Int) {
        synchronized(this@Discovery) { listener = null }
      }
      override fun onStopDiscoveryFailed(serviceType: String, errorCode: Int) {}
      override fun onServiceFound(info: NsdServiceInfo) = enqueue(info)
      override fun onServiceLost(info: NsdServiceInfo) = onLost(info.serviceName)
    }
    listener = l
    nsd.discoverServices(SERVICE_TYPE, NsdManager.PROTOCOL_DNS_SD, l)
  }

  @Synchronized
  fun stop() {
    listener?.let {
      try {
        nsd.stopServiceDiscovery(it)
      } catch (_: IllegalArgumentException) {
      }
    }
    listener = null
    resolveQueue.clear()
  }

  // Before Android 14 only one resolve may run at a time.
  @Synchronized
  private fun enqueue(info: NsdServiceInfo) {
    resolveQueue.add(info)
    resolveNext()
  }

  @Synchronized
  private fun resolveNext() {
    if (resolving) return
    val next = resolveQueue.poll() ?: return
    resolving = true
    @Suppress("DEPRECATION")
    nsd.resolveService(next, object : NsdManager.ResolveListener {
      override fun onResolveFailed(info: NsdServiceInfo, errorCode: Int) = done()

      override fun onServiceResolved(info: NsdServiceInfo) {
        @Suppress("DEPRECATION")
        val host = info.host?.hostAddress
        if (host != null) {
          val txt = info.attributes
          onFound(
            DiscoveredPc(
              name = info.serviceName,
              host = host,
              port = info.port,
              pcId = txt["id"]?.toString(Charsets.UTF_8),
              fingerprint = txt["fp"]?.toString(Charsets.UTF_8),
            ),
          )
        }
        done()
      }
    })
  }

  @Synchronized
  private fun done() {
    resolving = false
    resolveNext()
  }

  companion object {
    const val SERVICE_TYPE = "_gamepad._tcp"
  }
}
