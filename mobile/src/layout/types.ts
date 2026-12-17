/**
 * Stored controller layout (spec §2.3, §5.2). Positions and sizes are normalized (0..1) relative to the
 * play surface in the layout's orientation, so a layout keeps its shape on every screen size.
 */
export type Orientation = 'landscape' | 'portrait';

export interface Box {
  x: number;
  y: number;
  w: number;
  h: number;
}

interface ComponentBase extends Box {
  id: string;
  /** Text shown on the component; defaults to the key names in the PC's keyboard layout. */
  label?: string;
  /** Background colour (#rrggbb). */
  color?: string;
  /** 0..1, default 1. */
  opacity?: number;
  shape?: 'rounded' | 'circle';
}

/** A key, or a combination when `keys` has several (spec §2.4 "Combination"). */
export interface KeyComponent extends ComponentBase {
  type: 'key';
  /** W3C key codes from protocol/keys.json, e.g. ["ControlLeft", "KeyC"]. */
  keys: string[];
  behavior: 'hold' | 'tap' | 'toggle';
}

export type MouseButtonName = 'left' | 'right' | 'middle' | 'x1' | 'x2';

export interface MouseComponent extends ComponentBase {
  type: 'mouse';
  button: MouseButtonName;
  /** `toggle` on the left button gives a drag lock. */
  behavior: 'hold' | 'click' | 'doubleClick' | 'toggle';
}

export interface TrackpadComponent extends ComponentBase {
  type: 'trackpad';
  /** Speed multiplier, 1 = default. */
  sensitivity: number;
  /** 0 = off; 1 doubles the speed of a fast swipe. */
  acceleration: number;
  /** Two-finger scrolling. */
  scroll: boolean;
}

export type ControllerComponent = KeyComponent | MouseComponent | TrackpadComponent;

export interface Layout {
  version: 1;
  id: string;
  name: string;
  /** Chosen when the layout is created; the screen is locked to it in the editor and in play mode. */
  orientation: Orientation;
  /** Vibrate on key and button presses. Default true. */
  haptics?: boolean;
  /** Later components are drawn on top and win touches where they overlap. */
  components: ControllerComponent[];
}
