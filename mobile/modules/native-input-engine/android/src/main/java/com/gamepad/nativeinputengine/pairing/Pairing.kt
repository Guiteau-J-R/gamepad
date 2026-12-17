package com.gamepad.nativeinputengine.pairing

import java.security.MessageDigest
import javax.crypto.Mac
import javax.crypto.SecretKeyFactory
import javax.crypto.spec.PBEKeySpec
import javax.crypto.spec.SecretKeySpec

/** Pairing code normalization and proofs (PROTOCOL.md §4.1). */
object Pairing {
  const val ALPHABET = "0123456789ABCDEFGHJKMNPQRSTVWXYZ"
  const val ITERATIONS = 100_000
  const val NONCE_SIZE = 16

  /** Uppercase, without '-' and spaces, O→0, I/L→1; null if not a valid 8-character code. */
  fun normalize(input: String?): String? {
    if (input == null) return null
    val sb = StringBuilder()
    for (raw in input) {
      var c = raw.uppercaseChar()
      when (c) {
        '-', ' ' -> continue
        'O' -> c = '0'
        'I', 'L' -> c = '1'
      }
      if (c !in ALPHABET) return null
      sb.append(c)
    }
    return if (sb.length == 8) sb.toString() else null
  }

  fun deriveKey(normalizedCode: String, pcNonce: ByteArray): ByteArray {
    val salt = "gamepad-pair-v1".toByteArray(Charsets.US_ASCII) + pcNonce
    val spec = PBEKeySpec(normalizedCode.toCharArray(), salt, ITERATIONS, 256)
    return SecretKeyFactory.getInstance("PBKDF2WithHmacSHA256").generateSecret(spec).encoded
  }

  fun proof(key: ByteArray, role: String, fingerprint: ByteArray, phoneNonce: ByteArray, pcNonce: ByteArray, deviceId: String): ByteArray {
    require(role == "phone" || role == "pc")
    val mac = Mac.getInstance("HmacSHA256")
    mac.init(SecretKeySpec(key, "HmacSHA256"))
    mac.update(role.toByteArray(Charsets.US_ASCII))
    mac.update(fingerprint)
    mac.update(phoneNonce)
    mac.update(pcNonce)
    mac.update(deviceId.toByteArray(Charsets.UTF_8))
    return mac.doFinal()
  }

  fun verify(expected: ByteArray, actual: ByteArray): Boolean = MessageDigest.isEqual(expected, actual)
}
