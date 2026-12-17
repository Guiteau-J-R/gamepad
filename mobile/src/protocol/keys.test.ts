import { describe, expect, it } from '@jest/globals';

import { KEYS, keyByCode, keysInGroup } from './keys';

describe('shared key table', () => {
  it('has unique codes and indices within 1..255', () => {
    expect(new Set(KEYS.map((k) => k.code)).size).toBe(KEYS.length);
    expect(new Set(KEYS.map((k) => k.index)).size).toBe(KEYS.length);
    for (const k of KEYS) {
      expect(k.index).toBeGreaterThanOrEqual(1);
      expect(k.index).toBeLessThanOrEqual(255);
    }
  });

  it('covers the keys required by the spec (§2.4)', () => {
    expect(keysInGroup('letter')).toHaveLength(26);
    expect(keysInGroup('digit')).toHaveLength(10);
    expect(keysInGroup('function')).toHaveLength(12);
    expect(keysInGroup('arrow')).toHaveLength(4);
    for (const code of ['ShiftLeft', 'ControlLeft', 'AltLeft', 'Tab', 'Escape', 'Enter', 'Space', 'Backspace']) {
      expect(keyByCode(code)).toBeDefined();
    }
  });

  it('uses scan codes with the extended flag in bit 7', () => {
    expect(keyByCode('KeyW')?.index).toBe(0x11);
    expect(keyByCode('ArrowUp')?.index).toBe(0x80 | 0x48);
  });
});
