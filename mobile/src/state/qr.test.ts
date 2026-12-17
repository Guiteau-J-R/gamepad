import { describe, expect, it } from '@jest/globals';

import { parsePairingQr } from './qr';

const fp = 'a'.repeat(64);

describe('parsePairingQr', () => {
  it('reads the PC payload', () => {
    const json = JSON.stringify({ v: 1, host: '192.168.1.20', port: 47800, fp, code: 'K7QM2XPA', pcId: 'id', pcName: 'DESK' });
    expect(parsePairingQr(json)).toEqual({
      host: '192.168.1.20',
      port: 47800,
      fp,
      code: 'K7QM2XPA',
      pcId: 'id',
      pcName: 'DESK',
    });
  });

  it.each([
    'https://example.com',
    JSON.stringify({ v: 2, host: 'h', port: 1, fp, code: 'c' }),
    JSON.stringify({ v: 1, host: 'h', port: 1, fp: 'short', code: 'c' }),
    JSON.stringify({ v: 1, host: 'h', port: '1', fp, code: 'c' }),
  ])('rejects %s', (data) => {
    expect(parsePairingQr(data)).toBeNull();
  });
});
