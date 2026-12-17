package com.gamepad.nativeinputengine.touch

import com.gamepad.nativeinputengine.touch.ControllerLayout.ButtonBehavior
import com.gamepad.nativeinputengine.touch.ControllerLayout.KeyBehavior
import kotlin.math.hypot
import kotlin.math.min

/** Where the controller sends input: the UDP engine in the app, a recorder in tests. */
interface InputSink {
  fun setKey(index: Int, down: Boolean)
  fun setButton(bit: Int, down: Boolean)
  fun move(dx: Int, dy: Int)
  fun scroll(vertical: Int, horizontal: Int)
}

/** Runs a delayed action on the controller's thread (the UI thread in the app). */
fun interface Scheduler {
  fun schedule(delayMs: Long, action: () -> Unit)
}

/**
 * Turns touch pointers into input (spec §2.4–2.7). Each pointer is bound to the component under it when
 * it goes down and stays bound until it goes up, so sliding off a held key keeps it held.
 * Not thread-safe: call it from one thread.
 *
 * Coordinates are in pixels relative to the surface; [density] converts them to dp so the trackpad feels
 * the same on every screen.
 */
class TouchController(
  private val sink: InputSink,
  private val scheduler: Scheduler,
  private val onActiveChange: (Set<String>) -> Unit = {},
  private val onPress: () -> Unit = {},
) {
  private var layout = ControllerLayout.EMPTY
  private var width = 1f
  private var height = 1f
  private var density = 1f

  private val pointerTargets = HashMap<Int, ControllerLayout.Component>()
  private val componentPointers = HashMap<String, Int>() // component id → number of bound pointers
  private val toggled = HashSet<String>()
  private val keyRefs = IntArray(256)
  private val buttonRefs = IntArray(5)
  private var active: Set<String> = emptySet()
  /** Incremented on every reset, so delayed actions from before a reset are dropped. */
  private var generation = 0

  private val pads = HashMap<String, PadState>()

  private class Sample(var x: Float, var y: Float, var timeMs: Long)

  private class PadState {
    val last = HashMap<Int, Sample>()
    var remX = 0f
    var remY = 0f
    var remV = 0f
    var remH = 0f
    /** Set by a two-finger gesture; cleared when all fingers are up, so the last finger does not move the pointer. */
    var scrolling = false
  }

  fun setLayout(layout: ControllerLayout) {
    releaseAll()
    this.layout = layout
  }

  fun setSize(widthPx: Float, heightPx: Float, density: Float) {
    width = widthPx.coerceAtLeast(1f)
    height = heightPx.coerceAtLeast(1f)
    this.density = density.coerceAtLeast(0.1f)
  }

  fun pointerDown(pointer: Int, x: Float, y: Float, timeMs: Long) {
    if (pointerTargets.containsKey(pointer)) return
    val target = layout.hitTest(x / width, y / height) ?: return
    pointerTargets[pointer] = target
    val count = (componentPointers[target.id] ?: 0) + 1
    componentPointers[target.id] = count

    when (target) {
      is ControllerLayout.Trackpad -> {
        pads.getOrPut(target.id) { PadState() }.last[pointer] = Sample(x, y, timeMs)
      }
      is ControllerLayout.Key -> if (count == 1) keyDown(target)
      is ControllerLayout.MouseButton -> if (count == 1) buttonDown(target)
    }
    updateActive()
  }

  fun pointerMove(pointer: Int, x: Float, y: Float, timeMs: Long) {
    val target = pointerTargets[pointer] as? ControllerLayout.Trackpad ?: return
    val pad = pads[target.id] ?: return
    val last = pad.last[pointer] ?: return
    val dx = (x - last.x) / density
    val dy = (y - last.y) / density
    val dt = (timeMs - last.timeMs).coerceAtLeast(1L)
    last.x = x
    last.y = y
    last.timeMs = timeMs
    if (dx == 0f && dy == 0f) return

    val fingers = pad.last.size
    if (fingers >= 2 && target.scroll) {
      pad.scrolling = true
      // Natural scrolling: content follows the fingers. Each finger reports its own move, so divide.
      pad.remV += dy * SCROLL_UNITS_PER_DP / fingers
      pad.remH -= dx * SCROLL_UNITS_PER_DP / fingers
      val v = pad.remV.toInt()
      val h = pad.remH.toInt()
      pad.remV -= v
      pad.remH -= h
      if (v != 0 || h != 0) sink.scroll(v, h)
      return
    }
    if (pad.scrolling || fingers >= 2) return

    val speed = hypot(dx, dy) / dt // dp per ms
    val gain = BASE_COUNTS_PER_DP * target.sensitivity * (1f + target.acceleration * min(speed, MAX_ACCEL_SPEED))
    pad.remX += dx * gain
    pad.remY += dy * gain
    val ix = pad.remX.toInt()
    val iy = pad.remY.toInt()
    pad.remX -= ix
    pad.remY -= iy
    if (ix != 0 || iy != 0) sink.move(ix, iy)
  }

  fun pointerUp(pointer: Int) {
    val target = pointerTargets.remove(pointer) ?: return
    val count = (componentPointers[target.id] ?: 1) - 1
    if (count > 0) componentPointers[target.id] = count else componentPointers.remove(target.id)

    when (target) {
      is ControllerLayout.Trackpad -> pads[target.id]?.let { pad ->
        pad.last.remove(pointer)
        if (pad.last.isEmpty()) {
          pad.scrolling = false
          pad.remV = 0f
          pad.remH = 0f
        }
      }
      is ControllerLayout.Key -> if (count == 0 && target.behavior == KeyBehavior.HOLD) target.keys.forEach(::releaseKey)
      is ControllerLayout.MouseButton -> if (count == 0 && target.behavior == ButtonBehavior.HOLD) releaseButton(target.button)
    }
    updateActive()
  }

  /** Releases everything this controller holds, including toggles. Call when touch is lost (cancel, focus, detach). */
  fun releaseAll() {
    generation++
    pointerTargets.clear()
    componentPointers.clear()
    toggled.clear()
    pads.clear()
    for (i in keyRefs.indices) if (keyRefs[i] > 0) { keyRefs[i] = 0; sink.setKey(i, false) }
    for (i in buttonRefs.indices) if (buttonRefs[i] > 0) { buttonRefs[i] = 0; sink.setButton(1 shl i, false) }
    updateActive()
  }

  private fun keyDown(c: ControllerLayout.Key) {
    onPress()
    when (c.behavior) {
      KeyBehavior.HOLD -> c.keys.forEach(::pressKey)
      KeyBehavior.TAP -> { c.keys.forEach(::pressKey); c.keys.forEach(::releaseKey) } // the engine keeps it 30 ms
      KeyBehavior.TOGGLE -> if (toggled.remove(c.id)) c.keys.forEach(::releaseKey) else { toggled.add(c.id); c.keys.forEach(::pressKey) }
    }
  }

  private fun buttonDown(c: ControllerLayout.MouseButton) {
    onPress()
    when (c.behavior) {
      ButtonBehavior.HOLD -> pressButton(c.button)
      ButtonBehavior.CLICK -> click(c.button)
      ButtonBehavior.DOUBLE_CLICK -> {
        click(c.button)
        val gen = generation
        scheduler.schedule(DOUBLE_CLICK_GAP_MS) { if (gen == generation) click(c.button) }
      }
      ButtonBehavior.TOGGLE -> if (toggled.remove(c.id)) releaseButton(c.button) else { toggled.add(c.id); pressButton(c.button) }
    }
  }

  private fun click(bit: Int) {
    pressButton(bit)
    releaseButton(bit)
  }

  // Reference counts: two components sending the same key (or a toggle and a hold) do not release each other.
  private fun pressKey(index: Int) {
    if (keyRefs[index]++ == 0) sink.setKey(index, true)
  }

  private fun releaseKey(index: Int) {
    if (keyRefs[index] > 0 && --keyRefs[index] == 0) sink.setKey(index, false)
  }

  private fun pressButton(bit: Int) {
    val i = Integer.numberOfTrailingZeros(bit)
    if (buttonRefs[i]++ == 0) sink.setButton(bit, true)
  }

  private fun releaseButton(bit: Int) {
    val i = Integer.numberOfTrailingZeros(bit)
    if (buttonRefs[i] > 0 && --buttonRefs[i] == 0) sink.setButton(bit, false)
  }

  private fun updateActive() {
    val now = componentPointers.keys + toggled
    if (now != active) {
      active = now
      onActiveChange(now)
    }
  }

  companion object {
    /** Pointer counts per dp at sensitivity 1, before acceleration. */
    const val BASE_COUNTS_PER_DP = 1.5f
    /** Wheel units (1/120 notch) per dp: a notch every 40 dp. */
    const val SCROLL_UNITS_PER_DP = 3f
    /** Speed above which acceleration stops growing, in dp/ms. */
    const val MAX_ACCEL_SPEED = 3f
    /** Delay between the two clicks of a double-click; well under the Windows double-click time (500 ms). */
    const val DOUBLE_CLICK_GAP_MS = 70L
  }
}
