import { createContext, ReactNode, useCallback, useContext, useEffect, useMemo, useRef, useState } from 'react';

import type { DiscoveredPc, LatencyStats } from '../../modules/native-input-engine/src/NativeInputEngineModule';
import { engine } from './engine';
import { loadPairedPcs, PairedPc, savePairedPcs } from './storage';

export type Connection =
  | { status: 'idle' }
  | { status: 'connecting'; pcId: string }
  | { status: 'connected'; pcId: string; layoutName: string; labels: Record<string, string> }
  | { status: 'disconnected'; reason: string };

interface PcContextValue {
  available: boolean;
  paired: PairedPc[];
  discovered: DiscoveredPc[];
  connection: Connection;
  latency: LatencyStats | null;
  /** Pairs and remembers a PC. expectedFingerprint comes from a QR code; null for manual entry. */
  pair(host: string, port: number, expectedFingerprint: string | null, code: string): Promise<PairedPc>;
  connect(pc: PairedPc): Promise<void>;
  disconnect(): void;
  forget(pcId: string): Promise<void>;
}

const PcContext = createContext<PcContextValue | null>(null);

export function usePcs(): PcContextValue {
  const value = useContext(PcContext);
  if (!value) throw new Error('usePcs must be used inside PcProvider');
  return value;
}

function requireEngine() {
  if (!engine) throw new Error('The native engine needs a development build.');
  return engine;
}

export function PcProvider({ children }: { children: ReactNode }) {
  const [paired, setPaired] = useState<PairedPc[]>([]);
  const [discovered, setDiscovered] = useState<DiscoveredPc[]>([]);
  const [connection, setConnection] = useState<Connection>({ status: 'idle' });
  const [latency, setLatency] = useState<LatencyStats | null>(null);
  const pairedRef = useRef<PairedPc[]>([]);

  const storePaired = useCallback(async (next: PairedPc[]) => {
    pairedRef.current = next;
    setPaired(next);
    await savePairedPcs(next);
  }, []);

  useEffect(() => {
    loadPairedPcs().then((pcs) => {
      pairedRef.current = pcs;
      setPaired(pcs);
    });
  }, []);

  useEffect(() => {
    if (!engine) return;
    const subs = [
      engine.addListener('onPcFound', (pc) =>
        setDiscovered((list) => [...list.filter((p) => p.name !== pc.name), pc]),
      ),
      engine.addListener('onPcLost', ({ name }) => setDiscovered((list) => list.filter((p) => p.name !== name))),
      engine.addListener('onConnectionState', (e) => {
        if (e.state === 'disconnected') {
          setConnection({ status: 'disconnected', reason: e.reason });
          setLatency(null);
        }
      }),
      engine.addListener('onLatency', setLatency),
    ];
    engine.startDiscovery();
    return () => {
      subs.forEach((s) => s.remove());
      engine?.stopDiscovery();
    };
  }, []);

  // Follow address changes of paired PCs (DHCP) through discovery; the pinned fingerprint must match.
  useEffect(() => {
    const current = pairedRef.current;
    const next = current.map((pc) => {
      const seen = discovered.find((d) => d.pcId === pc.pcId && d.fingerprint === pc.fingerprint);
      return seen && (seen.host !== pc.host || seen.port !== pc.port) ? { ...pc, host: seen.host, port: seen.port } : pc;
    });
    if (next.some((pc, i) => pc !== current[i])) storePaired(next);
  }, [discovered, storePaired]);

  const pair = useCallback(
    async (host: string, port: number, expectedFingerprint: string | null, code: string) => {
      const e = requireEngine();
      const device = e.getDeviceInfo();
      const r = await e.pair(host, port, expectedFingerprint, code, device.deviceId, device.deviceName);
      const pc: PairedPc = { pcId: r.pcId, pcName: r.pcName, fingerprint: r.fingerprint, host, port, deviceToken: r.deviceToken };
      await storePaired([...pairedRef.current.filter((p) => p.pcId !== pc.pcId), pc]);
      return pc;
    },
    [storePaired],
  );

  const connect = useCallback(async (pc: PairedPc) => {
    const e = requireEngine();
    const device = e.getDeviceInfo();
    setConnection({ status: 'connecting', pcId: pc.pcId });
    try {
      const r = await e.connect(pc.host, pc.port, pc.fingerprint, device.deviceId, device.deviceName, pc.deviceToken);
      setConnection({ status: 'connected', pcId: pc.pcId, layoutName: r.layoutName, labels: r.labels });
    } catch (err) {
      setConnection({ status: 'idle' });
      throw err;
    }
  }, []);

  const disconnect = useCallback(() => engine?.disconnect(), []);

  const forget = useCallback(
    (pcId: string) => storePaired(pairedRef.current.filter((p) => p.pcId !== pcId)),
    [storePaired],
  );

  const value = useMemo(
    () => ({ available: engine != null, paired, discovered, connection, latency, pair, connect, disconnect, forget }),
    [paired, discovered, connection, latency, pair, connect, disconnect, forget],
  );
  return <PcContext.Provider value={value}>{children}</PcContext.Provider>;
}
