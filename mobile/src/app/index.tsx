import { router } from 'expo-router';
import { useState } from 'react';
import { Alert, ScrollView, StyleSheet, Text, View } from 'react-native';

import { Button, Card, colors, ErrorText, Muted } from '../components/ui';
import { describeError } from '../state/engine';
import { usePcs } from '../state/PcProvider';
import type { PairedPc } from '../state/storage';

export default function Home() {
  const { available, paired, discovered, connection, connect, forget } = usePcs();
  const [error, setError] = useState<string | null>(null);

  if (!available) {
    return (
      <View style={styles.content}>
        <Card>
          <Text style={styles.title}>Development build required</Text>
          <Muted>The GamePad engine is native code, so this app cannot run in Expo Go. Build it with &quot;npm run android&quot;.</Muted>
        </Card>
      </View>
    );
  }

  const onConnect = async (pc: PairedPc) => {
    setError(null);
    try {
      await connect(pc);
      router.push('/pad');
    } catch (e) {
      setError(describeError(e));
    }
  };

  const onForget = (pc: PairedPc) =>
    Alert.alert(`Forget ${pc.pcName}?`, 'You will need to pair again. Also remove this phone in the companion.', [
      { text: 'Cancel', style: 'cancel' },
      { text: 'Forget', style: 'destructive', onPress: () => forget(pc.pcId) },
    ]);

  const unpaired = discovered.filter((d) => !paired.some((p) => p.pcId === d.pcId));
  const lastReason = connection.status === 'disconnected' ? connection.reason : null;

  return (
    <ScrollView contentContainerStyle={styles.content}>
      <Text style={styles.section}>Your PCs</Text>
      {paired.length === 0 && <Muted>No paired PC yet. Start the companion on your PC and pair below.</Muted>}
      {paired.map((pc) => {
        const online = discovered.some((d) => d.pcId === pc.pcId);
        const busy = connection.status === 'connecting' && connection.pcId === pc.pcId;
        return (
          <Card key={pc.pcId}>
            <View style={styles.row}>
              <View style={[styles.dot, online && styles.online]} />
              <Text style={styles.title}>{pc.pcName}</Text>
            </View>
            <Muted>
              {online ? 'On this network' : 'Not seen on this network'} · {pc.host}:{pc.port}
            </Muted>
            <View style={styles.row}>
              <Button title="Connect" busy={busy} onPress={() => onConnect(pc)} style={styles.flex} />
              <Button title="Forget" kind="plain" onPress={() => onForget(pc)} />
            </View>
          </Card>
        );
      })}
      <ErrorText>{error}</ErrorText>
      {lastReason && !error ? <Muted>Last session ended: {lastReason}</Muted> : null}

      <Text style={styles.section}>Pair a PC</Text>
      <Muted>In the companion on your PC, press &quot;p&quot; to show a QR code and a code.</Muted>
      <Button title="Scan QR code" onPress={() => router.push('/scan')} />
      <Button title="Enter address and code" kind="plain" onPress={() => router.push('/manual')} />
      {unpaired.map((d) => (
        <Card key={d.name}>
          <Text style={styles.title}>{d.name}</Text>
          <Muted>Found on this network · {d.host}</Muted>
          <Button
            title="Pair with code"
            kind="plain"
            onPress={() =>
              router.push({ pathname: '/manual', params: { host: d.host, port: String(d.port), fp: d.fingerprint ?? '' } })
            }
          />
        </Card>
      ))}
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  content: { padding: 16, gap: 12 },
  section: { color: colors.text, fontSize: 20, fontWeight: '700', marginTop: 8 },
  title: { color: colors.text, fontSize: 17, fontWeight: '600' },
  row: { flexDirection: 'row', alignItems: 'center', gap: 10 },
  flex: { flex: 1 },
  dot: { width: 10, height: 10, borderRadius: 5, backgroundColor: colors.border },
  online: { backgroundColor: colors.ok },
});
