package com.gamepad.nativeinputengine.protocol

import java.nio.ByteBuffer
import java.nio.ByteOrder

/** PING / PONG packet (PROTOCOL.md §2.1): header ‖ 8-byte payload ‖ tag, 34 bytes. */
object ProbePacket {
  const val SIZE = ProtocolV1.HEADER_SIZE + 8 + ProtocolV1.TAG_SIZE
  const val TYPE_PING = 2
  const val TYPE_PONG = 3

  fun write(type: Int, session: Long, id: Long, payload: Long, out: ByteArray) {
    val b = ByteBuffer.wrap(out, 0, SIZE).order(ByteOrder.LITTLE_ENDIAN)
    b.put(ProtocolV1.VERSION.toByte())
    b.put(type.toByte())
    b.putInt(session.toInt())
    b.putInt(id.toInt())
    b.putLong(payload)
    repeat(ProtocolV1.TAG_SIZE) { b.put(0) }
  }

  /** Reads a decrypted probe; null if it is not a probe of [expectedType]. */
  fun read(packet: ByteArray, length: Int, expectedType: Int): Pair<Long, Long>? {
    if (length != SIZE || packet[0].toInt() != ProtocolV1.VERSION || packet[1].toInt() != expectedType) return null
    val b = ByteBuffer.wrap(packet, 0, SIZE).order(ByteOrder.LITTLE_ENDIAN)
    val id = b.getInt(6).toLong() and 0xFFFF_FFFFL
    return id to b.getLong(10)
  }
}
