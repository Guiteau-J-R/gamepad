package com.gamepad.nativeinputengine.engine

/** The engine of the current session, so the touch surface can reach it without going through JS. */
object EngineRegistry {
  @Volatile
  var engine: InputEngine? = null
}
