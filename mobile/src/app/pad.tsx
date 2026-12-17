import { useKeepAwake } from 'expo-keep-awake';
import { router } from 'expo-router';
import * as ScreenOrientation from 'expo-screen-orientation';
import { StatusBar } from 'expo-status-bar';
import { useEffect, useMemo, useState } from 'react';
import { LayoutChangeEvent, Pressable, StyleSheet, Text, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { ControllerSurface } from '../../modules/native-input-engine';
import { ControllerRenderer } from '../components/ControllerRenderer';
import { colors } from '../components/ui';
import { compileLayout } from '../layout/compile';
import { BUILTIN_LAYOUTS } from '../layout/defaults';
import type { Orientation } from '../layout/types';
import { engine } from '../state/engine';
import { usePcs } from '../state/PcProvider';

const LOCKS: Record<Orientation, ScreenOrientation.OrientationLock> = {
  landscape: ScreenOrientation.OrientationLock.LANDSCAPE,
  portrait: ScreenOrientation.OrientationLock.PORTRAIT_UP,
};

/** Play mode: the layout fills the screen, locked to its orientation; touches go through native code. */
export default function Pad() {
  useKeepAwake();
  const { connection, latency, disconnect } = usePcs();
  const [layoutIndex, setLayoutIndex] = useState(0);
  const [size, setSize] = useState({ width: 0, height: 0 });
  const [active, setActive] = useState<ReadonlySet<string>>(new Set());

  const layout = BUILTIN_LAYOUTS[layoutIndex];
  const compiled = useMemo(() => compileLayout(layout), [layout]);
  const labels = connection.status === 'connected' ? connection.labels : {};

  useEffect(() => {
    if (connection.status !== 'connected' && connection.status !== 'connecting' && router.canGoBack()) router.back();
  }, [connection.status]);

  useEffect(() => {
    ScreenOrientation.lockAsync(LOCKS[layout.orientation]).catch(() => {});
  }, [layout.orientation]);

  // Leaving play mode ends the session (no key can stay held on the PC) and frees the orientation.
  useEffect(
    () => () => {
      engine?.disconnect();
      ScreenOrientation.unlockAsync().catch(() => {});
    },
    [],
  );

  const onLayout = (e: LayoutChangeEvent) => {
    const { width, height } = e.nativeEvent.layout;
    setSize({ width, height });
  };

  const rtt =
    latency && latency.received > 0 ? `${latency.averageMs.toFixed(1)} ms · p95 ${latency.p95Ms.toFixed(1)}` : '…';
  const rttColor = !latency || latency.received === 0 ? colors.muted : latency.p95Ms > 30 ? colors.danger : colors.ok;

  return (
    <SafeAreaView style={styles.page} edges={['left', 'right', 'bottom']}>
      <StatusBar hidden />
      <View style={styles.bar}>
        <Text style={[styles.barText, { color: rttColor }]}>RTT {rtt}</Text>
        <View style={styles.barActions}>
          <BarButton
            title={layout.name}
            onPress={() => setLayoutIndex((i) => (i + 1) % BUILTIN_LAYOUTS.length)}
          />
          <BarButton title="Disconnect" danger onPress={disconnect} />
        </View>
      </View>
      <View style={styles.surface} onLayout={onLayout}>
        {size.width > 0 && (
          <ControllerRenderer layout={layout} width={size.width} height={size.height} active={active} pcLabels={labels} />
        )}
        {ControllerSurface && (
          <ControllerSurface
            style={StyleSheet.absoluteFill}
            layout={compiled}
            onActiveChange={(e) => setActive(new Set(e.nativeEvent.ids))}
          />
        )}
      </View>
    </SafeAreaView>
  );
}

function BarButton(props: { title: string; onPress: () => void; danger?: boolean }) {
  return (
    <Pressable
      onPress={props.onPress}
      hitSlop={6}
      style={({ pressed }) => [styles.barButton, props.danger && styles.barDanger, pressed && styles.pressed]}>
      <Text style={[styles.barButtonText, props.danger && { color: colors.danger }]}>{props.title}</Text>
    </Pressable>
  );
}

const styles = StyleSheet.create({
  page: { flex: 1, backgroundColor: colors.bg },
  bar: {
    height: 34,
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    paddingHorizontal: 10,
  },
  barText: { fontSize: 12, fontVariant: ['tabular-nums'] },
  barActions: { flexDirection: 'row', gap: 8 },
  barButton: {
    paddingHorizontal: 10,
    height: 26,
    borderRadius: 13,
    borderWidth: 1,
    borderColor: colors.border,
    justifyContent: 'center',
  },
  barDanger: { borderColor: colors.danger },
  barButtonText: { color: colors.text, fontSize: 12, fontWeight: '600' },
  pressed: { opacity: 0.6 },
  surface: { flex: 1, margin: 6 },
});
