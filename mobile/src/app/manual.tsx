import { router, useLocalSearchParams } from 'expo-router';
import { useState } from 'react';
import { ScrollView, StyleSheet, Text, TextInput } from 'react-native';

import { Button, colors, ErrorText, Muted } from '../components/ui';
import { DEFAULT_PORT, describeError } from '../state/engine';
import { usePcs } from '../state/PcProvider';

export default function Manual() {
  const params = useLocalSearchParams<{ host?: string; port?: string; fp?: string }>();
  const { pair } = usePcs();
  const [host, setHost] = useState(params.host ?? '');
  const [code, setCode] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const onPair = async () => {
    setBusy(true);
    setError(null);
    try {
      const port = Number(params.port) || DEFAULT_PORT;
      // Without a QR code, the pairing proofs authenticate the PC; a fingerprint from discovery is pinned if present.
      await pair(host.trim(), port, params.fp || null, code);
      router.back();
    } catch (e) {
      setError(describeError(e));
    } finally {
      setBusy(false);
    }
  };

  const codeLength = code.replace(/[-\s]/g, '').length;

  return (
    <ScrollView contentContainerStyle={styles.content} keyboardShouldPersistTaps="handled">
      <Muted>Use the address and the code shown by the companion on your PC.</Muted>
      <Text style={styles.label}>PC address</Text>
      <TextInput
        style={styles.input}
        value={host}
        onChangeText={setHost}
        placeholder="192.168.1.20"
        placeholderTextColor={colors.muted}
        keyboardType="numbers-and-punctuation"
        autoCapitalize="none"
        autoCorrect={false}
      />
      <Text style={styles.label}>Pairing code</Text>
      <TextInput
        style={[styles.input, styles.code]}
        value={code}
        onChangeText={setCode}
        placeholder="XXXX-XXXX"
        placeholderTextColor={colors.muted}
        autoCapitalize="characters"
        autoCorrect={false}
        maxLength={10}
      />
      <Muted>A code works once: if it is wrong, open pairing again on the PC.</Muted>
      <ErrorText>{error}</ErrorText>
      <Button title="Pair" busy={busy} disabled={!host.trim() || codeLength !== 8} onPress={onPair} />
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  content: { padding: 16, gap: 10 },
  label: { color: colors.text, fontSize: 15, fontWeight: '600', marginTop: 6 },
  input: {
    backgroundColor: colors.card,
    borderColor: colors.border,
    borderWidth: 1,
    borderRadius: 10,
    color: colors.text,
    fontSize: 18,
    paddingHorizontal: 12,
    minHeight: 48,
  },
  code: { letterSpacing: 4, fontSize: 22 },
});
