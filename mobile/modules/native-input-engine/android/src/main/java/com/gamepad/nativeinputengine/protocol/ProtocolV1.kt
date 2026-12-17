package com.gamepad.nativeinputengine.protocol

/** Constants of protocol v1. See protocol/PROTOCOL.md at the repo root. */
object ProtocolV1 {
  const val VERSION: Int = 1
  const val TYPE_STATE: Int = 1

  const val CONTROL_PORT: Int = 47800
  const val INPUT_PORT: Int = 47801

  const val HEADER_SIZE: Int = 10
  const val PAYLOAD_SIZE: Int = 49
  const val TAG_SIZE: Int = 16
  const val PACKET_SIZE: Int = HEADER_SIZE + PAYLOAD_SIZE + TAG_SIZE // 75

  const val KEY_BITMAP_BYTES: Int = 32

  /** Send interval while active, and while idle (presence signal). */
  const val ACTIVE_INTERVAL_MS: Long = 8
  const val IDLE_INTERVAL_MS: Long = 50

  /** Minimum time a tap stays set in the state. */
  const val MIN_PRESS_MS: Long = 30

  const val BUTTON_LEFT: Int = 1 shl 0
  const val BUTTON_RIGHT: Int = 1 shl 1
  const val BUTTON_MIDDLE: Int = 1 shl 2
  const val BUTTON_X1: Int = 1 shl 3
  const val BUTTON_X2: Int = 1 shl 4
  const val BUTTONS_ALL: Int = 0x1F
}
