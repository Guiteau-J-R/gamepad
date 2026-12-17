package com.gamepad.nativeinputengine

import com.gamepad.nativeinputengine.Vectors.toHex
import com.gamepad.nativeinputengine.protocol.PacketCrypto
import com.gamepad.nativeinputengine.protocol.ProbePacket
import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class PacketCryptoTest {
  private val key = Vectors.hex(Vectors.root.getJSONObject("encryption").getString("key"))

  private fun encrypted(name: String): String {
    val all = Vectors.root.getJSONArray("encrypted")
    for (i in 0 until all.length()) if (all.getJSONObject(i).getString("name") == name) return all.getJSONObject(i).getString("hex")
    error("no vector $name")
  }

  @Test
  fun sealMatchesEveryEncryptedStateVector() {
    val vectors = Vectors.root.getJSONArray("vectors")
    for (i in 0 until vectors.length()) {
      val v = vectors.getJSONObject(i)
      val packet = Vectors.hex(v.getString("hex"))
      PacketCrypto(key).seal(packet)
      assertEquals(v.getString("name"), encrypted(v.getString("name")), packet.toHex())
    }
  }

  @Test
  fun openRecoversThePlaintext() {
    val v = Vectors.root.getJSONArray("vectors").getJSONObject(1)
    val packet = Vectors.hex(encrypted(v.getString("name")))
    assertTrue(PacketCrypto(key).open(packet))
    assertArrayEquals(Vectors.hex(v.getString("hex")).copyOf(59), packet.copyOf(59))
  }

  @Test
  fun probeVectorsMatch() {
    for ((name, type) in listOf("ping_1" to ProbePacket.TYPE_PING, "pong_1" to ProbePacket.TYPE_PONG)) {
      val packet = ByteArray(ProbePacket.SIZE)
      ProbePacket.write(type, 305419896, 1, 0x7766554433221100, packet)
      PacketCrypto(key).seal(packet)
      assertEquals(name, encrypted(name), packet.toHex())
      assertTrue(PacketCrypto(key).open(packet))
      assertEquals(1L to 0x7766554433221100, ProbePacket.read(packet, packet.size, type))
    }
  }

  @Test
  fun tamperedPacketIsRejected() {
    val packet = Vectors.hex(encrypted("w_shift_up_left_click_moving"))
    packet[20] = (packet[20].toInt() xor 1).toByte()
    assertFalse(PacketCrypto(key).open(packet))
  }

  @Test
  fun oneInstanceSealsManyPackets() {
    val crypto = PacketCrypto(key)
    val a = Vectors.hex(Vectors.root.getJSONArray("vectors").getJSONObject(0).getString("hex"))
    val b = a.copyOf().also { it[6] = 2 } // different seq → different nonce
    crypto.seal(a)
    crypto.seal(b)
    assertTrue(PacketCrypto(key).open(a))
    assertTrue(PacketCrypto(key).open(b))
  }
}
