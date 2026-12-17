/** Content of the pairing QR code shown by the PC (PROTOCOL.md §4.1). */
export interface PairingQr {
  host: string;
  port: number;
  fp: string;
  code: string;
  pcId: string;
  pcName: string;
}

export function parsePairingQr(data: string): PairingQr | null {
  try {
    const q = JSON.parse(data);
    if (
      q?.v === 1 &&
      typeof q.host === 'string' &&
      Number.isInteger(q.port) &&
      typeof q.fp === 'string' &&
      /^[0-9a-f]{64}$/.test(q.fp) &&
      typeof q.code === 'string'
    ) {
      return {
        host: q.host,
        port: q.port,
        fp: q.fp,
        code: q.code,
        pcId: String(q.pcId ?? ''),
        pcName: String(q.pcName ?? 'PC'),
      };
    }
  } catch {
    // not JSON
  }
  return null;
}
