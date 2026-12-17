import { router } from 'expo-router';
import { useEffect } from 'react';
import { StyleSheet, Text, useWindowDimensions, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { TouchKey } from '../components/TouchKey';
import { Trackpad } from '../components/Trackpad';
import { Button, colors, Muted } from '../components/ui';
import { keyByCode } from '../protocol/keys';
import { Buttons, engine } from '../state/engine';
import { usePcs } from '../state/PcProvider';

const KEY_ROWS = [
  ['KeyQ', 'KeyW', 'KeyE'],
  ['KeyA', 'KeyS', 'KeyD'],
  ['ShiftLeft', 'ControlLeft', 'Space'],
  ['Escape', 'Tab', 'Enter'],
];

/** Phase 2 test pad: fixed keys, mouse buttons and a trackpad, to check the link end to end. */
export default function Pad() {
  const { connection, latency, disconnect, paired } = usePcs();
  const { width, height } = useWindowDimensions();

  useEffect(() => {
    if (connection.status !== 'connected' && connection.status !== 'connecting' && router.canGoBack()) router.back();
  }, [connection.status]);

  // Leaving the screen ends the session, so no key can stay held on the PC.
  useEffect(() => () => engine?.disconnect(), []);

  const labels = connection.status === 'connected' ? connection.labels : {};
  const pcName = connection.status === 'connected' ? paired.find((p) => p.pcId === connection.pcId)?.pcName : undefined;

  const key = (code: string) => {
    const k = keyByCode(code);
    if (!k) return null;
    return (
      <TouchKey
        key={code}
        label={labels[String(k.index)] ?? k.label}
        onChange={(down) => engine?.setKey(k.index, down)}
        style={styles.key}
      />
    );
  };
  const mouse = (label: string, bit: number) => (
    <TouchKey key={label} label={label} onChange={(down) => engine?.setButton(bit, down)} style={styles.key} />
  );

  return (
    <SafeAreaView style={styles.page}>
      <View style={styles.header}>
        <View style={styles.flex}>
          <Text style={styles.title}>{pcName ?? 'Connected'}</Text>
          <Muted>
            {latency && latency.received > 0
              ? `RTT ${latency.averageMs.toFixed(1)} ms · p95 ${latency.p95Ms.toFixed(1)} ms · ${latency.received}/${latency.sent} pings`
              : 'Measuring latency…'}
          </Muted>
        </View>
        <Button title="Disconnect" kind="danger" onPress={disconnect} />
      </View>

      <View style={[styles.body, width > height && styles.bodyLandscape]}>
        <View style={styles.side}>
          {KEY_ROWS.map((row) => (
            <View key={row.join()} style={styles.row}>
              {row.map(key)}
            </View>
          ))}
        </View>
        <View style={styles.side}>
          <Trackpad
            style={styles.trackpad}
            sensitivity={1.5}
            onMove={(dx, dy) => engine?.move(dx, dy)}
            onScroll={(v) => engine?.scroll(v, 0)}
          />
          <View style={styles.row}>
            {mouse('Left', Buttons.left)}
            {mouse('Middle', Buttons.middle)}
            {mouse('Right', Buttons.right)}
          </View>
          <View style={styles.row}>
            {mouse('Btn 4', Buttons.x1)}
            {mouse('Btn 5', Buttons.x2)}
          </View>
        </View>
      </View>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  page: { flex: 1, backgroundColor: colors.bg },
  header: { flexDirection: 'row', alignItems: 'center', padding: 12, gap: 12 },
  title: { color: colors.text, fontSize: 17, fontWeight: '700' },
  flex: { flex: 1 },
  body: { flex: 1, padding: 12, gap: 12 },
  bodyLandscape: { flexDirection: 'row' },
  side: { flex: 1, gap: 10, justifyContent: 'center' },
  row: { flexDirection: 'row', gap: 10 },
  key: { flex: 1 },
  trackpad: { flex: 1, minHeight: 140 },
});
