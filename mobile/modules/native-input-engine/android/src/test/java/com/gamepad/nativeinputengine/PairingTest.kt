package com.gamepad.nativeinputengine

import com.gamepad.nativeinputengine.Vectors.toHex
import com.gamepad.nativeinputengine.pairing.Pairing
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class PairingTest {
  private val v = Vectors.root.getJSONObject("pairing")

  @Test
  fun keyAndProofsMatchVector() {
    val code = Pairing.normalize(v.getString("code_display"))!!
    assertEquals(v.getString("code_normalized"), code)
    val key = Pairing.deriveKey(code, Vectors.hex(v.getString("nonce_pc")))
    assertEquals(v.getString("key"), key.toHex())

    val args = arrayOf(Vectors.hex(v.getString("fp")), Vectors.hex(v.getString("nonce_phone")), Vectors.hex(v.getString("nonce_pc")))
    val id = v.getString("device_id")
    assertEquals(v.getString("proof_phone"), Pairing.proof(key, "phone", args[0], args[1], args[2], id).toHex())
    assertEquals(v.getString("proof_pc"), Pairing.proof(key, "pc", args[0], args[1], args[2], id).toHex())
  }

  @Test
  fun normalization() {
    assertEquals("K7QM2XPA", Pairing.normalize("k7qm-2xpa"))
    assertEquals("01100000", Pairing.normalize("OIL0 0000"))
    assertNull(Pairing.normalize("K7QM2XP"))
    assertNull(Pairing.normalize("K7QM2XPU"))
  }
}
