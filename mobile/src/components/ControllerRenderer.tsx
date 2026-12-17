import { memo } from 'react';
import { StyleSheet, Text, View } from 'react-native';

import { componentLabel } from '../layout/compile';
import type { ControllerComponent, Layout } from '../layout/types';
import { colors } from './ui';

/**
 * Draws a layout from its normalized coordinates (spec §8.4). Display only: in play mode the native
 * ControllerSurface on top handles touches. Phase 4's editor reuses it.
 */
export function ControllerRenderer(props: {
  layout: Layout;
  width: number;
  height: number;
  active: ReadonlySet<string>;
  pcLabels: Record<string, string>;
}) {
  const { layout, width, height, active, pcLabels } = props;
  return (
    <View style={StyleSheet.absoluteFill} pointerEvents="none">
      {layout.components.map((c) => (
        <ComponentView
          key={c.id}
          component={c}
          label={componentLabel(c, pcLabels)}
          active={active.has(c.id)}
          width={width}
          height={height}
        />
      ))}
    </View>
  );
}

const ComponentView = memo(function ComponentView(props: {
  component: ControllerComponent;
  label: string;
  active: boolean;
  width: number;
  height: number;
}) {
  const { component: c, label, active, width, height } = props;
  const w = c.w * width;
  const h = c.h * height;
  const isPad = c.type === 'trackpad';
  const radius = c.shape === 'circle' ? Math.min(w, h) / 2 : isPad ? 16 : 12;
  const fontSize = Math.max(11, Math.min(22, h * 0.32, (w / Math.max(label.length, 1)) * 1.6));

  return (
    <View
      style={[
        styles.component,
        {
          left: c.x * width,
          top: c.y * height,
          width: w,
          height: h,
          borderRadius: radius,
          opacity: c.opacity ?? 1,
          backgroundColor: active && !isPad ? colors.accent : (c.color ?? (isPad ? colors.pad : colors.card)),
          borderColor: active ? colors.accent : colors.border,
        },
      ]}>
      {isPad ? (
        <Text style={styles.padHint}>{c.label ?? (c.scroll ? 'Trackpad · 2 fingers scroll' : 'Trackpad')}</Text>
      ) : (
        // A single word shrinks to fit instead of breaking in the middle ("Backsp-ace").
        <Text style={[styles.label, { fontSize }]} numberOfLines={/\s/.test(label) ? 2 : 1} adjustsFontSizeToFit minimumFontScale={0.5}>
          {label}
        </Text>
      )}
    </View>
  );
});

const styles = StyleSheet.create({
  component: {
    position: 'absolute',
    borderWidth: 1,
    alignItems: 'center',
    justifyContent: 'center',
    overflow: 'hidden',
  },
  label: { color: colors.text, fontWeight: '700', textAlign: 'center', paddingHorizontal: 4 },
  padHint: { color: colors.muted, fontSize: 13, position: 'absolute', bottom: 8 },
});
