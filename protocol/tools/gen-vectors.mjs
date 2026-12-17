// Independent reference implementation of protocol v1 (PROTOCOL.md), using Node's crypto.
// Regenerates the derived fields of ../test-vectors.json:
//   vectors[].hex             plaintext STATE layout (tag zeroed)
//   encrypted[].hex           encrypted packets (STATE, PING, PONG)
//   pairing.{key,proof_*}     pairing key derivation and proofs
// Usage: node protocol/tools/gen-vectors.mjs
import { createCipheriv, createHmac, pbkdf2Sync } from "node:crypto";
import { readFileSync, writeFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

const file = fileURLToPath(new URL("../test-vectors.json", import.meta.url));
const doc = JSON.parse(readFileSync(file, "utf8"));

const TYPE = { state: 1, ping: 2, pong: 3 };

function header(type, session, seq) {
  const b = Buffer.alloc(10);
  b.writeUInt8(1, 0);
  b.writeUInt8(type, 1);
  b.writeUInt32LE(session, 2);
  b.writeUInt32LE(seq, 6);
  return b;
}

function statePayload(v) {
  const b = Buffer.alloc(49);
  for (const k of v.keys) b[k >> 3] |= 1 << (k & 7);
  b.writeUInt8(v.buttons, 32);
  b.writeInt32LE(v.move_x, 33);
  b.writeInt32LE(v.move_y, 37);
  b.writeInt32LE(v.scroll_v, 41);
  b.writeInt32LE(v.scroll_h, 45);
  return b;
}

function nonce(type, session, seq) {
  const n = Buffer.alloc(12);
  n.writeUInt32LE(session, 0);
  n.writeUInt8(type, 4);
  n.writeUInt32LE(seq, 8);
  return n;
}

function seal(key, type, session, seq, payload) {
  const h = header(type, session, seq);
  const c = createCipheriv("chacha20-poly1305", key, nonce(type, session, seq), { authTagLength: 16 });
  c.setAAD(h, { plaintextLength: payload.length });
  const ct = Buffer.concat([c.update(payload), c.final()]);
  return Buffer.concat([h, ct, c.getAuthTag()]).toString("hex");
}

// Plaintext layout
for (const v of doc.vectors) {
  v.hex = Buffer.concat([header(TYPE.state, v.session, v.seq), statePayload(v), Buffer.alloc(16)]).toString("hex");
}

// Encrypted packets
const key = Buffer.from(doc.encryption.key, "hex");
doc.encrypted = [
  ...doc.vectors.map((v) => ({ name: v.name, type: "state", hex: seal(key, TYPE.state, v.session, v.seq, statePayload(v)) })),
  ...doc.encryption.probes.map((p) => ({
    name: p.name, type: p.type,
    hex: seal(key, TYPE[p.type], p.session, p.seq, Buffer.from(p.payload, "hex")),
  })),
];

// Pairing
const p = doc.pairing;
const salt = Buffer.concat([Buffer.from("gamepad-pair-v1", "ascii"), Buffer.from(p.nonce_pc, "hex")]);
const k = pbkdf2Sync(Buffer.from(p.code_normalized, "ascii"), salt, 100000, 32, "sha256");
const t = Buffer.concat([
  Buffer.from(p.fp, "hex"), Buffer.from(p.nonce_phone, "hex"), Buffer.from(p.nonce_pc, "hex"),
  Buffer.from(p.device_id, "utf8"),
]);
p.key = k.toString("hex");
p.proof_phone = createHmac("sha256", k).update(Buffer.concat([Buffer.from("phone"), t])).digest("hex");
p.proof_pc = createHmac("sha256", k).update(Buffer.concat([Buffer.from("pc"), t])).digest("hex");

writeFileSync(file, JSON.stringify(doc, null, 2) + "\n");
console.log(`${doc.vectors.length} plaintext, ${doc.encrypted.length} encrypted vectors; pairing key ${p.key.slice(0, 16)}…`);
