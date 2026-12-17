# GamePad protocol — v1

Status: **frozen for the MVP**. Phase 0 fixed the state packet layout; Phase 2 fixed encryption,
the PING/PONG packets, pairing and the control messages.

Spec reference: `specifications-sheet.txt` §4.5.

## 1. Transports

| Channel   | Transport           | Default port | Direction            | Purpose                                 |
| --------- | ------------------- | ------------ | -------------------- | --------------------------------------- |
| Discovery | mDNS / DNS-SD       | 5353         | PC advertises        | Service `_gamepad._tcp.local`           |
| Control   | TCP + TLS 1.2 / 1.3 | 47800        | phone → PC (connect) | Pairing, authentication, session setup  |
| Input     | UDP                 | 47801        | phone ↔ PC           | Input state packets, latency probes     |

TLS 1.3 is used when both ends support it (Windows 11); Windows 10 negotiates TLS 1.2.

The Windows companion accepts connections and packets only from private addresses (10/8, 172.16/12,
192.168/16, 169.254/16, loopback; IPv6 link-local and unique-local), so it is not reachable from the
Internet even on a machine with a public address.

### 1.1. Discovery record

The PC registers, through the Windows DNS-SD API:

- instance `<PC name>._gamepad._tcp.local`, port 47800
- TXT: `v=1`, `id=<pcId>`, `fp=<SHA-256 of the PC's TLS certificate, lowercase hex>`

`fp` is public: it lets a phone that already paired with this PC recognize it, and pin it. It does not
allow pairing.

## 2. Input channel (UDP)

### 2.1. Packet types

| Type | Name  | Size | Direction  | Payload (encrypted)                                        |
| ---: | ----- | ---: | ---------- | ---------------------------------------------------------- |
|    1 | STATE |   75 | phone → PC | complete input state (§2.2)                                |
|    2 | PING  |   34 | phone → PC | 8 bytes: phone clock, opaque to the PC                     |
|    3 | PONG  |   34 | PC → phone | the 8 bytes of the PING, echoed                            |

Every packet starts with the same 10-byte header and ends with a 16-byte tag:

| Offset | Size | Field     | Type | Description                                                     |
| -----: | ---: | --------- | ---- | --------------------------------------------------------------- |
|      0 |    1 | `version` | u8   | Protocol version, `1`                                           |
|      1 |    1 | `type`    | u8   | 1, 2 or 3                                                       |
|      2 |    4 | `session` | u32  | Session id, assigned by the PC at `session_start`               |
|      6 |    4 | `seq`     | u32  | STATE: sequence number. PING/PONG: probe id. Each starts at 1.  |

All integers are **little-endian**.

### 2.2. STATE payload

| Offset | Size | Field      | Type      | Description                                                    |
| -----: | ---: | ---------- | --------- | -------------------------------------------------------------- |
|     10 |   32 | `keys`     | bitmap256 | Held keys; bit *i* = key index *i* (see §3)                    |
|     42 |    1 | `buttons`  | u8        | Held mouse buttons: bit0 left, bit1 right, bit2 middle, bit3 X1 (button 4), bit4 X2 (button 5); bits 5–7 zero |
|     43 |    4 | `move_x`   | i32       | Cumulative cursor movement, X (pixels, +right)                 |
|     47 |    4 | `move_y`   | i32       | Cumulative cursor movement, Y (pixels, +down)                  |
|     51 |    4 | `scroll_v` | i32       | Cumulative vertical scroll (1/120 notch units, +up, like `WHEEL_DELTA`) |
|     55 |    4 | `scroll_h` | i32       | Cumulative horizontal scroll (1/120 notch units, +right)       |
|     59 |   16 | `tag`      | bytes     | AEAD authentication tag                                        |

Bitmap bit order: key index *i* is bit `i & 7` of byte `keys[i >> 3]`.

### 2.3. Encryption

- Algorithm: ChaCha20-Poly1305 (RFC 8439), 16-byte tag.
- Key: 32-byte session key delivered over the TLS control channel in `session_start`, new for every
  session. The same key protects both directions.
- Nonce (12 bytes): `session` (u32 LE) ‖ `type` (u8) ‖ `00 00 00` ‖ `seq` (u32 LE). Including the type
  keeps STATE, PING and PONG nonces apart; within a type, `seq` never repeats in a session.
- Associated data: the 10-byte header (sent in clear).
- Ciphertext replaces the payload in place; the tag follows it.
- If `seq` would wrap past `0xFFFFFFFF`, the phone must open a new session first (at 125 Hz that is
  more than a year of continuous play).

### 2.4. Sending rules (phone)

1. Send STATE every **8 ms** (125 Hz) while any contact is active or any key/button is held, and
   **immediately** on any change of `keys` or `buttons`.
2. When idle, send STATE every **50 ms** (20 Hz). This is the presence signal; there is no separate heartbeat.
3. A short press (tap, click) stays set in the state for at least **30 ms**, so a single lost packet
   cannot swallow it.
4. Movement and scroll counters are **cumulative** and wrap around as two's-complement i32.
5. Latency probes: PING about once per second; RTT = time of PONG − echoed clock.
6. On voluntary disconnect, send one STATE with empty `keys`/`buttons`, then `bye` on the control channel.

### 2.5. Receiving rules (PC)

1. Drop packets with a wrong size for their type, an unknown `version`/`type`, a `session` other than
   the active one, a non-private source address, or a failed tag.
2. STATE: drop packets whose `seq` is **not greater** than the last accepted `seq` (reordering, duplicates).
3. Key and button changes: `pressed = new & ~old`, `released = old & ~new`. Inject movement first, then
   releases, then presses, in one `SendInput` call. Modifiers (Ctrl, Shift, Alt, AltGr, Windows:
   indices `0x1D 0x9D 0x2A 0x36 0x38 0xB8 0xDB 0xDC`) are pressed before the other keys and released
   after them, so a combination sent in one packet (e.g. Shift+A) arrives in the right order.
   Otherwise keys go in ascending index order.
4. Movement: `dx = new.move_x − old.move_x` with wrapping i32 subtraction; same for the other counters.
   A lost packet therefore loses no movement: the next one carries the difference.
5. The first accepted STATE of a session (or after a timeout) is the baseline: its counters produce no movement.
6. If no valid STATE arrives for **500 ms**, release every held key and button (`release_all`).
7. PING: answer with a PONG to the packet's source address, if its id is greater than the last one.

### 2.6. Mapping from the v1.0 event list

| v1.0 event                              | v1 protocol                                    |
| --------------------------------------- | ---------------------------------------------- |
| `key_down` / `key_up`                   | Bit change in `keys`                           |
| `mouse_button_down` / `mouse_button_up` | Bit change in `buttons`                        |
| `mouse_move`                            | Change of `move_x` / `move_y`                  |
| `mouse_scroll`                          | Change of `scroll_v` / `scroll_h`              |
| `heartbeat`                             | Idle STATE packets at 20 Hz                    |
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
labelled "Z" on an AZERTY keyboard. The `label` values in `keys.json` are US QWERTY; after each
`session_start` the PC sends the labels of its active layout (`keyboard_layout`, §4.3).

## 4. Control channel (TCP + TLS)

JSON objects, one per line (UTF-8, `\n`-terminated, at most 64 KiB per line). Every message has a
`type` field. Binary values are base64 (standard alphabet, with padding).

The PC's TLS certificate is self-signed (ECDSA P-256) and stays the same across restarts. Its
**fingerprint** `fp` is the SHA-256 of the certificate's DER encoding. After pairing, the phone accepts
only the certificate whose fingerprint it stored.

### 4.1. Pairing (first connection)

The PC opens a pairing window of 2 minutes and shows a **pairing code**: 8 characters of Crockford
base32 (`0-9`, `A-Z` without `I L O U`), displayed `XXXX-XXXX` (40 bits). Before use, a code is
normalized: uppercase, `-` and spaces removed, `O`→`0`, `I` and `L`→`1`.

The PC shows the code as text and as a QR code containing:

```json
{ "v": 1, "host": "192.168.1.20", "port": 47800, "fp": "<hex>", "code": "ABCD2345", "pcId": "<uuid>", "pcName": "DESKTOP-1" }
```

With the QR code the phone knows `fp` before connecting and rejects any other certificate. With manual
entry (IP address + code) the phone accepts the certificate it sees; the proofs below then detect a
man in the middle, because each side's proof covers the certificate fingerprint it observed.

| # | Direction  | Message                                                                                |
| - | ---------- | -------------------------------------------------------------------------------------- |
| 1 | phone → PC | `{"type":"hello","protocol":1,"deviceId":"<uuid>","deviceName":"Pixel 8"}`             |
| 2 | PC → phone | `{"type":"hello","protocol":1,"pcId":"<uuid>","pcName":"DESKTOP-1"}`                   |
| 3 | phone → PC | `{"type":"pair_request","nonce":"<16 random bytes>"}`                                  |
| 4 | PC → phone | `{"type":"pair_challenge","nonce":"<16 random bytes>"}`                                |
| 5 | phone → PC | `{"type":"pair_proof","proof":"<32 bytes>"}`                                           |
| 6 | PC → phone | `{"type":"pair_result","proof":"<32 bytes>","deviceToken":"<32 random bytes>"}`        |

Proof computation, identical on both sides:

```
K = PBKDF2-HMAC-SHA256(password = normalized code (ASCII),
                       salt     = "gamepad-pair-v1" (ASCII) ‖ nonce_pc,
                       iterations = 100000, length = 32)
T = fp (32 raw bytes, as observed by the computing side) ‖ nonce_phone ‖ nonce_pc ‖ deviceId (UTF-8)
proof_phone = HMAC-SHA256(K, "phone" ‖ T)
proof_pc    = HMAC-SHA256(K, "pc" ‖ T)
```

- The PC checks `proof_phone`. A wrong proof ends the pairing window: the code cannot be retried,
  which rules out guessing it online. A man in the middle would need the code to forge either proof;
  recovering it offline from a transcript costs 2^40 × 100 000 PBKDF2 iterations, far more than the
  2-minute window allows.
- The phone checks `proof_pc` before storing anything; if it does not match, it drops the token.
- The phone stores `pcId`, `fp`, `deviceToken` (in secure storage) and the last known address. The PC
  stores `deviceId`, `deviceName` and SHA-256(`deviceToken`) in its authorized-device list.

### 4.2. Session (every connection)

| # | Direction  | Message                                                                                   |
| - | ---------- | ----------------------------------------------------------------------------------------- |
| 1 | phone → PC | `hello` (as above)                                                                        |
| 2 | PC → phone | `hello` (as above)                                                                        |
| 3 | phone → PC | `{"type":"auth","deviceToken":"…"}`                                                       |
| 4 | PC → phone | `{"type":"session_start","session":305419896,"udpPort":47801,"key":"<32 bytes>"}`         |
| 5 | PC → phone | `keyboard_layout` (§4.3)                                                                  |
| … | phone ↔ PC | UDP packets                                                                               |
| n | either     | `{"type":"bye"}`: closes the session; the PC releases all inputs                          |

- A new `auth` from the device that already has the session replaces that session.
- If the TLS connection drops, the PC releases all inputs and ends the session.
- The PC learns the phone's UDP address from the authenticated packets of the session.

### 4.3. Keyboard layout

```json
{ "type": "keyboard_layout", "name": "fr-FR", "labels": { "16": "A", "17": "Z", "42": "Shift", "200": "Up" } }
```

`labels` maps key indices (decimal strings) to the name Windows gives that key in the PC's active
layout (`GetKeyNameText`). The phone shows these names on key caps; keys without an entry keep the
label from `keys.json`.

### 4.4. Errors

`{"type":"error","code":"<code>","message":"…"}`, then the connection closes.

| Code                | Meaning                                                       |
| ------------------- | ------------------------------------------------------------- |
| `protocol_mismatch` | Unsupported protocol version                                  |
| `bad_message`       | Malformed JSON, unknown or unexpected message                 |
| `pairing_closed`    | No pairing window is open on the PC                           |
| `pairing_invalid`   | Wrong proof; the pairing window is now closed                 |
| `unauthorized`      | Unknown device or token                                       |
| `busy`              | Another device is in a session                                |

Timeouts: the PC closes a connection that sends nothing for 30 s before `session_start`.

## 5. Test vectors

[`test-vectors.json`](test-vectors.json) holds byte-exact data, regenerated by
[`tools/gen-vectors.mjs`](tools/gen-vectors.mjs). Every implementation (C#, Kotlin) must reproduce it:

- `vectors`: plaintext STATE layout (tag zeroed);
- `encrypted`: the same STATE vectors, plus a PING and a PONG, encrypted with the given key;
- `pairing`: a pairing transcript with the derived key and both proofs.
