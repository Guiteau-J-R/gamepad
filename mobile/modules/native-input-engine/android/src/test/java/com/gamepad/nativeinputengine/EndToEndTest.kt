package com.gamepad.nativeinputengine

import com.gamepad.nativeinputengine.engine.InputEngine
import com.gamepad.nativeinputengine.net.ControlClient
import com.gamepad.nativeinputengine.net.ControlException
import java.net.InetAddress
import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Assume.assumeTrue
import org.junit.Test

/**
 * Against a running Windows companion (GamePad.Host --log-only). Opt-in:
 *   GAMEPAD_E2E_PORT=47800 GAMEPAD_E2E_CODE=XXXX-XXXX ./gradlew :native-input-engine:testDebugUnitTest
 * Expected in the host log: KeyDown 0x11, Move 40,0, KeyUp 0x11.
 */
class EndToEndTest {
  @Test
  fun pairConnectSendAndPing() {
    val port = System.getenv("GAMEPAD_E2E_PORT")?.toIntOrNull()
    val code = System.getenv("GAMEPAD_E2E_CODE")
    assumeTrue("set GAMEPAD_E2E_PORT and GAMEPAD_E2E_CODE", port != null && code != null)
    val deviceId = "jvm-e2e-test"

    val (token, fingerprint) = ControlClient.connect("127.0.0.1", port!!, null).use { c ->
      c.hello(deviceId, "JVM end-to-end test")
      c.pair(code!!, deviceId) to c.fingerprint
    }

    // A wrong pinned fingerprint must be refused before anything is sent
    val wrong = fingerprint.copyOf().also { it[0] = (it[0].toInt() xor 1).toByte() }
    val refused = runCatching { ControlClient.connect("127.0.0.1", port, wrong) }.exceptionOrNull()
    assertEquals("certificate_mismatch", (refused as? ControlException)?.code)

    ControlClient.connect("127.0.0.1", port, fingerprint).use { c ->
      assertArrayEquals(fingerprint, c.fingerprint)
      c.hello(deviceId, "JVM end-to-end test")
      val (start, layout) = c.auth(token)
      assertTrue(layout.labels.isNotEmpty())
      val engine = InputEngine(InetAddress.getLoopbackAddress(), start.udpPort, start.session, start.key)
      engine.start()
      engine.setKey(0x11, true)
      repeat(4) { engine.move(10, 0); Thread.sleep(20) }
      Thread.sleep(1200)
      engine.setKey(0x11, false)
      Thread.sleep(100)
      val stats = engine.latency()
      engine.stop()
      c.bye()
      assertTrue("pongs from the PC: ${stats.received}", stats.received >= 1)
      println("E2E RTT over loopback: avg %.2f ms, p95 %.2f ms".format(stats.averageMs, stats.p95Ms))
    }
  }
}
