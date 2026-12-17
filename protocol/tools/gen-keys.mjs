// Builds ../keys.json: the keys the app offers, keyed by W3C KeyboardEvent.code.
// index = Windows scan code (set 1); extended (E0) keys have bit 7 set. See PROTOCOL.md section 3.
// Usage: node protocol/tools/gen-keys.mjs
import { writeFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

const keys = [];
const add = (code, scan, group, label = code, extended = false) =>
  keys.push({ code, index: (extended ? 0x80 : 0) | scan, group, label });

add("Escape", 0x01, "special", "Esc");
"1234567890".split("").forEach((d, i) => add(`Digit${d}`, 0x02 + i, "digit", d));
add("Minus", 0x0c, "symbol", "-"); add("Equal", 0x0d, "symbol", "=");
add("Backspace", 0x0e, "special", "Backspace"); add("Tab", 0x0f, "special", "Tab");
"QWERTYUIOP".split("").forEach((c, i) => add(`Key${c}`, 0x10 + i, "letter", c));
add("BracketLeft", 0x1a, "symbol", "["); add("BracketRight", 0x1b, "symbol", "]");
add("Enter", 0x1c, "special", "Enter"); add("ControlLeft", 0x1d, "modifier", "Ctrl");
"ASDFGHJKL".split("").forEach((c, i) => add(`Key${c}`, 0x1e + i, "letter", c));
add("Semicolon", 0x27, "symbol", ";"); add("Quote", 0x28, "symbol", "'");
add("Backquote", 0x29, "symbol", "`"); add("ShiftLeft", 0x2a, "modifier", "Shift");
add("Backslash", 0x2b, "symbol", "\\");
"ZXCVBNM".split("").forEach((c, i) => add(`Key${c}`, 0x2c + i, "letter", c));
add("Comma", 0x33, "symbol", ","); add("Period", 0x34, "symbol", "."); add("Slash", 0x35, "symbol", "/");
add("ShiftRight", 0x36, "modifier", "Right Shift"); add("NumpadMultiply", 0x37, "numpad", "Num *");
add("AltLeft", 0x38, "modifier", "Alt"); add("Space", 0x39, "special", "Space");
add("CapsLock", 0x3a, "special", "Caps Lock");
for (let i = 1; i <= 10; i++) add(`F${i}`, 0x3a + i, "function", `F${i}`);
add("NumLock", 0x45, "numpad", "Num Lock"); add("ScrollLock", 0x46, "navigation", "Scroll Lock");
[["Numpad7",0x47],["Numpad8",0x48],["Numpad9",0x49],["NumpadSubtract",0x4a,"Num -"],["Numpad4",0x4b],
 ["Numpad5",0x4c],["Numpad6",0x4d],["NumpadAdd",0x4e,"Num +"],["Numpad1",0x4f],["Numpad2",0x50],
 ["Numpad3",0x51],["Numpad0",0x52],["NumpadDecimal",0x53,"Num ."]]
  .forEach(([c, s, l]) => add(c, s, "numpad", l ?? `Num ${c.slice(6)}`));
add("F11", 0x57, "function", "F11"); add("F12", 0x58, "function", "F12");
// Extended keys (E0 prefix)
add("NumpadEnter", 0x1c, "numpad", "Num Enter", true);
add("ControlRight", 0x1d, "modifier", "Right Ctrl", true);
add("NumpadDivide", 0x35, "numpad", "Num /", true);
add("AltRight", 0x38, "modifier", "Right Alt", true);
add("Home", 0x47, "navigation", "Home", true); add("ArrowUp", 0x48, "arrow", "↑", true);
add("PageUp", 0x49, "navigation", "Page Up", true); add("ArrowLeft", 0x4b, "arrow", "←", true);
add("ArrowRight", 0x4d, "arrow", "→", true); add("End", 0x4f, "navigation", "End", true);
add("ArrowDown", 0x50, "arrow", "↓", true); add("PageDown", 0x51, "navigation", "Page Down", true);
add("Insert", 0x52, "navigation", "Insert", true); add("Delete", 0x53, "navigation", "Delete", true);
add("MetaLeft", 0x5b, "modifier", "Win", true); add("MetaRight", 0x5c, "modifier", "Right Win", true);
add("ContextMenu", 0x5d, "navigation", "Menu", true);

const seen = new Map();
for (const k of keys) {
  if (seen.has(k.index)) throw new Error(`duplicate index ${k.index}: ${seen.get(k.index)} / ${k.code}`);
  seen.set(k.index, k.code);
}
const file = fileURLToPath(new URL("../keys.json", import.meta.url));
writeFileSync(file, JSON.stringify({ protocol: 1, keys }, null, 2) + "\n");
console.log(`${keys.length} keys written`);
