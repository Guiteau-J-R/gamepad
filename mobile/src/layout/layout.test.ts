import { describe, expect, it } from '@jest/globals';

import { compileLayout, componentLabel, validateLayout } from './compile';
import { BUILTIN_LAYOUTS, DESKTOP } from './defaults';
import type { Box, Layout } from './types';

const overlaps = (a: Box, b: Box) => a.x < b.x + b.w && b.x < a.x + a.w && a.y < b.y + b.h && b.y < a.y + a.h;

describe.each(BUILTIN_LAYOUTS.map((l) => [l.name, l] as const))('built-in layout %s', (_name, layout) => {
  it('is valid', () => {
    expect(validateLayout(layout)).toEqual([]);
  });

  it('has no overlapping components', () => {
    const cs = layout.components;
    const pairs = cs.flatMap((a, i) => cs.slice(i + 1).filter((b) => overlaps(a, b)).map((b) => `${a.id}/${b.id}`));
    expect(pairs).toEqual([]);
  });
});

describe('compileLayout', () => {
  it('turns key codes into protocol indices and buttons into bits', () => {
    const compiled = JSON.parse(compileLayout(DESKTOP));
    const copy = compiled.components.find((c: { id: string }) => c.id === 'copy');
    expect(copy).toMatchObject({ type: 'key', keys: [0x1d, 0x2e], behavior: 'tap' });
    const drag = compiled.components.find((c: { id: string }) => c.id === 'drag');
    expect(drag).toMatchObject({ type: 'mouse', button: 1, behavior: 'toggle' });
    expect(compiled.haptics).toBe(true);
  });

  it('rejects unknown keys and boxes outside the surface', () => {
    const bad: Layout = {
      version: 1,
      id: 'bad',
      name: 'Bad',
      orientation: 'portrait',
      components: [
        { id: 'k', type: 'key', keys: ['KeyÜ'], behavior: 'hold', x: 0, y: 0, w: 0.1, h: 0.1 },
        { id: 'm', type: 'mouse', button: 'left', behavior: 'hold', x: 0.95, y: 0, w: 0.1, h: 0.1 },
      ],
    };
    expect(validateLayout(bad)).toEqual(['k: unknown key KeyÜ', 'm: box outside the surface']);
    expect(() => compileLayout(bad)).toThrow('Invalid layout');
  });
});

describe('componentLabel', () => {
  const box = { x: 0, y: 0, w: 0.1, h: 0.1 };

  it('uses the PC layout for character keys only', () => {
    const azerty = { '17': 'Z', '42': 'MAJ' }; // KeyW → Z, ShiftLeft → MAJ
    expect(componentLabel({ ...box, id: 'w', type: 'key', keys: ['KeyW'], behavior: 'hold' }, azerty)).toBe('Z');
    expect(componentLabel({ ...box, id: 's', type: 'key', keys: ['ShiftLeft', 'KeyW'], behavior: 'hold' }, azerty)).toBe(
      'Shift+Z',
    );
  });

  it('prefers an explicit label', () => {
    expect(componentLabel({ ...box, id: 'c', type: 'key', keys: ['ControlLeft', 'KeyC'], behavior: 'tap', label: 'Copy' }, {})).toBe(
      'Copy',
    );
  });
});
