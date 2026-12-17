import { keyByCode, KeyGroup } from '../protocol/keys';
import type { ControllerComponent, Layout, MouseButtonName } from './types';

export const BUTTON_BITS: Record<MouseButtonName, number> = { left: 1, right: 2, middle: 4, x1: 8, x2: 16 };

const CHARACTER_GROUPS = new Set<KeyGroup>(['letter', 'digit', 'symbol']);

const BUTTON_LABELS: Record<MouseButtonName, string> = {
  left: 'Left',
  right: 'Right',
  middle: 'Middle',
  x1: 'Btn 4',
  x2: 'Btn 5',
};

/** Problems that make a layout unusable; empty when it is valid. */
export function validateLayout(layout: Layout): string[] {
  const errors: string[] = [];
  const ids = new Set<string>();
  for (const c of layout.components) {
    if (ids.has(c.id)) errors.push(`${c.id}: duplicate id`);
    ids.add(c.id);
    const inside = [c.x, c.y, c.w, c.h].every((v) => v >= 0 && v <= 1) && c.x + c.w <= 1.0001 && c.y + c.h <= 1.0001;
    if (!inside || c.w <= 0 || c.h <= 0) errors.push(`${c.id}: box outside the surface`);
    if (c.type === 'key') {
      if (c.keys.length === 0) errors.push(`${c.id}: no key`);
      for (const code of c.keys) if (!keyByCode(code)) errors.push(`${c.id}: unknown key ${code}`);
    }
  }
  return errors;
}

/** The JSON the native touch surface reads (ControllerLayout.kt). */
export function compileLayout(layout: Layout): string {
  const errors = validateLayout(layout);
  if (errors.length > 0) throw new Error(`Invalid layout "${layout.name}": ${errors.join('; ')}`);
  return JSON.stringify({
    haptics: layout.haptics ?? true,
    components: layout.components.map((c) => {
      const box = { id: c.id, x: c.x, y: c.y, w: c.w, h: c.h };
      switch (c.type) {
        case 'key':
          return { ...box, type: 'key', keys: c.keys.map((code) => keyByCode(code)!.index), behavior: c.behavior };
        case 'mouse':
          return { ...box, type: 'mouse', button: BUTTON_BITS[c.button], behavior: c.behavior };
        case 'trackpad':
          return { ...box, type: 'trackpad', sensitivity: c.sensitivity, acceleration: c.acceleration, scroll: c.scroll };
      }
    }),
  });
}

/**
 * Text for a component. Keys use the PC's keyboard layout names when known (`pcLabels`: key index →
 * name), so an AZERTY PC shows "Z" on the key the protocol calls KeyW.
 */
export function componentLabel(c: ControllerComponent, pcLabels: Record<string, string>): string {
  if (c.label) return c.label;
  switch (c.type) {
    case 'key':
      return c.keys
        .map((code) => {
          const k = keyByCode(code);
          if (!k) return code;
          // Only character keys move between layouts; Shift, arrows… keep their short names.
          const pc = CHARACTER_GROUPS.has(k.group) ? pcLabels[String(k.index)] : undefined;
          return pc || k.label;
        })
        .join('+');
    case 'mouse':
      return BUTTON_LABELS[c.button];
    case 'trackpad':
      return '';
  }
}
