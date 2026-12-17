import { Stack } from 'expo-router';
import { StatusBar } from 'expo-status-bar';

import { colors } from '../components/ui';
import { PcProvider } from '../state/PcProvider';

export default function RootLayout() {
  return (
    <PcProvider>
      <StatusBar style="light" />
      <Stack
        screenOptions={{
          headerStyle: { backgroundColor: colors.bg },
          headerTintColor: colors.text,
          contentStyle: { backgroundColor: colors.bg },
        }}>
        <Stack.Screen name="index" options={{ title: 'GamePad' }} />
        <Stack.Screen name="scan" options={{ title: 'Scan pairing code' }} />
        <Stack.Screen name="manual" options={{ title: 'Pair with a code' }} />
        <Stack.Screen name="pad" options={{ headerShown: false }} />
      </Stack>
    </PcProvider>
  );
}
