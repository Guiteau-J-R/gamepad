package com.gamepad.nativeinputengine.protocol

/**
 * Mutable input state owned by the touch thread. Keys are a 256-bit bitmap (bit i = key index i,
 * the Windows set-1 scan code with the extended flag in bit 7). Counters are cumulative and wrap.
 */
class InputState {
  private val keyWords = LongArray(4)
  var buttons: Int = 0
    set(value) {
      require(value and ProtocolV1.BUTTONS_ALL.inv() == 0) { "reserved button bits set: $value" }
      field = value
    }
  var moveX: Int = 0
  var moveY: Int = 0
  var scrollV: Int = 0
  var scrollH: Int = 0

  fun isKeyDown(index: Int): Boolean = keyWords[word(index)] and bit(index) != 0L

  fun setKey(index: Int, down: Boolean) {
    val w = word(index)
    keyWords[w] = if (down) keyWords[w] or bit(index) else keyWords[w] and bit(index).inv()
  }

  /** Adds movement; Int arithmetic wraps exactly like the protocol's i32 counters. */
  fun addMove(dx: Int, dy: Int) {
    moveX += dx
    moveY += dy
  }

  fun addScroll(dv: Int, dh: Int) {
    scrollV += dv
    scrollH += dh
  }

  /** Releases every key and button; counters are kept (they are cumulative). */
  fun releaseAll() {
    keyWords.fill(0L)
    buttons = 0
  }

  fun keyBitmapEmpty(): Boolean = keyWords.all { it == 0L }

  internal fun keyWord(i: Int): Long = keyWords[i]

  private fun word(index: Int): Int {
    require(index in 0..255) { "key index out of range: $index" }
    return index ushr 6
  }

  private fun bit(index: Int): Long = 1L shl (index and 63)
}
