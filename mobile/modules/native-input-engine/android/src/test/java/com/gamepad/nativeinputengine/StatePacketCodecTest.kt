package com.gamepad.nativeinputengine

import com.gamepad.nativeinputengine.protocol.InputState
import com.gamepad.nativeinputengine.protocol.ProtocolV1
import com.gamepad.nativeinputengine.protocol.StatePacketCodec
import java.io.File
import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

/** Checks the Kotlin encoder against protocol/test-vectors.json, shared with the Windows side. */
class StatePacketCodecTest {
  private fun ByteArray.hex() = joinToString("") { "%02x".format(it) }

  @Test
  fun encodesEverySharedVector() {
    val path = System.getProperty("gamepad.testVectors") ?: error("gamepad.testVectors not set")
    val vectors = JSONObject(File(path).readText()).getJSONArray("vectors")
    assertTrue(vectors.length() > 0)
    for (i in 0 until vectors.length()) {
      val v = vectors.getJSONObject(i)
      val state = InputState().apply {
        val keys = v.getJSONArray("keys")
        for (k in 0 until keys.length()) setKey(keys.getInt(k), true)
        buttons = v.getInt("buttons")
        addMove(v.getInt("move_x"), v.getInt("move_y"))
        addScroll(v.getInt("scroll_v"), v.getInt("scroll_h"))
      }
      val actual = StatePacketCodec.encode(v.getLong("session"), v.getLong("seq"), state).hex()
      assertEquals(v.getString("name"), v.getString("hex"), actual)
    }
  }

  @Test
  fun packetIs75Bytes() {
    assertEquals(75, StatePacketCodec.encode(1, 1, InputState()).size)
  }

  @Test
  fun countersWrapLikeI32() {
    val s = InputState().apply { moveX = Int.MAX_VALUE; addMove(1, 0) }
    assertEquals(Int.MIN_VALUE, s.moveX)
  }

  @Test
  fun releaseAllClearsKeysAndButtonsButKeepsCounters() {
    val s = InputState().apply {
      setKey(0x11, true); setKey(0xC8, true); buttons = ProtocolV1.BUTTON_LEFT; addMove(5, 5)
    }
    s.releaseAll()
    assertFalse(s.isKeyDown(0x11))
    assertFalse(s.isKeyDown(0xC8))
    assertEquals(0, s.buttons)
    assertEquals(5, s.moveX)
  }
}
