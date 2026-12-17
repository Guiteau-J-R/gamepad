# GamePad protocol — v1

Status: **frozen for the MVP** (Phase 0). The UDP state packet is final. The pairing handshake on the
control channel is specified at message level; its cryptographic details are finalized in Phase 2
(marked *TBD-P2*).

Spec reference: `specifications-sheet.txt` §4.5.

## 1. Transports

| Channel  | Transport       | Default port | Direction            | Purpose                                   |
| -------- | --------------- | ------------ | -------------------- | ----------------------------------------- |
| Discovery| mDNS / DNS-SD   | 5353         | PC advertises        | Service `_gamepad._tcp.local`             |
| Control  | TCP + TLS 1.3   | 47800        | phone → PC (connect) | Pairing, authentication, session setup    |
| Input    | UDP             | 47801        | phone → PC only      | Input state packets                       |

The Windows companion binds both sockets to private-network interfaces only (spec §6.3).

## 2. Input channel — state packet

The phone does not send events. It sends the **complete input state** in every packet; the PC diffs
consecutive states to produce key/button presses and releases.

### 2.1. Layout

All integers are **little-endian**. Total size: **75 bytes**.

| Offset | Size | Field      | Type      | Description                                                    |
| -----: | ---: | ---------- | --------- | -------------------------------------------------------------- |
|      0 |    1 | `version`  | u8        | Protocol version, `1`                                          |
|      1 |    1 | `type`     | u8        | `1` = STATE (other values reserved)                            |
|      2 |    4 | `session`  | u32       | Session id, assigned by the PC at `session_start`              |
|      6 |    4 | `seq`      | u32       | Sequence number, starts at 1, +1 per packet                    |
|     10 |   32 | `keys`     | bitmap256 | Held keys; bit *i* = key index *i* (see §3)                    |
|     42 |    1 | `buttons`  | u8        | Held mouse buttons: bit0 left, bit1 right, bit2 middle, bit3 X1 (button 4), bit4 X2 (button 5); bits 5–7 zero |
|     43 |    4 | `move_x`   | i32       | Cumulative cursor movement, X (pixels, +right)                 |
|     47 |    4 | `move_y`   | i32       | Cumulative cursor movement, Y (pixels, +down)                  |
|     51 |    4 | `scroll_v` | i32       | Cumulative vertical scroll (1/120 notch units, +up, like `WHEEL_DELTA`) |
|     55 |    4 | `scroll_h` | i32       | Cumulative horizontal scroll (1/120 notch units, +right)       |
|     59 |   16 | `tag`      | bytes     | AEAD authentication tag                                        |

Bitmap bit order: key index *i* is bit `i & 7` of byte `keys[i >> 3]`.

- **Header** = bytes 0–9 (sent in clear, authenticated as associated data).
- **Payload** = bytes 10–58 (49 bytes, encrypted).

### 2.2. Encryption

- Algorithm: ChaCha20-Poly1305 (RFC 8439).
- Key: 32-byte session key delivered over the TLS control channel in `session_start`. A new key is
  issued for every session.
- Nonce (12 bytes): `session` (u32 LE) ‖ `00 00 00 00` ‖ `seq` (u32 LE). Unique because `seq` never
  repeats within a session.
- Associated data: the 10-byte header.
- If `seq` would wrap past `0xFFFFFFFF`, the phone must open a new session first (at 125 Hz that is
  more than a year of continuous play).

### 2.3. Sending rules (phone)

1. Send every **8 ms** (125 Hz) while any contact is active or any key/button is held, and
   **immediately** on any change of `keys` or `buttons`.
2. When idle, send every **50 ms** (20 Hz). This is the presence signal; there is no separate heartbeat.
3. A short press (tap, click) stays set in the state for at least **30 ms**, so a single lost packet
   cannot swallow it.
4. Movement and scroll counters are **cumulative** and wrap around as two's-complement i32.
5. On voluntary disconnect, send one packet with empty `keys`/`buttons`, then `bye` on the control channel.

### 2.4. Receiving rules (PC)

1. Drop packets that are not 75 bytes, have an unknown `version`/`type`, an unknown `session`, or fail
   authentication.
2. Drop packets whose `seq` is **not greater** than the last accepted `seq` (handles reordering and duplicates).
3. Key and button changes: `pressed = new & ~old`, `released = old & ~new`. Send releases before presses.
4. Movement: `dx = new.move_x − old.move_x` computed with wrapping (unchecked) i32 subtraction; same for
   the other counters. A lost packet therefore loses no movement: the next one carries the difference.
5. The first accepted packet of a session is the baseline: its counters produce no movement.
6. If no valid packet arrives for **500 ms**, release every held key and button (`release_all`).
   The next valid packet becomes a new baseline.

### 2.5. Mapping from the v1.0 event list

| v1.0 event                              | v1 protocol                                    |
| --------------------------------------- | ---------------------------------------------- |
| `key_down` / `key_up`                   | Bit change in `keys`                           |
| `mouse_button_down` / `mouse_button_up` | Bit change in `buttons`                        |
| `mouse_move`                            | Change of `move_x` / `move_y`                  |
| `mouse_scroll`                          | Change of `scroll_v` / `scroll_h`              |
| `heartbeat`                             | Idle packets at 20 Hz                          |
| `release_all`                           | Empty state, or the 500 ms timeout             |
| `state_sync`                            | Implicit: every packet is the full state       |

## 3. Key indices

A key index is the **Windows scan code (set 1)**, with the extended flag folded into bit 7:

- Normal key: `index = scanCode` (0x01–0x7F)
- Extended key (`E0` prefix): `index = 0x80 | scanCode`

The PC turns an index back into a `SendInput` call with `wScan = index & 0x7F`, `KEYEVENTF_SCANCODE`,
plus `KEYEVENTF_EXTENDEDKEY` when bit 7 is set. Scan codes are used instead of virtual-key codes because
many games read raw keyboard input.

The list of keys offered by the app, with names and groups, is in [`keys.json`](keys.json). Names follow
the W3C `KeyboardEvent.code` values. `Pause` (E1 prefix) is not supported.

Key indices are **physical positions**, not characters: `KeyW` is the key above `KeyS`, which is
labelled "Z" on an AZERTY keyboard. The `label` values in `keys.json` are US QWERTY. So that the phone
can show the user's real key caps, the PC will send the label of each key index for its active layout
over the control channel (`keyboard_layout` message, *TBD-P2*).

## 4. Control channel

JSON objects, one per line (UTF-8, `\n`-terminated), over TLS 1.3. Every message has a `type` field.

### 4.1. Pairing (first connection)

The PC shows a QR code containing:

```json
{ "v": 1, "host": "192.168.1.20", "port": 47800, "fp": "<SHA-256 of the PC's TLS certificate, hex>", "secret": "<one-time pairing secret, base64url>" }
```

The phone connects with TLS and **accepts only the certificate matching `fp`**, then:

| # | Direction  | Message                                                                           |
| - | ---------- | --------------------------------------------------------------------------------- |
| 1 | phone → PC | `{"type":"hello","protocol":1,"deviceId":"<uuid>","deviceName":"Pixel 8"}`        |
| 2 | phone → PC | `{"type":"pair_request","secret":"<from QR>"}`                                    |
| 3 | PC → phone | `{"type":"pair_result","ok":true,"pcId":"<uuid>","pcName":"DESKTOP-1","deviceToken":"<base64url, 32 bytes>"}` |

The pairing secret is single-use and expires after 2 minutes. The phone stores `fp` and `deviceToken`;
the PC stores `deviceId` and a hash of `deviceToken` in its authorized-device list.

Manual pairing without a camera (IP address + 6-digit PIN shown on the PC): *TBD-P2*.

### 4.2. Session (every connection)

| # | Direction  | Message                                                                              |
| - | ---------- | ------------------------------------------------------------------------------------ |
| 1 | phone → PC | `{"type":"hello","protocol":1,"deviceId":"…","deviceName":"…"}`                      |
| 2 | phone → PC | `{"type":"auth","deviceToken":"…"}`                                                  |
| 3 | PC → phone | `{"type":"session_start","session":305419896,"udpPort":47801,"key":"<base64, 32 bytes>"}` |
| … | phone → PC | UDP state packets                                                                    |
| n | either     | `{"type":"bye"}` — closes the session; the PC releases all inputs                    |

Errors: `{"type":"error","code":"<code>","message":"…"}`, then the connection closes. Codes:
`protocol_mismatch`, `pairing_expired`, `pairing_invalid`, `unauthorized`, `busy` (another phone is in session).

The PC learns the phone's UDP source address from the first authenticated packet of the session.
If the TLS connection drops, the PC releases all inputs and ends the session.

## 5. Test vectors

[`test-vectors.json`](test-vectors.json) holds byte-exact packets. Every implementation (C#, Kotlin)
must encode and decode them identically. Phase 0 vectors are **plaintext** (payload not encrypted,
tag all zeros) and check the layout only; encrypted vectors are added in Phase 2.
