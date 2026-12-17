import * as SecureStore from 'expo-secure-store';

/** A PC this phone has paired with. The device token is a credential: it lives in secure storage only. */
export interface PairedPc {
  pcId: string;
  pcName: string;
  fingerprint: string;
  host: string;
  port: number;
  deviceToken: string;
}

const KEY = 'gamepad.pairedPcs';

export async function loadPairedPcs(): Promise<PairedPc[]> {
  try {
    const raw = await SecureStore.getItemAsync(KEY);
    return raw ? (JSON.parse(raw) as PairedPc[]) : [];
  } catch {
    return [];
  }
}

export async function savePairedPcs(pcs: PairedPc[]): Promise<void> {
  await SecureStore.setItemAsync(KEY, JSON.stringify(pcs));
}
