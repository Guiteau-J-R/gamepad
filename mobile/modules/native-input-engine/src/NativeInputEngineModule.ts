import { NativeModule, requireOptionalNativeModule } from 'expo';

export interface DiscoveredPc {
  name: string;
  host: string;
  port: number;
  pcId: string | null;
  fingerprint: string | null;
}

export interface PairResult {
  pcId: string;
  pcName: string;
  fingerprint: string;
  deviceToken: string;
}

export interface ConnectResult {
  session: number;
  layoutName: string;
  /** Key index (decimal string) → key name in the PC's keyboard layout. */
  labels: Record<string, string>;
}

export interface LatencyStats {
  averageMs: number;
  p95Ms: number;
  lastMs: number;
  sent: number;
  received: number;
}

export type ConnectionState = { state: 'connected' } | { state: 'disconnected'; reason: string };

type Events = {
  onPcFound(pc: DiscoveredPc): void;
  onPcLost(event: { name: string }): void;
  onConnectionState(event: ConnectionState): void;
  onLatency(stats: LatencyStats): void;
};

declare class NativeInputEngineModule extends NativeModule<Events> {
  readonly protocolVersion: number;
  readonly packetSize: number;
  getDeviceInfo(): { deviceId: string; deviceName: string };
  startDiscovery(): void;
  stopDiscovery(): void;
  /** Rejects with error.code: pairing_invalid, pairing_closed, certificate_mismatch, pc_proof_invalid, unreachable… */
  pair(host: string, port: number, expectedFingerprint: string | null, code: string, deviceId: string, deviceName: string): Promise<PairResult>;
  /** Rejects with error.code: unauthorized, busy, certificate_mismatch, unreachable… */
  connect(host: string, port: number, fingerprint: string, deviceId: string, deviceName: string, deviceToken: string): Promise<ConnectResult>;
  disconnect(): void;
  setKey(index: number, down: boolean): void;
  /** bit: 1 left, 2 right, 4 middle, 8 button 4, 16 button 5. */
  setButton(bit: number, down: boolean): void;
  move(dx: number, dy: number): void;
  /** In 1/120 notch units: +up / +right. */
  scroll(vertical: number, horizontal: number): void;
}

/** Null when running without a development build (e.g. in Expo Go). */
export default requireOptionalNativeModule<NativeInputEngineModule>('NativeInputEngine');
