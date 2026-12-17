import { useRef, useState } from 'react';
import { GestureResponderEvent, StyleSheet, Text, View, ViewStyle } from 'react-native';

import { colors } from './ui';

/**
 * A key driven by raw touch events, so several keys and the trackpad can be held at the same time
 * (the responder system allows only one active touch target). Phase 3 replaces this with native touch capture.
 */
export function TouchKey(props: { label: string; onChange: (down: boolean) => void; style?: ViewStyle }) {
  const touches = useRef(new Set<number>());
  const downRef = useRef(false);
  const [down, setDown] = useState(false);

  const update = () => {
    const isDown = touches.current.size > 0;
    if (isDown !== downRef.current) {
      downRef.current = isDown;
      setDown(isDown);
      props.onChange(isDown);
    }
  };
  const onStart = (e: GestureResponderEvent) => {
    e.nativeEvent.changedTouches.forEach((t) => touches.current.add(t.identifier));
    update();
  };
  const onEnd = (e: GestureResponderEvent) => {
    e.nativeEvent.changedTouches.forEach((t) => touches.current.delete(t.identifier));
    update();
  };

  return (
    <View style={[styles.key, down && styles.down, props.style]} onTouchStart={onStart} onTouchEnd={onEnd} onTouchCancel={onEnd}>
      <Text style={styles.label} numberOfLines={1} adjustsFontSizeToFit>
        {props.label}
      </Text>
    </View>
  );
}

const styles = StyleSheet.create({
  key: {
    borderRadius: 12,
    borderWidth: 1,
    borderColor: colors.border,
    backgroundColor: colors.card,
    alignItems: 'center',
    justifyContent: 'center',
    minWidth: 56,
    minHeight: 56,
  },
  down: { backgroundColor: colors.accent, borderColor: colors.accent },
  label: { color: colors.text, fontSize: 18, fontWeight: '700', paddingHorizontal: 6 },
});
