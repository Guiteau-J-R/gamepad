package com.gamepad.nativeinputengine.touch

import org.json.JSONArray
import org.json.JSONObject

/**
 * The layout as the touch surface needs it: boxes in normalized coordinates (0..1 of the surface) and
 * what each box sends. JS compiles it from the stored layout (key codes become protocol key indices).
 * Later components are drawn on top, so hit testing goes from last to first.
 */
data class ControllerLayout(val components: List<Component>, val haptics: Boolean = true) {

  sealed class Component {
    abstract val id: String
    abstract val box: Box
  }

  data class Box(val x: Float, val y: Float, val w: Float, val h: Float) {
    fun contains(nx: Float, ny: Float) = nx >= x && nx <= x + w && ny >= y && ny <= y + h
  }

  enum class KeyBehavior { HOLD, TAP, TOGGLE }

  enum class ButtonBehavior { HOLD, CLICK, DOUBLE_CLICK, TOGGLE }

  /** One key, or a combination when [keys] has several (pressed together; the PC orders modifiers first). */
  data class Key(override val id: String, override val box: Box, val keys: List<Int>, val behavior: KeyBehavior) : Component()

  /** [button] is one protocol button bit (1 left, 2 right, 4 middle, 8 button 4, 16 button 5). */
  data class MouseButton(override val id: String, override val box: Box, val button: Int, val behavior: ButtonBehavior) : Component()

  /**
   * Relative pointer. [sensitivity] multiplies the base speed; [acceleration] 0 turns acceleration off,
   * 1 doubles the speed of a fast swipe (1 dp/ms). [scroll] enables two-finger scrolling.
   */
  data class Trackpad(
    override val id: String,
    override val box: Box,
    val sensitivity: Float,
    val acceleration: Float,
    val scroll: Boolean,
  ) : Component()

  fun hitTest(nx: Float, ny: Float): Component? = components.lastOrNull { it.box.contains(nx, ny) }

  companion object {
    val EMPTY = ControllerLayout(emptyList())

    /** Parses the JSON sent by JS; throws IllegalArgumentException on invalid input. */
    fun parse(json: String): ControllerLayout {
      try {
        val root = JSONObject(json)
        val items = root.getJSONArray("components")
        val components = (0 until items.length()).map { parseComponent(items.getJSONObject(it)) }
        require(components.map { it.id }.toSet().size == components.size) { "duplicate component id" }
        return ControllerLayout(components, root.optBoolean("haptics", true))
      } catch (e: org.json.JSONException) {
        throw IllegalArgumentException("invalid layout: ${e.message}", e)
      }
    }

    private fun parseComponent(o: JSONObject): Component {
      val id = o.getString("id")
      val box = Box(
        unit(o, "x"), unit(o, "y"), unit(o, "w"), unit(o, "h"),
      )
      return when (val type = o.getString("type")) {
        "key" -> {
          val keys = o.getJSONArray("keys").toIntList()
          require(keys.isNotEmpty() && keys.all { it in 1..255 }) { "$id: bad key indices" }
          Key(id, box, keys, enumValue(o.optString("behavior", "hold")))
        }
        "mouse" -> {
          val button = o.getInt("button")
          require(button in listOf(1, 2, 4, 8, 16)) { "$id: bad button $button" }
          MouseButton(id, box, button, enumValue(o.optString("behavior", "hold")))
        }
        "trackpad" -> Trackpad(
          id, box,
          sensitivity = o.optDouble("sensitivity", 1.0).toFloat().coerceIn(0.05f, 10f),
          acceleration = o.optDouble("acceleration", 0.0).toFloat().coerceIn(0f, 4f),
          scroll = o.optBoolean("scroll", true),
        )
        else -> throw IllegalArgumentException("$id: unknown component type $type")
      }
    }

    private fun unit(o: JSONObject, name: String): Float {
      val v = o.getDouble(name).toFloat()
      require(v in 0f..1f) { "${o.optString("id")}: $name out of 0..1" }
      return v
    }

    /** "doubleClick" → DOUBLE_CLICK. */
    private inline fun <reified T : Enum<T>> enumValue(name: String): T {
      val constant = name.replace(Regex("([a-z])([A-Z])"), "$1_$2").uppercase()
      return enumValues<T>().firstOrNull { it.name == constant }
        ?: throw IllegalArgumentException("unknown behavior $name")
    }

    private fun JSONArray.toIntList() = (0 until length()).map { getInt(it) }
  }
}
