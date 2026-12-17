import { NativeModule, requireOptionalNativeModule } from 'expo';

declare class NativeInputEngineModule extends NativeModule<{}> {
  readonly protocolVersion: number;
  readonly packetSize: number;
  /** Debug helper: encodes a plaintext state packet as lowercase hex. */
  encodeStatePacketHex(
    session: number,
    seq: number,
    keys: number[],
    buttons: number,
    moveX: number,
    moveY: number,
  ): string;
}

/** Null when running without a development build (e.g. in Expo Go). */
export default requireOptionalNativeModule<NativeInputEngineModule>('NativeInputEngine');
