import { CameraView, useCameraPermissions } from 'expo-camera';
import { router } from 'expo-router';
import { useRef, useState } from 'react';
import { StyleSheet, View } from 'react-native';

import { Button, Card, ErrorText, Muted } from '../components/ui';
import { describeError } from '../state/engine';
import { usePcs } from '../state/PcProvider';
import { parsePairingQr } from '../state/qr';

export default function Scan() {
  const [permission, requestPermission] = useCameraPermissions();
  const { pair } = usePcs();
  const [status, setStatus] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const busy = useRef(false);

  if (!permission) return null;

  if (!permission.granted) {
    return (
      <View style={styles.padded}>
        <Card>
          <Muted>The camera is used only to read the pairing QR code shown by your PC.</Muted>
          <Button title="Allow camera" onPress={requestPermission} />
          <Button title="Enter the code instead" kind="plain" onPress={() => router.replace('/manual')} />
        </Card>
      </View>
    );
  }

  const onScanned = async (data: string) => {
    if (busy.current) return;
    const qr = parsePairingQr(data);
    if (!qr) {
      setError('This is not a GamePad pairing code.');
      return;
    }
    busy.current = true;
    setError(null);
    setStatus(`Pairing with ${qr.pcName}…`);
    try {
      await pair(qr.host, qr.port, qr.fp, qr.code);
      router.back();
    } catch (e) {
      setStatus(null);
      setError(describeError(e));
      // The code is spent after one attempt; leave time to read the message before scanning again.
      setTimeout(() => (busy.current = false), 2000);
    }
  };

  return (
    <View style={styles.page}>
      <CameraView
        style={styles.camera}
        barcodeScannerSettings={{ barcodeTypes: ['qr'] }}
        onBarcodeScanned={({ data }) => onScanned(data)}
      />
      <View style={styles.padded}>
        <Muted>{status ?? 'Point the camera at the QR code in the companion window.'}</Muted>
        <ErrorText>{error}</ErrorText>
      </View>
    </View>
  );
}

const styles = StyleSheet.create({
  page: { flex: 1 },
  padded: { padding: 16, gap: 10 },
  camera: { flex: 1 },
});
