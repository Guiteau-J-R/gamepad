package com.gamepad.nativeinputengine

import com.gamepad.nativeinputengine.touch.ControllerLayout
import com.gamepad.nativeinputengine.touch.InputSink
import com.gamepad.nativeinputengine.touch.Scheduler
import com.gamepad.nativeinputengine.touch.TouchController
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test

class TouchControllerTest {
  private class RecordingSink : InputSink {
    val events = mutableListOf<String>()
    var moveX = 0
    var moveY = 0
    var scrollV = 0
    var scrollH = 0
    override fun setKey(index: Int, down: Boolean) { events += "key $index ${if (down) "down" else "up"}" }
    override fun setButton(bit: Int, down: Boolean) { events += "button $bit ${if (down) "down" else "up"}" }
    override fun move(dx: Int, dy: Int) { moveX += dx; moveY += dy }
    override fun scroll(vertical: Int, horizontal: Int) { scrollV += vertical; scrollH += horizontal }
  }

  private class ManualScheduler : Scheduler {
    val pending = mutableListOf<Pair<Long, () -> Unit>>()
    override fun schedule(delayMs: Long, action: () -> Unit) { pending += delayMs to action }
    fun runAll() { val p = pending.toList(); pending.clear(); p.forEach { it.second() } }
  }

  private val sink = RecordingSink()
  private val scheduler = ManualScheduler()
  private val activeChanges = mutableListOf<Set<String>>()
  private lateinit var controller: TouchController

  // Surface 1000 x 500 px at density 2. Components (normalized):
  //   w    hold W       [0.0-0.1] x [0.0-0.2]
  //   w2   hold W       [0.1-0.2] x [0.0-0.2]     (second control for the same key)
  //   tap  tap E        [0.2-0.3] x [0.0-0.2]
  //   tog  toggle Ctrl  [0.3-0.4] x [0.0-0.2]
  //   cmb  hold Shift+A [0.4-0.5] x [0.0-0.2]
  //   lmb  hold left    [0.0-0.1] x [0.8-1.0]
  //   dbl  double-click [0.1-0.2] x [0.8-1.0]
  //   pad  trackpad     [0.5-1.0] x [0.0-1.0]
  //   top  click right  [0.9-1.0] x [0.0-0.1]     (drawn over the trackpad)
  private val json = """
    {"haptics": false, "components": [
      {"id":"w","type":"key","x":0,"y":0,"w":0.1,"h":0.2,"keys":[17],"behavior":"hold"},
      {"id":"w2","type":"key","x":0.1,"y":0,"w":0.1,"h":0.2,"keys":[17]},
      {"id":"tap","type":"key","x":0.2,"y":0,"w":0.1,"h":0.2,"keys":[18],"behavior":"tap"},
      {"id":"tog","type":"key","x":0.3,"y":0,"w":0.1,"h":0.2,"keys":[29],"behavior":"toggle"},
      {"id":"cmb","type":"key","x":0.4,"y":0,"w":0.1,"h":0.2,"keys":[42,30],"behavior":"hold"},
      {"id":"lmb","type":"mouse","x":0,"y":0.8,"w":0.1,"h":0.2,"button":1,"behavior":"hold"},
      {"id":"dbl","type":"mouse","x":0.1,"y":0.8,"w":0.1,"h":0.2,"button":1,"behavior":"doubleClick"},
      {"id":"pad","type":"trackpad","x":0.5,"y":0,"w":0.5,"h":1,"sensitivity":1,"acceleration":0},
      {"id":"top","type":"mouse","x":0.9,"y":0,"w":0.1,"h":0.1,"button":2,"behavior":"click"}
    ]}
  """

  @Before
  fun setUp() {
    controller = TouchController(sink, scheduler, onActiveChange = { activeChanges += it })
    controller.setSize(1000f, 500f, 2f)
    controller.setLayout(ControllerLayout.parse(json))
    activeChanges.clear()
  }

  @Test
  fun hold_key_follows_the_finger_even_when_it_slides_off() {
    controller.pointerDown(0, 50f, 50f, 0)
    controller.pointerMove(0, 400f, 300f, 10) // slides away: still bound to W
    assertEquals(listOf("key 17 down"), sink.events)
    controller.pointerUp(0)
    assertEquals(listOf("key 17 down", "key 17 up"), sink.events)
    assertEquals(listOf(setOf("w"), emptySet<String>()), activeChanges)
  }

  @Test
  fun two_controls_for_the_same_key_do_not_release_each_other() {
    controller.pointerDown(0, 50f, 50f, 0)
    controller.pointerDown(1, 150f, 50f, 0)
    controller.pointerUp(0)
    assertEquals(listOf("key 17 down"), sink.events)
    controller.pointerUp(1)
    assertEquals(listOf("key 17 down", "key 17 up"), sink.events)
  }

  @Test
  fun tap_presses_and_releases_on_touch_down() {
    controller.pointerDown(0, 250f, 50f, 0)
    assertEquals(listOf("key 18 down", "key 18 up"), sink.events)
    controller.pointerUp(0)
    assertEquals(2, sink.events.size)
  }

  @Test
  fun toggle_stays_on_until_touched_again() {
    controller.pointerDown(0, 350f, 50f, 0)
    controller.pointerUp(0)
    assertEquals(listOf("key 29 down"), sink.events)
    assertEquals(setOf("tog"), activeChanges.last())
    controller.pointerDown(0, 350f, 50f, 100)
    controller.pointerUp(0)
    assertEquals(listOf("key 29 down", "key 29 up"), sink.events)
    assertEquals(emptySet<String>(), activeChanges.last())
  }

  @Test
  fun combination_presses_all_its_keys() {
    controller.pointerDown(0, 450f, 50f, 0)
    controller.pointerUp(0)
    assertEquals(listOf("key 42 down", "key 30 down", "key 42 up", "key 30 up"), sink.events)
  }

  @Test
  fun double_click_sends_two_clicks() {
    controller.pointerDown(0, 150f, 450f, 0)
    controller.pointerUp(0)
    assertEquals(listOf("button 1 down", "button 1 up"), sink.events)
    assertEquals(TouchController.DOUBLE_CLICK_GAP_MS, scheduler.pending.single().first)
    scheduler.runAll()
    assertEquals(listOf("button 1 down", "button 1 up", "button 1 down", "button 1 up"), sink.events)
  }

  @Test
  fun second_click_of_a_double_click_is_dropped_after_release_all() {
    controller.pointerDown(0, 150f, 450f, 0)
    controller.releaseAll()
    scheduler.runAll()
    assertEquals(listOf("button 1 down", "button 1 up"), sink.events)
  }

  @Test
  fun top_most_component_wins_the_hit_test() {
    controller.pointerDown(0, 950f, 20f, 0)
    assertEquals(listOf("button 2 down", "button 2 up"), sink.events)
  }

  @Test
  fun touches_outside_components_are_ignored() {
    controller.pointerDown(0, 300f, 250f, 0)
    controller.pointerMove(0, 320f, 260f, 10)
    controller.pointerUp(0)
    assertTrue(sink.events.isEmpty())
    assertTrue(activeChanges.isEmpty())
  }

  @Test
  fun trackpad_moves_in_dp_times_sensitivity() {
    controller.pointerDown(0, 600f, 250f, 0)
    controller.pointerMove(0, 640f, 230f, 100) // 20 dp right, 10 dp up
    assertEquals(30, sink.moveX) // 20 dp * 1.5
    assertEquals(-15, sink.moveY)
  }

  @Test
  fun trackpad_keeps_fractions_between_moves() {
    controller.pointerDown(0, 600f, 250f, 0)
    repeat(4) { controller.pointerMove(0, 600f + (it + 1), 250f, (it + 1) * 100L) } // 0.5 dp each → 0.75 counts
    assertEquals(3, sink.moveX)
  }

  @Test
  fun acceleration_speeds_up_fast_swipes_only() {
    val accel = TouchController(sink, scheduler)
    accel.setSize(1000f, 500f, 2f)
    accel.setLayout(ControllerLayout.parse(
      """{"components":[{"id":"p","type":"trackpad","x":0,"y":0,"w":1,"h":1,"sensitivity":1,"acceleration":1}]}""",
    ))
    accel.pointerDown(0, 100f, 100f, 0)
    accel.pointerMove(0, 140f, 100f, 1000) // 20 dp in 1 s: slow, gain ≈ 1.5
    val slow = sink.moveX
    accel.pointerMove(0, 180f, 100f, 1010) // 20 dp in 10 ms: 2 dp/ms, gain = 1.5 * 3
    val fast = sink.moveX - slow
    assertEquals(30, slow)
    assertEquals(90, fast)
  }

  @Test
  fun two_fingers_scroll_and_the_last_finger_does_not_move_the_pointer() {
    controller.pointerDown(0, 600f, 200f, 0)
    controller.pointerDown(1, 700f, 200f, 0)
    controller.pointerMove(0, 600f, 280f, 50) // both fingers 40 dp down
    controller.pointerMove(1, 700f, 280f, 50)
    assertEquals(120, sink.scrollV) // one notch up: content follows the fingers
    assertEquals(0, sink.moveX + sink.moveY)
    controller.pointerUp(1)
    controller.pointerMove(0, 650f, 300f, 100)
    assertEquals(0, sink.moveX + sink.moveY)
    controller.pointerUp(0)
    controller.pointerDown(0, 600f, 200f, 200)
    controller.pointerMove(0, 620f, 200f, 300)
    assertEquals(15, sink.moveX)
  }

  @Test
  fun mouse_hold_combines_with_trackpad_for_drag_and_drop() {
    controller.pointerDown(0, 50f, 450f, 0) // left button
    controller.pointerDown(1, 600f, 250f, 0)
    controller.pointerMove(1, 700f, 250f, 100)
    assertEquals(listOf("button 1 down"), sink.events)
    assertEquals(75, sink.moveX)
    controller.pointerUp(0)
    assertEquals(listOf("button 1 down", "button 1 up"), sink.events)
  }

  @Test
  fun release_all_releases_holds_and_toggles() {
    controller.pointerDown(0, 50f, 50f, 0) // W held
    controller.pointerDown(1, 350f, 50f, 0) // Ctrl toggled on
    controller.pointerUp(1)
    controller.pointerDown(2, 50f, 450f, 0) // left button held
    controller.releaseAll()
    assertEquals(
      listOf("key 17 down", "key 29 down", "button 1 down", "key 17 up", "key 29 up", "button 1 up"),
      sink.events,
    )
    assertEquals(emptySet<String>(), activeChanges.last())
    controller.pointerUp(0) // late up after release: nothing more
    assertEquals(6, sink.events.size)
  }

  @Test
  fun changing_the_layout_releases_everything() {
    controller.pointerDown(0, 50f, 50f, 0)
    controller.setLayout(ControllerLayout.EMPTY)
    assertEquals(listOf("key 17 down", "key 17 up"), sink.events)
  }

  @Test(expected = IllegalArgumentException::class)
  fun parse_rejects_coordinates_outside_the_surface() {
    ControllerLayout.parse("""{"components":[{"id":"a","type":"key","x":1.2,"y":0,"w":0.1,"h":0.1,"keys":[17]}]}""")
  }

  @Test(expected = IllegalArgumentException::class)
  fun parse_rejects_unknown_behaviors() {
    ControllerLayout.parse("""{"components":[{"id":"a","type":"key","x":0,"y":0,"w":0.1,"h":0.1,"keys":[17],"behavior":"spin"}]}""")
  }

  @Test(expected = IllegalArgumentException::class)
  fun parse_rejects_duplicate_ids() {
    ControllerLayout.parse(
      """{"components":[{"id":"a","type":"key","x":0,"y":0,"w":0.1,"h":0.1,"keys":[17]},{"id":"a","type":"mouse","x":0,"y":0,"w":0.1,"h":0.1,"button":1}]}""",
    )
  }
}
