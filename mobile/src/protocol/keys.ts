import keysFile from '../../../protocol/keys.json';

export type KeyGroup =
  | 'letter'
  | 'digit'
  | 'function'
  | 'arrow'
  | 'modifier'
  | 'special'
  | 'navigation'
  | 'numpad'
  | 'symbol';

/** A key the controller can send. `index` is the protocol key index (see protocol/PROTOCOL.md §3). */
export interface KeyDefinition {
  /** W3C KeyboardEvent.code, e.g. "KeyW". Stored in layouts. */
  code: string;
  index: number;
  group: KeyGroup;
  label: string;
}

export const KEYS: readonly KeyDefinition[] = keysFile.keys as KeyDefinition[];

const byCode = new Map(KEYS.map((k) => [k.code, k]));

export function keyByCode(code: string): KeyDefinition | undefined {
  return byCode.get(code);
}

export function keysInGroup(group: KeyGroup): KeyDefinition[] {
  return KEYS.filter((k) => k.group === group);
}
