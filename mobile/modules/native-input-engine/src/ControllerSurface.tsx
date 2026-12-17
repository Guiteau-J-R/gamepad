import { requireNativeView } from 'expo';
import type { ViewProps } from 'react-native';

import NativeInputEngine from './NativeInputEngineModule';

export interface ControllerSurfaceProps extends ViewProps {
  /** Compiled layout JSON: components with normalized boxes and protocol key indices. */
  layout: string;
  /** Components currently pressed or toggled on, for highlighting. */
  onActiveChange?: (event: { nativeEvent: { ids: string[] } }) => void;
}

/**
 * Transparent play-mode surface. Touches are handled in native code and sent straight to the input
 * engine; JS only receives highlight events. Null without a development build.
 */
export const ControllerSurface = NativeInputEngine
  ? requireNativeView<ControllerSurfaceProps>('NativeInputEngine')
  : null;
