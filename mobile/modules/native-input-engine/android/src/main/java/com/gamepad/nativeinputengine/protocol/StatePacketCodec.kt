package com.gamepad.nativeinputengine.protocol

import java.nio.ByteBuffer
import java.nio.ByteOrder

/**
 * Plaintext layout of the v1 state packet (75 bytes, little-endian). Encryption of the payload and
 * the tag are applied on top of this layout (Phase 2); here the tag bytes are zeroed.
 */
object StatePacketCodec {
  /** Writes into [out] (at least 75 bytes). [session] and [seq] are u32 values held in a Long. */
  fun write(session: Long, seq: Long, state: InputState, out: ByteArray) {
    require(out.size >= ProtocolV1.PACKET_SIZE) { "buffer too small: ${out.size}" }
    require(session in 0..0xFFFF_FFFFL && seq in 0..0xFFFF_FFFFL) { "session/seq must be u32" }
    val b = ByteBuffer.wrap(out, 0, ProtocolV1.PACKET_SIZE).order(ByteOrder.LITTLE_ENDIAN)
    b.put(ProtocolV1.VERSION.toByte())
    b.put(ProtocolV1.TYPE_STATE.toByte())
    b.putInt(session.toInt())
    b.putInt(seq.toInt())
    for (i in 0 until 4) b.putLong(state.keyWord(i))
    b.put(state.buttons.toByte())
    b.putInt(state.moveX)
    b.putInt(state.moveY)
    b.putInt(state.scrollV)
    b.putInt(state.scrollH)
    repeat(ProtocolV1.TAG_SIZE) { b.put(0) }
  }

  fun encode(session: Long, seq: Long, state: InputState): ByteArray =
    ByteArray(ProtocolV1.PACKET_SIZE).also { write(session, seq, state, it) }
}
