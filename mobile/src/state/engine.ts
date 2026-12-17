import NativeInputEngine from '../../modules/native-input-engine';

/** The native engine; null when the app runs without a development build (Expo Go). */
export const engine = NativeInputEngine;

export const DEFAULT_PORT = 47800;

/** Mouse button bits of the protocol (PROTOCOL.md §2.2). */
export const Buttons = { left: 1, right: 2, middle: 4, x1: 8, x2: 16 } as const;

const messages: Record<string, string> = {
  pairing_invalid: 'Wrong pairing code. Open pairing on the PC again to get a new code.',
  pairing_closed: 'Pairing is not open on the PC. Press "p" in the companion to get a code.',
  invalid_code: 'The code must have 8 characters (XXXX-XXXX).',
  unauthorized: 'This PC no longer knows this phone. Pair again.',
  busy: 'Another phone is connected to this PC.',
  certificate_mismatch:
    'This is not the PC you paired with (its certificate changed). Pair again if you reinstalled the companion.',
  pc_proof_invalid: 'The PC could not prove it knows the code. Someone may be intercepting the connection.',
  unreachable: 'Cannot reach the PC. Is the companion running, and does the firewall allow private networks?',
  timeout: 'The PC did not answer in time.',
};

/** User-facing text for error codes from the native module (PROTOCOL.md §4.4 and local codes). */
export function describeError(e: unknown): string {
  const code = (e as { code?: string } | null)?.code;
  return (code && messages[code]) || (e as Error | null)?.message || String(e);
}
