import type { ControllerComponent, KeyComponent, Layout } from './types';

/** Built-in layouts for Phase 3 (spec §8.4: hard-coded until the editor exists). */

const key = (id: string, keys: string[], x: number, y: number, w: number, h: number, extra: Partial<KeyComponent> = {}): KeyComponent => ({
  id,
  type: 'key',
  keys,
  behavior: 'hold',
  x,
  y,
  w,
  h,
  ...extra,
});

/** Landscape layout for first/third-person games: movement keys on the left, mouse on the right. */
export const SHOOTER: Layout = {
  version: 1,
  id: 'builtin-shooter',
  name: 'Shooter (landscape)',
  orientation: 'landscape',
  components: [
    key('esc', ['Escape'], 0.01, 0.02, 0.07, 0.14),
    key('tab', ['Tab'], 0.09, 0.02, 0.07, 0.14),
    key('d1', ['Digit1'], 0.18, 0.02, 0.07, 0.14),
    key('d2', ['Digit2'], 0.26, 0.02, 0.07, 0.14),
    key('d3', ['Digit3'], 0.34, 0.02, 0.07, 0.14),

    key('q', ['KeyQ'], 0.09, 0.22, 0.1, 0.22),
    key('w', ['KeyW'], 0.2, 0.22, 0.1, 0.22),
    key('e', ['KeyE'], 0.31, 0.22, 0.1, 0.22),
    key('r', ['KeyR'], 0.42, 0.22, 0.06, 0.22),
    key('shift', ['ShiftLeft'], 0.01, 0.46, 0.07, 0.22),
    key('a', ['KeyA'], 0.09, 0.46, 0.1, 0.22),
    key('s', ['KeyS'], 0.2, 0.46, 0.1, 0.22),
    key('d', ['KeyD'], 0.31, 0.46, 0.1, 0.22),
    key('f', ['KeyF'], 0.42, 0.46, 0.06, 0.22),
    key('ctrl', ['ControlLeft'], 0.01, 0.72, 0.12, 0.26),
    key('space', ['Space'], 0.14, 0.72, 0.27, 0.26),
    key('c', ['KeyC'], 0.42, 0.72, 0.06, 0.26),

    { id: 'pad', type: 'trackpad', x: 0.5, y: 0.02, w: 0.49, h: 0.68, sensitivity: 1, acceleration: 0, scroll: true },
    { id: 'lmb', type: 'mouse', button: 'left', behavior: 'hold', x: 0.5, y: 0.72, w: 0.17, h: 0.26 },
    { id: 'mmb', type: 'mouse', button: 'middle', behavior: 'hold', x: 0.68, y: 0.72, w: 0.08, h: 0.26 },
    { id: 'rmb', type: 'mouse', button: 'right', behavior: 'hold', x: 0.77, y: 0.72, w: 0.15, h: 0.26 },
    { id: 'x1', type: 'mouse', button: 'x1', behavior: 'hold', x: 0.93, y: 0.72, w: 0.06, h: 0.12 },
    { id: 'x2', type: 'mouse', button: 'x2', behavior: 'hold', x: 0.93, y: 0.86, w: 0.06, h: 0.12 },
  ],
};

const mouseRow: ControllerComponent[] = [
  { id: 'lmb', type: 'mouse', button: 'left', behavior: 'hold', x: 0.03, y: 0.52, w: 0.36, h: 0.09 },
  { id: 'mmb', type: 'mouse', button: 'middle', behavior: 'hold', x: 0.41, y: 0.52, w: 0.18, h: 0.09 },
  { id: 'rmb', type: 'mouse', button: 'right', behavior: 'hold', x: 0.61, y: 0.52, w: 0.36, h: 0.09 },
  { id: 'dbl', type: 'mouse', button: 'left', behavior: 'doubleClick', label: 'Double-click', x: 0.03, y: 0.63, w: 0.3, h: 0.08 },
  { id: 'drag', type: 'mouse', button: 'left', behavior: 'toggle', label: 'Drag lock', x: 0.35, y: 0.63, w: 0.3, h: 0.08 },
  { id: 'x1', type: 'mouse', button: 'x1', behavior: 'click', x: 0.67, y: 0.63, w: 0.14, h: 0.08 },
  { id: 'x2', type: 'mouse', button: 'x2', behavior: 'click', x: 0.83, y: 0.63, w: 0.14, h: 0.08 },
];

/** Portrait layout for menus, launchers and the desktop: big trackpad, shortcuts and arrows. */
export const DESKTOP: Layout = {
  version: 1,
  id: 'builtin-desktop',
  name: 'Desktop (portrait)',
  orientation: 'portrait',
  components: [
    { id: 'pad', type: 'trackpad', x: 0.03, y: 0.02, w: 0.94, h: 0.48, sensitivity: 1, acceleration: 0.5, scroll: true },
    ...mouseRow,
    key('esc', ['Escape'], 0.03, 0.73, 0.172, 0.08, { behavior: 'tap' }),
    key('tab', ['Tab'], 0.222, 0.73, 0.172, 0.08, { behavior: 'tap' }),
    key('copy', ['ControlLeft', 'KeyC'], 0.414, 0.73, 0.172, 0.08, { behavior: 'tap', label: 'Copy' }),
    key('paste', ['ControlLeft', 'KeyV'], 0.606, 0.73, 0.172, 0.08, { behavior: 'tap', label: 'Paste' }),
    key('undo', ['ControlLeft', 'KeyZ'], 0.798, 0.73, 0.172, 0.08, { behavior: 'tap', label: 'Undo' }),
    key('back', ['Backspace'], 0.03, 0.83, 0.12, 0.15),
    key('up', ['ArrowUp'], 0.39, 0.83, 0.2, 0.07),
    key('left', ['ArrowLeft'], 0.17, 0.91, 0.2, 0.07),
    key('down', ['ArrowDown'], 0.39, 0.91, 0.2, 0.07),
    key('right', ['ArrowRight'], 0.61, 0.91, 0.2, 0.07),
    key('enter', ['Enter'], 0.83, 0.83, 0.14, 0.15),
  ],
};

export const BUILTIN_LAYOUTS: readonly Layout[] = [SHOOTER, DESKTOP];
