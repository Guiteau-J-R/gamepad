import { StatusBar } from 'expo-status-bar';
import { StyleSheet, Text, View } from 'react-native';

import NativeInputEngine from './modules/native-input-engine';
import { KEYS } from './src/protocol/keys';

export default function App() {
  return (
    <View style={styles.container}>
      <Text style={styles.title}>GamePad</Text>
      <Text style={styles.line}>Phase 0 skeleton</Text>
      <Text style={styles.line}>
        Native engine:{' '}
        {NativeInputEngine
          ? `protocol v${NativeInputEngine.protocolVersion}, ${NativeInputEngine.packetSize}-byte packets`
          : 'not available (needs a development build)'}
      </Text>
      <Text style={styles.line}>{KEYS.length} keys in the shared key table</Text>
      <StatusBar style="light" />
    </View>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1, backgroundColor: '#111418', alignItems: 'center', justifyContent: 'center', gap: 8 },
  title: { color: '#fff', fontSize: 28, fontWeight: '600' },
  line: { color: '#b8c0cc', fontSize: 15 },
});
