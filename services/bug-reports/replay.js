import {decodeGzip} from "./bytes.js";
import {validCombatReplay} from "./validation.js";

export async function decodeReplay(replay) {
  if (!validCombatReplay(replay) || !replay.available) throw new Error("replay_unavailable");
  return decodeGzip(replay, 265_000, 2_000_000, "invalid_replay");
}

export function replayExtension(plainBytes) {
  try {
    const decoded = new TextDecoder("utf-8", {fatal: true}).decode(plainBytes).trim();
    if ((decoded.startsWith("{") && decoded.endsWith("}")) || (decoded.startsWith("[") && decoded.endsWith("]"))) {
      JSON.parse(decoded);
      return ".json";
    }
  } catch {}
  return ".mcr";
}
