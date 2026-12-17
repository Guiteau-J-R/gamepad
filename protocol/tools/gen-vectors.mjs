// Independent reference encoder for the v1 state packet (plaintext layout).
// Regenerates the "hex" field of every vector in ../test-vectors.json.
// Usage: node protocol/tools/gen-vectors.mjs
import { readFileSync, writeFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

const file = fileURLToPath(new URL("../test-vectors.json", import.meta.url));
const doc = JSON.parse(readFileSync(file, "utf8"));

function encode(v) {
  const b = Buffer.alloc(75);
  b.writeUInt8(1, 0);              // version
  b.writeUInt8(1, 1);              // type STATE
  b.writeUInt32LE(v.session, 2);
  b.writeUInt32LE(v.seq, 6);
  for (const k of v.keys) b[10 + (k >> 3)] |= 1 << (k & 7);
  b.writeUInt8(v.buttons, 42);
  b.writeInt32LE(v.move_x, 43);
  b.writeInt32LE(v.move_y, 47);
  b.writeInt32LE(v.scroll_v, 51);
  b.writeInt32LE(v.scroll_h, 55);
  return b.toString("hex");        // tag (59..74) stays zero
}

for (const v of doc.vectors) v.hex = encode(v);
writeFileSync(file, JSON.stringify(doc, null, 2) + "\n");
for (const v of doc.vectors) console.log(v.name, v.hex.length / 2, "bytes\n ", v.hex);
