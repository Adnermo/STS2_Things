// Enforce the cap as bytes arrive, including when no Content-Length is supplied.
export async function readBoundedBytes(stream, maximum, tooLarge, expectedLength = null) {
  const reader = stream.getReader();
  const chunks = [];
  let length = 0;
  try {
    while (true) {
      const {done, value} = await reader.read();
      if (done) break;
      length += value.byteLength;
      if (length > maximum) {
        await reader.cancel();
        throw tooLarge();
      }
      chunks.push(value);
    }
  } finally {
    reader.releaseLock();
  }
  if (expectedLength !== null && length !== expectedLength) {
    throw tooLarge();
  }
  const bytes = new Uint8Array(length);
  let offset = 0;
  for (const chunk of chunks) {
    bytes.set(chunk, offset);
    offset += chunk.byteLength;
  }
  return bytes;
}

export async function decodeGzip(blob, maxCompressed, maxPlain, errorCode) {
  const raw = atob(blob.data);
  if (raw.length > maxCompressed) throw new Error(errorCode);
  const compressed = new Uint8Array(raw.length);
  for (let i = 0; i < raw.length; i++) compressed[i] = raw.charCodeAt(i);
  const stream = new Blob([compressed]).stream().pipeThrough(new DecompressionStream("gzip"));
  const plain = await readBoundedBytes(stream, maxPlain, () => new Error(errorCode), blob.plain_bytes);
  const digest = new Uint8Array(await crypto.subtle.digest("SHA-256", plain));
  const hash = Array.from(digest, b => b.toString(16).padStart(2, "0")).join("");
  if (hash !== blob.sha256.toLowerCase()) throw new Error(errorCode);
  return plain;
}
