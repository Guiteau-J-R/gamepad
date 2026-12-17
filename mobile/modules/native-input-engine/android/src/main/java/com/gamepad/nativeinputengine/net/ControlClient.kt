package com.gamepad.nativeinputengine.net

import com.gamepad.nativeinputengine.pairing.Pairing
import java.io.BufferedReader
import java.io.Closeable
import java.io.InputStreamReader
import java.io.OutputStreamWriter
import java.net.InetSocketAddress
import java.net.Socket
import java.security.MessageDigest
import java.security.SecureRandom
import java.security.cert.CertificateException
import java.security.cert.X509Certificate
import java.util.Base64
import javax.net.ssl.SSLContext
import javax.net.ssl.SSLSocket
import javax.net.ssl.X509TrustManager
import org.json.JSONObject

/** An error sent by the PC (PROTOCOL.md §4.4) or detected locally. */
class ControlException(val code: String, message: String) : Exception(message)

data class PcHello(val pcId: String, val pcName: String)

data class SessionStart(val session: Long, val udpPort: Int, val key: ByteArray)

data class KeyboardLayout(val name: String, val labels: Map<Int, String>)

/**
 * TLS control channel client (PROTOCOL.md §4). Blocking: call from a background thread.
 * With [pinnedFingerprint] the TLS handshake fails unless the PC's certificate matches it.
 */
class ControlClient private constructor(
  private val socket: SSLSocket,
  /** SHA-256 of the certificate the PC presented. */
  val fingerprint: ByteArray,
) : Closeable {
  private val reader = BufferedReader(InputStreamReader(socket.inputStream, Charsets.UTF_8))
  private val writer = OutputStreamWriter(socket.outputStream, Charsets.UTF_8)
  private val writeLock = Any()

  fun hello(deviceId: String, deviceName: String): PcHello {
    send(JSONObject().put("type", "hello").put("protocol", PROTOCOL).put("deviceId", deviceId).put("deviceName", deviceName))
    val reply = expect("hello")
    return PcHello(reply.optString("pcId"), reply.optString("pcName"))
  }

  /** Pairs with [code]; returns the device token. Verifies the PC's proof against the observed certificate. */
  fun pair(code: String, deviceId: String): ByteArray {
    val normalized = Pairing.normalize(code) ?: throw ControlException("invalid_code", "The pairing code must have 8 characters")
    val phoneNonce = ByteArray(Pairing.NONCE_SIZE).also { random.nextBytes(it) }
    send(JSONObject().put("type", "pair_request").put("nonce", b64(phoneNonce)))
    val pcNonce = unb64(expect("pair_challenge").getString("nonce"))
    val key = Pairing.deriveKey(normalized, pcNonce)
    send(JSONObject().put("type", "pair_proof").put("proof", b64(Pairing.proof(key, "phone", fingerprint, phoneNonce, pcNonce, deviceId))))
    val result = expect("pair_result")
    val expected = Pairing.proof(key, "pc", fingerprint, phoneNonce, pcNonce, deviceId)
    if (!Pairing.verify(expected, unb64(result.getString("proof")))) {
      throw ControlException("pc_proof_invalid", "The PC could not prove it knows the code: possible interception")
    }
    return unb64(result.getString("deviceToken"))
  }

  /** Authenticates; returns the session parameters and the PC's keyboard layout. */
  fun auth(deviceToken: ByteArray): Pair<SessionStart, KeyboardLayout> {
    send(JSONObject().put("type", "auth").put("deviceToken", b64(deviceToken)))
    val start = expect("session_start")
    val session = SessionStart(start.getLong("session"), start.getInt("udpPort"), unb64(start.getString("key")))
    val layoutJson = expect("keyboard_layout")
    val labels = mutableMapOf<Int, String>()
    val obj = layoutJson.optJSONObject("labels")
    obj?.keys()?.forEach { k -> k.toIntOrNull()?.let { labels[it] = obj.getString(k) } }
    return session to KeyboardLayout(layoutJson.optString("name"), labels)
  }

  /** Blocks until the PC closes the session (bye or connection lost). Returns the reason. */
  fun awaitClose(): String {
    socket.soTimeout = 0
    return try {
      while (true) {
        val msg = read() ?: return "connection_closed"
        when (msg.optString("type")) {
          "bye" -> return "bye"
          "error" -> return msg.optString("code", "error")
        }
      }
      @Suppress("UNREACHABLE_CODE")
      "connection_closed"
    } catch (e: Exception) {
      "connection_lost"
    }
  }

  fun bye() {
    try {
      send(JSONObject().put("type", "bye"))
    } catch (_: Exception) {
    }
  }

  override fun close() {
    try {
      socket.close()
    } catch (_: Exception) {
    }
  }

  private fun send(json: JSONObject) {
    synchronized(writeLock) {
      writer.write(json.toString())
      writer.write("\n")
      writer.flush()
    }
  }

  private fun read(): JSONObject? {
    val line = reader.readLine() ?: return null
    return JSONObject(line)
  }

  private fun expect(type: String): JSONObject {
    val msg = read() ?: throw ControlException("connection_closed", "The PC closed the connection")
    val actual = msg.optString("type")
    if (actual == "error") throw ControlException(msg.optString("code", "error"), msg.optString("message"))
    if (actual != type) throw ControlException("bad_message", "Expected $type, got $actual")
    return msg
  }

  private class PinningTrustManager(private val pinned: ByteArray?) : X509TrustManager {
    @Volatile var observed: ByteArray? = null

    override fun checkServerTrusted(chain: Array<out X509Certificate>, authType: String?) {
      val fp = MessageDigest.getInstance("SHA-256").digest(chain[0].encoded)
      if (pinned != null && !MessageDigest.isEqual(fp, pinned)) {
        throw CertificateException("Certificate fingerprint does not match the paired PC")
      }
      observed = fp
    }

    override fun checkClientTrusted(chain: Array<out X509Certificate>, authType: String?) =
      throw CertificateException("not a server")

    override fun getAcceptedIssuers(): Array<X509Certificate> = emptyArray()
  }

  companion object {
    const val PROTOCOL = 1
    private val random = SecureRandom()

    /**
     * Opens the TLS connection. Without [pinnedFingerprint] any certificate is accepted and recorded
     * (manual pairing: the pairing proofs then detect interception).
     */
    fun connect(host: String, port: Int, pinnedFingerprint: ByteArray?, timeoutMs: Int = 5000): ControlClient {
      val trust = PinningTrustManager(pinnedFingerprint)
      val context = SSLContext.getInstance("TLS").apply { init(null, arrayOf(trust), null) }
      val raw = Socket()
      try {
        raw.connect(InetSocketAddress(host, port), timeoutMs)
        raw.tcpNoDelay = true
        raw.soTimeout = 30_000
        val ssl = context.socketFactory.createSocket(raw, host, port, true) as SSLSocket
        try {
          ssl.startHandshake()
        } catch (e: javax.net.ssl.SSLHandshakeException) {
          if (e.cause is CertificateException || e.message?.contains("fingerprint") == true) {
            throw ControlException("certificate_mismatch", "This is not the PC you paired with (certificate changed)")
          }
          throw e
        }
        return ControlClient(ssl, trust.observed ?: throw ControlException("certificate_missing", "No certificate"))
      } catch (e: Exception) {
        raw.close()
        throw e
      }
    }

    fun b64(bytes: ByteArray): String = Base64.getEncoder().encodeToString(bytes)

    fun unb64(s: String): ByteArray = Base64.getDecoder().decode(s)

    fun hex(bytes: ByteArray): String = bytes.joinToString("") { "%02x".format(it) }

    fun unhex(s: String): ByteArray = ByteArray(s.length / 2) { s.substring(it * 2, it * 2 + 2).toInt(16).toByte() }
  }
}
