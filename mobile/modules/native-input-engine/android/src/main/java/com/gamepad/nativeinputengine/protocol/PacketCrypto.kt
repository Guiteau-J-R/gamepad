package com.gamepad.nativeinputengine.protocol

import javax.crypto.AEADBadTagException
import javax.crypto.Cipher
import javax.crypto.spec.IvParameterSpec
import javax.crypto.spec.SecretKeySpec

/**
 * ChaCha20-Poly1305 protection of UDP packets (PROTOCOL.md §2.3): header in clear as associated data,
 * payload encrypted in place, 16-byte tag at the end. Not thread-safe: use one instance per thread.
 */
class PacketCrypto(key: ByteArray) {
  init {
    require(key.size == KEY_SIZE) { "key must be $KEY_SIZE bytes" }
  }

  private val keySpec = SecretKeySpec(key.copyOf(), "ChaCha20")
  private val cipher: Cipher = newCipher()
  private val nonce = ByteArray(12)

  /** Encrypts [packet] (header ‖ plaintext payload ‖ tag space) in place. */
  fun seal(packet: ByteArray, length: Int = packet.size) {
    cipher.init(Cipher.ENCRYPT_MODE, keySpec, IvParameterSpec(nonceFor(packet)))
    cipher.updateAAD(packet, 0, ProtocolV1.HEADER_SIZE)
    val sealed = cipher.doFinal(packet, ProtocolV1.HEADER_SIZE, length - ProtocolV1.HEADER_SIZE - ProtocolV1.TAG_SIZE)
    System.arraycopy(sealed, 0, packet, ProtocolV1.HEADER_SIZE, sealed.size)
  }

  /** Verifies and decrypts [packet] in place. Returns false if it is not authentic. */
  fun open(packet: ByteArray, length: Int = packet.size): Boolean {
    if (length < ProtocolV1.HEADER_SIZE + ProtocolV1.TAG_SIZE) return false
    return try {
      cipher.init(Cipher.DECRYPT_MODE, keySpec, IvParameterSpec(nonceFor(packet)))
      cipher.updateAAD(packet, 0, ProtocolV1.HEADER_SIZE)
      val plain = cipher.doFinal(packet, ProtocolV1.HEADER_SIZE, length - ProtocolV1.HEADER_SIZE)
      System.arraycopy(plain, 0, packet, ProtocolV1.HEADER_SIZE, plain.size)
      true
    } catch (e: AEADBadTagException) {
      false
    }
  }

  /** Nonce = session (u32 LE) ‖ type (u8) ‖ 00 00 00 ‖ seq (u32 LE). */
  private fun nonceFor(packet: ByteArray): ByteArray {
    nonce.fill(0)
    System.arraycopy(packet, 2, nonce, 0, 4)
    nonce[4] = packet[1]
    System.arraycopy(packet, 6, nonce, 8, 4)
    return nonce
  }

  companion object {
    const val KEY_SIZE = 32

    /** Android (Conscrypt) and the desktop JDK name the cipher differently. */
    private fun newCipher(): Cipher =
      try {
        Cipher.getInstance("ChaCha20/Poly1305/NoPadding")
      } catch (e: Exception) {
        Cipher.getInstance("ChaCha20-Poly1305")
      }
  }
}
