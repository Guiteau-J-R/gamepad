import { useRef } from 'react';
import { GestureResponderEvent, StyleSheet, Text, View, ViewStyle } from 'react-native';

import { colors } from './ui';

/** Relative trackpad from raw touch events: one finger moves the pointer, two fingers scroll. */
export function Trackpad(props: {
  sensitivity: number;
  onMove: (dx: number, dy: number) => void;
  /** In 1/120 notch units, +up. */
  onScroll: (vertical: number) => void;
  style?: ViewStyle;
}) {
  const last = useRef(new Map<number, { x: number; y: number }>());
  const remainder = useRef({ x: 0, y: 0, scroll: 0 });

  const onStart = (e: GestureResponderEvent) => {
    e.nativeEvent.changedTouches.forEach((t) => last.current.set(t.identifier, { x: t.pageX, y: t.pageY }));
  };
  const onEnd = (e: GestureResponderEvent) => {
    e.nativeEvent.changedTouches.forEach((t) => last.current.delete(t.identifier));
  };
  const onMove = (e: GestureResponderEvent) => {
    let dx = 0;
    let dy = 0;
    let n = 0;
    e.nativeEvent.changedTouches.forEach((t) => {
      const prev = last.current.get(t.identifier);
      if (!prev) return; // a touch that started outside the trackpad
      dx += t.pageX - prev.x;
      dy += t.pageY - prev.y;
      n++;
      last.current.set(t.identifier, { x: t.pageX, y: t.pageY });
    });
    if (n === 0) return;
    const r = remainder.current;
    if (last.current.size >= 2) {
      r.scroll += (dy / n) * 4; // finger down = content down = wheel up; 1 px = 4/120 notch
      const units = Math.trunc(r.scroll);
      r.scroll -= units;
      if (units !== 0) props.onScroll(units);
      return;
    }
    r.x += dx * props.sensitivity;
    r.y += dy * props.sensitivity;
    const ix = Math.trunc(r.x);
    const iy = Math.trunc(r.y);
    r.x -= ix;
    r.y -= iy;
    if (ix !== 0 || iy !== 0) props.onMove(ix, iy);
  };

  return (
    <View style={[styles.pad, props.style]} onTouchStart={onStart} onTouchMove={onMove} onTouchEnd={onEnd} onTouchCancel={onEnd}>
      <Text style={styles.hint}>Trackpad · 2 fingers to scroll</Text>
    </View>
  );
}

const styles = StyleSheet.create({
  pad: {
    borderRadius: 16,
    borderWidth: 1,
    borderColor: colors.border,
    backgroundColor: '#161b22',
    alignItems: 'center',
    justifyContent: 'flex-end',
    padding: 10,
  },
  hint: { color: colors.muted, fontSize: 13 },
});
