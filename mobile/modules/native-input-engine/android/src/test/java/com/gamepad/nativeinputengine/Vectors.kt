package com.gamepad.nativeinputengine

import java.io.File
import org.json.JSONObject

object Vectors {
  val root: JSONObject by lazy {
    val path = System.getProperty("gamepad.testVectors") ?: error("gamepad.testVectors not set")
    JSONObject(File(path).readText())
  }

  fun hex(s: String): ByteArray = ByteArray(s.length / 2) { s.substring(it * 2, it * 2 + 2).toInt(16).toByte() }

  fun ByteArray.toHex() = joinToString("") { "%02x".format(it) }
}
