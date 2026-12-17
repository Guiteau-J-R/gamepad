package com.gamepad.nativeinputengine.touch

import android.annotation.SuppressLint
import android.content.Context
import android.os.Handler
import android.os.Looper
import android.view.HapticFeedbackConstants
import android.view.MotionEvent
import com.gamepad.nativeinputengine.engine.EngineRegistry
import expo.modules.kotlin.AppContext
import expo.modules.kotlin.viewevent.EventDispatcher
import expo.modules.kotlin.views.ExpoView

/**
 * Transparent surface laid over the rendered controller in play mode. It reads touches natively and
 * sends input straight to the engine on the UI thread: the JS thread is never in the input path.
 * JS only gets [onActiveChange] events, to highlight pressed components.
 */
class ControllerSurfaceView(context: Context, appContext: AppContext) : ExpoView(context, appContext) {
  private val onActiveChange by EventDispatcher()
  private val handler = Handler(Looper.getMainLooper())
  private var haptics = true

  private val controller = TouchController(
    sink = object : InputSink {
      override fun setKey(index: Int, down: Boolean) { EngineRegistry.engine?.setKey(index, down) }
      override fun setButton(bit: Int, down: Boolean) { EngineRegistry.engine?.setButton(bit, down) }
      override fun move(dx: Int, dy: Int) { EngineRegistry.engine?.move(dx, dy) }
      override fun scroll(vertical: Int, horizontal: Int) { EngineRegistry.engine?.scroll(vertical, horizontal) }
    },
    scheduler = { delayMs, action -> handler.postDelayed(action, delayMs) },
    onActiveChange = { ids -> onActiveChange(mapOf("ids" to ids.toList())) },
    onPress = { if (haptics) performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP) },
  )

  init {
    isClickable = true
    isHapticFeedbackEnabled = true
  }

  fun setLayout(json: String) {
    val layout = ControllerLayout.parse(json)
    haptics = layout.haptics
    controller.setLayout(layout)
  }

  override fun onSizeChanged(w: Int, h: Int, oldw: Int, oldh: Int) {
    super.onSizeChanged(w, h, oldw, oldh)
    controller.setSize(w.toFloat(), h.toFloat(), resources.displayMetrics.density)
  }

  @SuppressLint("ClickableViewAccessibility")
  override fun onTouchEvent(event: MotionEvent): Boolean {
    when (event.actionMasked) {
      MotionEvent.ACTION_DOWN, MotionEvent.ACTION_POINTER_DOWN -> {
        // Keep parents (navigation gestures, scroll views) from stealing the gesture.
        parent?.requestDisallowInterceptTouchEvent(true)
        val i = event.actionIndex
        controller.pointerDown(event.getPointerId(i), event.getX(i), event.getY(i), event.eventTime)
      }
      MotionEvent.ACTION_MOVE -> {
        // Replay batched samples too, so fast swipes keep their speed for acceleration.
        for (h in 0 until event.historySize) {
          for (p in 0 until event.pointerCount) {
            controller.pointerMove(event.getPointerId(p), event.getHistoricalX(p, h), event.getHistoricalY(p, h), event.getHistoricalEventTime(h))
          }
        }
        for (p in 0 until event.pointerCount) {
          controller.pointerMove(event.getPointerId(p), event.getX(p), event.getY(p), event.eventTime)
        }
      }
      MotionEvent.ACTION_POINTER_UP -> controller.pointerUp(event.getPointerId(event.actionIndex))
      MotionEvent.ACTION_UP -> controller.pointerUp(event.getPointerId(event.actionIndex))
      MotionEvent.ACTION_CANCEL -> controller.releaseAll()
    }
    return true
  }

  override fun onWindowFocusChanged(hasWindowFocus: Boolean) {
    super.onWindowFocusChanged(hasWindowFocus)
    // Notification shade, a dialog, the recent apps screen, the screen turning off: never leave keys held.
    if (!hasWindowFocus) controller.releaseAll()
  }

  override fun onDetachedFromWindow() {
    controller.releaseAll()
    handler.removeCallbacksAndMessages(null)
    super.onDetachedFromWindow()
  }
}
