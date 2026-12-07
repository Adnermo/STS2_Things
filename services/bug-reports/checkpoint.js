import {decodeGzip} from "./bytes.js";
import {validCheckpoint} from "./validation.js";

// Both intake and download use the same bounded decoder. No saved content is executed.
export async function decodeCheckpoint(checkpoint) {
  if (!validCheckpoint(checkpoint) || !checkpoint.available) throw new Error("checkpoint_unavailable");
  const plain = await decodeGzip(checkpoint, 340_000, 4_000_000, "invalid_checkpoint");
  const data = JSON.parse(new TextDecoder("utf-8", {fatal: true}).decode(plain));
  if (!data || typeof data !== "object" || !Number.isInteger(data.schema_version) || !Array.isArray(data.players)
    || (checkpoint.player_count !== undefined && checkpoint.player_count !== null && data.players.length !== checkpoint.player_count)
    || !Array.isArray(data.acts) || !data.rng) {
    throw new Error("invalid_checkpoint");
  }
  if (checkpoint.schema === 1) {
    if (data.players.some((p, i) => p.net_id !== i + 1)) throw new Error("invalid_checkpoint_identity");
  } else {
    if (data.players.some((p, i) => p?.net_id !== undefined && p?.net_id !== 0 && Number(p.net_id) !== i + 1)) {
      throw new Error("invalid_checkpoint_identity");
    }
  }
  return plain;
}
