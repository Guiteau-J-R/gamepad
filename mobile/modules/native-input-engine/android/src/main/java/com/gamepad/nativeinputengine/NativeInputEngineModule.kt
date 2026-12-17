package com.gamepad.nativeinputengine

import com.gamepad.nativeinputengine.protocol.InputState
import com.gamepad.nativeinputengine.protocol.ProtocolV1
import com.gamepad.nativeinputengine.protocol.StatePacketCodec
import expo.modules.kotlin.modules.Module
import expo.modules.kotlin.modules.ModuleDefinition

/**
 * JS bridge of the native input engine. In play mode, touch capture and UDP sending run entirely
 * in native code (spec §4.4); JS only configures the engine and receives visual-feedback events.
 *
 * Phase 0: protocol constants and a debug encoder. Phase 2 adds the UDP sender and Wi-Fi lock,
 * Phase 3 the touch-capture view.
 */
class NativeInputEngineModule : Module() {
  override fun definition() = ModuleDefinition {
    Name("NativeInputEngine")

    Constant("protocolVersion") { ProtocolV1.VERSION }
    Constant("packetSize") { ProtocolV1.PACKET_SIZE }

    /** Debug helper: encodes a state packet and returns it as lowercase hex. */
    Function("encodeStatePacketHex") { session: Double, seq: Double, keys: List<Int>, buttons: Int,
                                       moveX: Int, moveY: Int ->
      val state = InputState().apply {
        keys.forEach { setKey(it, true) }
        this.buttons = buttons
        addMove(moveX, moveY)
      }
      StatePacketCodec.encode(session.toLong(), seq.toLong(), state)
        .joinToString("") { "%02x".format(it) }
    }
  }
}
