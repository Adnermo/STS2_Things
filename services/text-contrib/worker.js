const encoder = new TextEncoder();
const decoder = new TextDecoder();

const SERVICE_NAME = "sts2-things-text-contrib";
const SERVICE_VERSION = "2.0.0";
const DEFAULT_AUTHOR_NAME = "匿名旅人";
const ADMIN_COOKIE_NAME = "spire_contrib_admin";
const SESSION_TTL_SECONDS = 12 * 3600;

const ALLOWED_TABLES = new Set([
  "acts",
  "afflictions",
  "ascension",
  "card_reward_ui",
  "cards",
  "enchantments",
  "encounters",
  "events",
  "intentgraph",
  "intents",
  "merchant_room",
  "monsters",
  "potions",
  "powers",
  "relics",
  "rest_site_ui",
  "settings_ui",
]);

const STATUSES = new Set(["pending", "approved", "rejected", "merged"]);
const ACTIVE_STATUSES = ["pending", "approved", "merged"];

const RATE_LIMITS = {
  submit: 80,
  vote: 240,
  comment: 120,
  login: 20,
};

const SUBMISSION_ID_RE = /^(?:SUB-[0-9a-f]{8,16}|[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})$/i;
const COMMENT_ID_RE = /^CMT-[0-9a-f]{8,16}$/i;
const ENTRY_ID_RE = /^([a-z0-9_]+)::(.+)$/;
const ZONE_ID_RE = /^[A-Za-z0-9._-]+$/;
const CONTROL_CHARS_RE = /[\u0000-\u0008\u000b\u000c\u000e-\u001f\u007f]/;
const SINGLE_LINE_CONTROL_RE = /[\u0000-\u001f\u007f]/;

const PUBLIC_SUBMISSION_COLUMNS = [
  "id",
  "entry_id",
  "table_name",
  "loc_key",
  "zone_id",
  "base_zhs",
  "proposed_zhs",
  "rationale",
  "author_name",
  "status",
  "reviewer_note",
  "votes_count",
  "upvotes_count",
  "downvotes_count",
  "comments_count",
  "has_var_warning",
  "created_at",
  "updated_at",
].join(", ");

const PUBLIC_SUBMISSION_COLUMNS_ALIASED = [
  "s.id",
  "s.entry_id",
  "s.table_name",
  "s.loc_key",
  "s.zone_id",
  "s.base_zhs",
  "s.proposed_zhs",
  "s.rationale",
  "s.author_name",
  "s.status",
  "s.reviewer_note",
  "s.votes_count",
  "s.upvotes_count",
  "s.downvotes_count",
  "s.comments_count",
  "s.has_var_warning",
  "s.created_at",
  "s.updated_at",
].join(", ");

const API_HEADERS = {
  "content-type": "application/json; charset=utf-8",
  "cache-control": "no-store, private",
  "x-content-type-options": "nosniff",
  "referrer-policy": "same-origin",
};

const HTML_CSP =
  "default-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; script-src 'self' https://static.cloudflareinsights.com; font-src 'self'; connect-src 'self' https://cloudflareinsights.com; frame-ancestors 'none'; base-uri 'self'";

class RequestFailure extends Error {
  constructor(status, code) {
    super(code);
    this.status = status;
  }
}

const nowIso = () => new Date().toISOString();
const str = (v, maxLen) => (typeof v === "string" ? v.slice(0, maxLen) : "");
const normalizeNewlines = (text) => text.replace(/\r\n/g, "\n").replace(/\r/g, "\n");

function respond(data, status = 200, extra = {}) {
  return new Response(JSON.stringify(data), {
    status,
    headers: {...API_HEADERS, ...extra},
  });
}

function fail(status = 401, error = "unauthorized", extra = {}) {
  return respond({ok: false, error}, status, extra);
}

async function readBoundedBytes(stream, maximum, tooLarge) {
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
  const bytes = new Uint8Array(length);
  let offset = 0;
  for (const chunk of chunks) {
    bytes.set(chunk, offset);
    offset += chunk.byteLength;
  }
  return bytes;
}

async function readJsonObject(req, maximum) {
  if (!(req.headers.get("content-type") || "").toLowerCase().startsWith("application/json")) {
    throw new RequestFailure(415, "invalid_content_type");
  }
  if (Number(req.headers.get("content-length") || 0) > maximum) {
    throw new RequestFailure(413, "too_large");
  }
  if (!req.body) {
    throw new RequestFailure(400, "invalid_json");
  }
  const bytes = await readBoundedBytes(req.body, maximum, () => new RequestFailure(413, "too_large"));
  let parsed;
  try {
    parsed = JSON.parse(decoder.decode(bytes));
  } catch {
    throw new RequestFailure(400, "invalid_json");
  }
  if (!parsed || typeof parsed !== "object" || Array.isArray(parsed)) {
    throw new RequestFailure(400, "invalid_json");
  }
  return parsed;
}

async function digest(text) {
  return new Uint8Array(await crypto.subtle.digest("SHA-256", encoder.encode(text)));
}

function hex(bytes) {
  return Array.from(bytes, (b) => b.toString(16).padStart(2, "0")).join("");
}

function randomHex(byteCount) {
  const bytes = new Uint8Array(byteCount);
  crypto.getRandomValues(bytes);
  return hex(bytes);
}

function constantTimeEqual(a, b) {
  if (a.length !== b.length) return false;
  let diff = 0;
  for (let i = 0; i < a.length; i++) diff |= a[i] ^ b[i];
  return diff === 0;
}

function encBase64Url(s) {
  return btoa(s).replaceAll("+", "-").replaceAll("/", "_").replace(/=+$/, "");
}

function decBase64Url(s) {
  return atob(s.replaceAll("-", "+").replaceAll("_", "/"));
}

async function importSessionKey(env) {
  return crypto.subtle.importKey(
    "raw",
    encoder.encode(env.SESSION_SECRET),
    {name: "HMAC", hash: "SHA-256"},
    false,
    ["sign", "verify"]
  );
}

function formatCookie(name, value, maxAge) {
  return `${name}=${value}; Path=/; HttpOnly; Secure; SameSite=Strict; Max-Age=${maxAge}`;
}

async function createSessionToken(env) {
  const plain = `${Date.now()}|${crypto.randomUUID()}`;
  const unsigned = encBase64Url(plain);
  const sig = new Uint8Array(await crypto.subtle.sign("HMAC", await importSessionKey(env), encoder.encode(unsigned)));
  return `${unsigned}.${hex(sig)}`;
}

async function verifyAdminCookie(req, env) {
  if (!env.SESSION_SECRET) return false;
  const raw = req.headers.get("cookie") || "";
  const match = raw.match(/(?:^|;\s*)spire_contrib_admin=([^;]+)/);
  if (!match) return false;
  const parts = match[1].split(".");
  if (parts.length !== 2) return false;
  const [unsigned, signHex] = parts;
  if (!unsigned || !signHex || !/^[0-9a-f]{64}$/i.test(signHex)) return false;
  try {
    const decoded = decBase64Url(unsigned);
    const [issuedStr, nonce] = decoded.split("|");
    const issued = Number(issuedStr);
    if (!nonce || !Number.isFinite(issued) || issued > Date.now() + 60_000 || issued < Date.now() - SESSION_TTL_SECONDS * 1000) {
      return false;
    }
    const sigBytes = new Uint8Array(signHex.match(/../g).map((x) => parseInt(x, 16)));
    return crypto.subtle.verify("HMAC", await importSessionKey(env), sigBytes, encoder.encode(unsigned));
  } catch {
    return false;
  }
}

export async function checkAdminAuth(req, env) {
  const authHeader = req.headers.get("authorization") || "";
  if (authHeader) {
    const match = authHeader.match(/^Bearer\s+(.+)$/i);
    if (!match) return {ok: false, mode: null};
    const provided = match[1].trim();
    const expected = typeof env.ADMIN_API_TOKEN === "string" ? env.ADMIN_API_TOKEN.trim() : "";
    if (!expected || !provided || provided.length > 512) return {ok: false, mode: null};
    const valid = constantTimeEqual(await digest(provided), await digest(expected));
    return valid ? {ok: true, mode: "bearer"} : {ok: false, mode: null};
  }
  if (await verifyAdminCookie(req, env)) return {ok: true, mode: "cookie"};
  return {ok: false, mode: null};
}

function sameOrigin(req) {
  return req.headers.get("origin") === new URL(req.url).origin;
}

function canMutate(req, authInfo) {
  return authInfo.mode === "bearer" || sameOrigin(req);
}

function expandIpv6Prefix(ip) {
  const clean = ip.toLowerCase().split("%")[0];
  const halves = clean.split("::");
  if (halves.length > 2) return clean.slice(0, 64);
  const left = halves[0] ? halves[0].split(":").filter(Boolean) : [];
  const right = halves.length === 2 && halves[1] ? halves[1].split(":").filter(Boolean) : [];
  const missing = halves.length === 2 ? Math.max(0, 8 - left.length - right.length) : 0;
  const full = [...left, ...Array(missing).fill("0"), ...right].slice(0, 8);
  while (full.length < 4) full.push("0");
  return full.slice(0, 4).map((g) => g.padStart(4, "0")).join(":") + "::/64";
}

function extractIpPrefix(req) {
  const raw = (req.headers.get("cf-connecting-ip") || "unknown").trim().slice(0, 64);
  if (!raw) return "unknown";
  if (raw.includes(":")) return expandIpv6Prefix(raw);
  return raw;
}

function getPepper(env) {
  return (typeof env.VOTE_PEPPER === "string" && env.VOTE_PEPPER) ||
    (typeof env.SESSION_SECRET === "string" && env.SESSION_SECRET) ||
    "local";
}

async function computeIdentityHashes(req, env) {
  const pepper = getPepper(env);
  const ipPrefix = extractIpPrefix(req);
  const clientSig = (req.headers.get("x-voter-token") || req.headers.get("user-agent") || "anon").slice(0, 200);
  const [voterBytes, authorBytes] = await Promise.all([
    digest(`${pepper}|v|${ipPrefix}|${clientSig}`),
    digest(`${pepper}|a|${ipPrefix}|${clientSig}`),
  ]);
  return {
    ipPrefix,
    voterHash: hex(voterBytes),
    authorHash: hex(authorBytes),
  };
}

async function claimRateLimit(req, env, kind, cost = 1) {
  const limit = RATE_LIMITS[kind];
  if (!Number.isInteger(cost) || cost <= 0 || cost > limit) {
    return {allowed: false, count: null};
  }
  const pepper = getPepper(env);
  const ipPrefix = extractIpPrefix(req);
  const ipHash = hex(await digest(`${pepper}|rl|${ipPrefix}`)).slice(0, 24);
  const hour = new Date().toISOString().slice(0, 13);
  const bucket = `${kind}:${ipHash}:${hour}`;
  const now = nowIso();
  const expiredCutoff = new Date(Date.now() - 48 * 3600 * 1000).toISOString();

  const [upsertRes] = await env.DB.batch([
    env.DB.prepare(
      `INSERT INTO rate_limits (bucket, count, updated_at)
       VALUES (?, ?, ?)
       ON CONFLICT(bucket) DO UPDATE SET
         count = rate_limits.count + excluded.count,
         updated_at = excluded.updated_at
       WHERE rate_limits.count + excluded.count <= ?
       RETURNING count`
    ).bind(bucket, cost, now, limit),
    env.DB.prepare("DELETE FROM rate_limits WHERE updated_at < ?").bind(expiredCutoff),
  ]);

  const row = upsertRes.results?.[0];
  return {allowed: Boolean(row), count: row?.count ?? null};
}

export function extractDynamicVars(text) {
  const vars = new Set();
  if (typeof text !== "string" || !text) {
    return {vars, unbalanced: false, invalid: false};
  }
  let depth = 0;
  let unbalanced = false;
  let invalid = false;

  for (let i = 0; i < text.length; i++) {
    const ch = text[i];
    if (ch === "{") {
      depth++;
      const next = text[i + 1];
      if (next === "}") {
        if (depth < 2) invalid = true;
      } else {
        const rest = text.slice(i + 1);
        const match = rest.match(/^([A-Za-z0-9_]+(?:\.[A-Za-z0-9_]+)*)(?=[}:])/);
        if (match) {
          vars.add(match[1]);
        } else {
          invalid = true;
        }
      }
    } else if (ch === "}") {
      depth--;
      if (depth < 0) {
        unbalanced = true;
        depth = 0;
      }
    }
  }
  if (depth !== 0) unbalanced = true;
  return {vars, unbalanced, invalid};
}

export function detectVarWarning(baseZhs, proposedZhs) {
  const base = extractDynamicVars(baseZhs);
  const proposed = extractDynamicVars(proposedZhs);
  if (proposed.unbalanced || proposed.invalid) return true;
  for (const name of base.vars) {
    if (!proposed.vars.has(name)) return true;
  }
  for (const name of proposed.vars) {
    if (!base.vars.has(name)) return true;
  }
  return false;
}

function normalizeViewerVote(val) {
  if (val === true) return 1;
  if (val === false) return 0;
  const num = Number(val);
  if (num === -1) return -1;
  if (num === 1) return 1;
  return 0;
}

function sanitizeSubmissionRow(row, viewerVote = undefined) {
  const item = {
    id: row.id,
    entry_id: row.entry_id,
    table_name: row.table_name,
    loc_key: row.loc_key,
    zone_id: row.zone_id,
    base_zhs: row.base_zhs,
    proposed_zhs: row.proposed_zhs,
    rationale: row.rationale ?? "",
    author_name: row.author_name,
    status: row.status,
    reviewer_note: row.reviewer_note ?? "",
    votes_count: Number(row.votes_count) || 0,
    upvotes_count: Number(row.upvotes_count) || 0,
    downvotes_count: Number(row.downvotes_count) || 0,
    comments_count: Number(row.comments_count) || 0,
    has_var_warning: Number(row.has_var_warning) ? 1 : 0,
    created_at: row.created_at,
    updated_at: row.updated_at,
  };
  if (viewerVote !== undefined) {
    const vv = normalizeViewerVote(viewerVote);
    item.viewer_vote = vv;
    item.viewer_voted = vv === 1;
  } else if (row.viewer_vote !== undefined) {
    const vv = normalizeViewerVote(row.viewer_vote);
    item.viewer_vote = vv;
    item.viewer_voted = vv === 1;
  } else if (row.viewer_voted !== undefined) {
    const vv = row.viewer_voted ? 1 : 0;
    item.viewer_vote = vv;
    item.viewer_voted = vv === 1;
  }
  return item;
}

function escapeLike(term) {
  return term.replace(/[\\%_]/g, "\\$&");
}

function parseAuthorName(raw, fallback = "") {
  let candidate = raw;
  if (candidate === undefined || candidate === null) candidate = fallback;
  if (typeof candidate !== "string") {
    return {ok: false, error: "invalid_author_name"};
  }
  const trimmed = candidate.trim();
  if (!trimmed) return {ok: true, value: DEFAULT_AUTHOR_NAME};
  if (trimmed.length > 32 || SINGLE_LINE_CONTROL_RE.test(trimmed)) {
    return {ok: false, error: "invalid_author_name"};
  }
  return {ok: true, value: trimmed};
}

function validateSubmissionInput(raw, fallbackAuthorName = "") {
  if (!raw || typeof raw !== "object" || Array.isArray(raw)) {
    return {ok: false, error: "invalid_submission"};
  }
  if (typeof raw.table_name !== "string") return {ok: false, error: "invalid_table_name"};
  const table_name = raw.table_name.trim();
  if (!ALLOWED_TABLES.has(table_name)) return {ok: false, error: "invalid_table_name"};

  if (typeof raw.loc_key !== "string") return {ok: false, error: "invalid_loc_key"};
  const loc_key = raw.loc_key.trim();
  if (loc_key.length < 1 || loc_key.length > 200 || SINGLE_LINE_CONTROL_RE.test(loc_key)) {
    return {ok: false, error: "invalid_loc_key"};
  }

  if (typeof raw.entry_id !== "string") return {ok: false, error: "invalid_entry_id"};
  const entry_id = raw.entry_id.trim();
  if (entry_id !== `${table_name}::${loc_key}`) {
    return {ok: false, error: "entry_id_mismatch"};
  }

  if (typeof raw.zone_id !== "string") return {ok: false, error: "invalid_zone_id"};
  const zone_id = raw.zone_id.trim();
  if (zone_id.length < 1 || zone_id.length > 80 || SINGLE_LINE_CONTROL_RE.test(zone_id)) {
    return {ok: false, error: "invalid_zone_id"};
  }

  if (typeof raw.base_zhs !== "string") return {ok: false, error: "invalid_base_zhs"};
  const base_zhs = normalizeNewlines(raw.base_zhs);
  if (base_zhs.length > 4000 || CONTROL_CHARS_RE.test(base_zhs)) {
    return {ok: false, error: "invalid_base_zhs"};
  }

  if (typeof raw.proposed_zhs !== "string") return {ok: false, error: "invalid_proposed_zhs"};
  const proposed_zhs = normalizeNewlines(raw.proposed_zhs);
  if (proposed_zhs.length < 1 || proposed_zhs.length > 4000 || proposed_zhs.trim().length < 1 || CONTROL_CHARS_RE.test(proposed_zhs)) {
    return {ok: false, error: "invalid_proposed_zhs"};
  }
  if (proposed_zhs === base_zhs) {
    return {ok: false, error: "unchanged_text"};
  }

  let rationale = "";
  if (raw.rationale !== undefined && raw.rationale !== null) {
    if (typeof raw.rationale !== "string") return {ok: false, error: "invalid_rationale"};
    rationale = normalizeNewlines(raw.rationale).trim();
    if (rationale.length > 300 || CONTROL_CHARS_RE.test(rationale)) {
      return {ok: false, error: "invalid_rationale"};
    }
  }

  const authorRes = parseAuthorName(raw.author_name, fallbackAuthorName);
  if (!authorRes.ok) return authorRes;

  const has_var_warning = detectVarWarning(base_zhs, proposed_zhs) ? 1 : 0;

  return {
    ok: true,
    value: {
      entry_id,
      table_name,
      loc_key,
      zone_id,
      base_zhs,
      proposed_zhs,
      rationale,
      author_name: authorRes.value,
      has_var_warning,
    },
  };
}

async function upsertOrCreateSubmission(env, input, identity) {
  const existing = await env.DB.prepare(
    `SELECT ${PUBLIC_SUBMISSION_COLUMNS}
     FROM submissions
     WHERE entry_id = ? AND proposed_zhs = ? AND status IN ('pending', 'approved', 'merged')
     ORDER BY CASE status WHEN 'approved' THEN 0 WHEN 'merged' THEN 1 ELSE 2 END ASC,
              votes_count DESC, created_at ASC
     LIMIT 1`
  ).bind(input.entry_id, input.proposed_zhs).first();

  const now = nowIso();

  if (existing) {
    const [, , refreshed] = await env.DB.batch([
      env.DB.prepare(
        `INSERT INTO submission_votes (submission_id, voter_hash, vote, created_at)
         VALUES (?, ?, 1, ?)
         ON CONFLICT(submission_id, voter_hash) DO UPDATE SET vote = 1`
      ).bind(existing.id, identity.voterHash, now),
      env.DB.prepare(
        `UPDATE submissions
         SET upvotes_count = (SELECT COUNT(*) FROM submission_votes WHERE submission_id = ? AND vote = 1),
             downvotes_count = (SELECT COUNT(*) FROM submission_votes WHERE submission_id = ? AND vote = -1),
             votes_count = (SELECT COALESCE(SUM(vote), 0) FROM submission_votes WHERE submission_id = ?)
         WHERE id = ?`
      ).bind(existing.id, existing.id, existing.id, existing.id),
      env.DB.prepare(`SELECT ${PUBLIC_SUBMISSION_COLUMNS} FROM submissions WHERE id = ?`).bind(existing.id),
    ]);
    const finalRow = refreshed.results?.[0] || existing;
    return {duplicate: true, item: sanitizeSubmissionRow(finalRow, 1)};
  }

  const id = `SUB-${randomHex(5)}`;
  await env.DB.batch([
    env.DB.prepare(
      `INSERT INTO submissions (
        id, entry_id, table_name, loc_key, zone_id,
        base_zhs, proposed_zhs, rationale, author_name, author_hash,
        status, reviewer_note, votes_count, upvotes_count, downvotes_count, comments_count,
        has_var_warning, created_at, updated_at
      ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 'pending', '', 1, 1, 0, 0, ?, ?, ?)`
    ).bind(
      id,
      input.entry_id,
      input.table_name,
      input.loc_key,
      input.zone_id,
      input.base_zhs,
      input.proposed_zhs,
      input.rationale,
      input.author_name,
      identity.authorHash,
      input.has_var_warning,
      now,
      now
    ),
    env.DB.prepare(
      "INSERT INTO submission_votes (submission_id, voter_hash, vote, created_at) VALUES (?, ?, 1, ?)"
    ).bind(id, identity.voterHash, now),
  ]);

  return {
    duplicate: false,
    item: sanitizeSubmissionRow(
      {
        id,
        ...input,
        status: "pending",
        reviewer_note: "",
        votes_count: 1,
        upvotes_count: 1,
        downvotes_count: 0,
        comments_count: 0,
        created_at: now,
        updated_at: now,
      },
      1
    ),
  };
}

async function handleHealth(env) {
  try {
    const [subCounts, voteCount, endorseCount, commentCount] = await Promise.all([
      env.DB.prepare(
        `SELECT
          COUNT(*) AS total,
          COALESCE(SUM(CASE WHEN status = 'pending' THEN 1 ELSE 0 END), 0) AS pending,
          COALESCE(SUM(CASE WHEN status = 'approved' THEN 1 ELSE 0 END), 0) AS approved,
          COALESCE(SUM(CASE WHEN status = 'merged' THEN 1 ELSE 0 END), 0) AS merged,
          COALESCE(SUM(CASE WHEN status = 'rejected' THEN 1 ELSE 0 END), 0) AS rejected
         FROM submissions`
      ).first(),
      env.DB.prepare("SELECT COUNT(*) AS votes FROM submission_votes").first(),
      env.DB.prepare("SELECT COUNT(*) AS endorsements FROM entry_endorsements").first(),
      env.DB.prepare("SELECT COUNT(*) AS comments FROM submission_comments").first(),
      env.DB.prepare("SELECT bucket FROM rate_limits LIMIT 0").all(),
    ]);

    return respond({
      ok: true,
      service: SERVICE_NAME,
      version: SERVICE_VERSION,
      counts: {
        total: Number(subCounts?.total) || 0,
        pending: Number(subCounts?.pending) || 0,
        approved: Number(subCounts?.approved) || 0,
        merged: Number(subCounts?.merged) || 0,
        rejected: Number(subCounts?.rejected) || 0,
        votes: Number(voteCount?.votes) || 0,
        endorsements: Number(endorseCount?.endorsements) || 0,
        comments: Number(commentCount?.comments) || 0,
      },
    });
  } catch {
    return respond({ok: false, service: SERVICE_NAME, version: SERVICE_VERSION, error: "database_unavailable"}, 503);
  }
}

async function handleStats(req, env) {
  const {voterHash} = await computeIdentityHashes(req, env);
  const [
    totalsRow,
    voteCountRow,
    commentCountRow,
    zoneRows,
    entryRows,
    leaderRows,
    recentRows,
    endorseEntryRows,
    endorseZoneRows,
    viewerEndorseRows,
  ] = await Promise.all([
    env.DB.prepare(
      `SELECT
        COUNT(*) AS submissions,
        COALESCE(SUM(CASE WHEN status = 'pending' THEN 1 ELSE 0 END), 0) AS pending,
        COALESCE(SUM(CASE WHEN status = 'approved' THEN 1 ELSE 0 END), 0) AS approved,
        COALESCE(SUM(CASE WHEN status = 'merged' THEN 1 ELSE 0 END), 0) AS merged,
        COALESCE(SUM(CASE WHEN status = 'rejected' THEN 1 ELSE 0 END), 0) AS rejected,
        COUNT(DISTINCT CASE WHEN status != 'rejected' THEN entry_id END) AS unique_entries,
        COUNT(DISTINCT CASE WHEN status != 'rejected' THEN author_name END) AS contributors
       FROM submissions`
    ).first(),
    env.DB.prepare("SELECT COUNT(*) AS votes FROM submission_votes").first(),
    env.DB.prepare("SELECT COUNT(*) AS comments FROM submission_comments").first(),
    env.DB.prepare(
      `SELECT
        zone_id,
        COUNT(*) AS total,
        COALESCE(SUM(CASE WHEN status = 'pending' THEN 1 ELSE 0 END), 0) AS pending,
        COALESCE(SUM(CASE WHEN status = 'approved' THEN 1 ELSE 0 END), 0) AS approved,
        COALESCE(SUM(CASE WHEN status = 'merged' THEN 1 ELSE 0 END), 0) AS merged,
        COALESCE(SUM(votes_count), 0) AS votes,
        COALESCE(SUM(comments_count), 0) AS comments
       FROM submissions
       WHERE status != 'rejected'
       GROUP BY zone_id`
    ).all(),
    env.DB.prepare(
      `SELECT
        entry_id,
        COUNT(*) AS count,
        COALESCE(SUM(CASE WHEN status = 'pending' THEN 1 ELSE 0 END), 0) AS pending,
        COALESCE(SUM(CASE WHEN status = 'approved' THEN 1 ELSE 0 END), 0) AS approved,
        COALESCE(SUM(CASE WHEN status = 'merged' THEN 1 ELSE 0 END), 0) AS merged,
        COALESCE(MAX(votes_count), 0) AS top_votes
       FROM submissions
       WHERE status != 'rejected'
       GROUP BY entry_id`
    ).all(),
    env.DB.prepare(
      `SELECT
        author_name,
        COUNT(*) AS submissions,
        COALESCE(SUM(CASE WHEN status IN ('approved', 'merged') THEN 1 ELSE 0 END), 0) AS approved,
        COALESCE(SUM(votes_count), 0) AS votes
       FROM submissions
       WHERE status != 'rejected'
       GROUP BY author_name
       ORDER BY approved DESC, votes DESC, submissions DESC, author_name ASC
       LIMIT 30`
    ).all(),
    env.DB.prepare(
      `SELECT ${PUBLIC_SUBMISSION_COLUMNS_ALIASED},
              COALESCE(v.vote, 0) AS viewer_vote
       FROM submissions s
       LEFT JOIN submission_votes v
         ON v.submission_id = s.id AND v.voter_hash = ?
       WHERE s.status != 'rejected'
       ORDER BY s.created_at DESC
       LIMIT 25`
    ).bind(voterHash).all(),
    env.DB.prepare(
      "SELECT entry_id, COUNT(*) AS count FROM entry_endorsements GROUP BY entry_id"
    ).all(),
    env.DB.prepare(
      "SELECT zone_id, COUNT(*) AS count FROM entry_endorsements GROUP BY zone_id"
    ).all(),
    env.DB.prepare(
      "SELECT entry_id FROM entry_endorsements WHERE voter_hash = ? ORDER BY entry_id ASC"
    ).bind(voterHash).all(),
  ]);

  const zones = {};
  for (const row of zoneRows.results || []) {
    zones[row.zone_id] = {
      total: Number(row.total) || 0,
      pending: Number(row.pending) || 0,
      approved: Number(row.approved) || 0,
      merged: Number(row.merged) || 0,
      votes: Number(row.votes) || 0,
      comments: Number(row.comments) || 0,
      endorsements: 0,
    };
  }

  const endorseCounts = {};
  for (const row of endorseEntryRows.results || []) {
    endorseCounts[row.entry_id] = Number(row.count) || 0;
  }

  const endorseByZone = {};
  let totalEndorsements = 0;
  for (const row of endorseZoneRows.results || []) {
    const count = Number(row.count) || 0;
    totalEndorsements += count;
    endorseByZone[row.zone_id] = count;
    if (!zones[row.zone_id]) {
      zones[row.zone_id] = {
        total: 0,
        pending: 0,
        approved: 0,
        merged: 0,
        votes: 0,
        comments: 0,
        endorsements: count,
      };
    } else {
      zones[row.zone_id].endorsements = count;
    }
  }

  const viewerEndorsed = (viewerEndorseRows.results || []).map((row) => row.entry_id);

  const entries = {};
  for (const row of entryRows.results || []) {
    entries[row.entry_id] = {
      count: Number(row.count) || 0,
      pending: Number(row.pending) || 0,
      approved: Number(row.approved) || 0,
      merged: Number(row.merged) || 0,
      top_votes: Number(row.top_votes) || 0,
    };
  }

  const leaderboard = (leaderRows.results || []).map((row) => ({
    author_name: row.author_name,
    submissions: Number(row.submissions) || 0,
    approved: Number(row.approved) || 0,
    votes: Number(row.votes) || 0,
  }));

  const recent = (recentRows.results || []).map((row) => sanitizeSubmissionRow(row));

  return respond({
    ok: true,
    totals: {
      submissions: Number(totalsRow?.submissions) || 0,
      pending: Number(totalsRow?.pending) || 0,
      approved: Number(totalsRow?.approved) || 0,
      merged: Number(totalsRow?.merged) || 0,
      rejected: Number(totalsRow?.rejected) || 0,
      votes: Number(voteCountRow?.votes) || 0,
      endorsements: totalEndorsements,
      comments: Number(commentCountRow?.comments) || 0,
      unique_entries: Number(totalsRow?.unique_entries) || 0,
      contributors: Number(totalsRow?.contributors) || 0,
    },
    zones,
    entries,
    endorsements: {
      counts: endorseCounts,
      by_zone: endorseByZone,
      viewer_endorsed: viewerEndorsed,
    },
    leaderboard,
    recent,
  });
}

function parseListStatusFilter(rawStatus) {
  const val = (rawStatus || "active").trim().toLowerCase();
  if (val === "all") return {ok: true, statuses: []};
  if (val === "active") return {ok: true, statuses: [...ACTIVE_STATUSES]};
  const parts = val.split(",").map((s) => s.trim()).filter(Boolean);
  if (parts.length === 0 || parts.some((s) => !STATUSES.has(s))) {
    return {ok: false, statuses: []};
  }
  return {ok: true, statuses: [...new Set(parts)]};
}

async function handleListSubmissions(req, env) {
  const url = new URL(req.url);
  const zoneId = str(url.searchParams.get("zone_id"), 80).trim();
  const entryId = str(url.searchParams.get("entry_id"), 260).trim();
  const tableName = str(url.searchParams.get("table_name"), 64).trim();
  const author = str(url.searchParams.get("author"), 32).trim();
  const q = str(url.searchParams.get("q"), 120).trim();
  const sortParam = (url.searchParams.get("sort") || "votes").trim().toLowerCase();
  if (sortParam !== "votes" && sortParam !== "newest" && sortParam !== "discussed") {
    return fail(422, "invalid_sort");
  }

  const statusParsed = parseListStatusFilter(url.searchParams.get("status"));
  if (!statusParsed.ok) return fail(422, "invalid_status");

  const limitRaw = Number(url.searchParams.get("limit"));
  const offsetRaw = Number(url.searchParams.get("offset"));
  const limit = Number.isFinite(limitRaw) && limitRaw > 0 ? Math.min(500, Math.floor(limitRaw)) : 200;
  const offset = Number.isFinite(offsetRaw) && offsetRaw >= 0 ? Math.min(100000, Math.floor(offsetRaw)) : 0;

  const where = ["1=1"];
  const binds = [];

  if (statusParsed.statuses.length === 1) {
    where.push("s.status = ?");
    binds.push(statusParsed.statuses[0]);
  } else if (statusParsed.statuses.length > 1) {
    where.push(`s.status IN (${statusParsed.statuses.map(() => "?").join(", ")})`);
    binds.push(...statusParsed.statuses);
  }
  if (zoneId) {
    where.push("s.zone_id = ?");
    binds.push(zoneId);
  }
  if (entryId) {
    where.push("s.entry_id = ?");
    binds.push(entryId);
  }
  if (tableName) {
    if (!ALLOWED_TABLES.has(tableName)) return fail(422, "invalid_table_name");
    where.push("s.table_name = ?");
    binds.push(tableName);
  }
  if (author) {
    where.push("s.author_name = ?");
    binds.push(author);
  }
  if (q) {
    const term = `%${escapeLike(q)}%`;
    where.push(
      `(s.entry_id LIKE ? ESCAPE '\\' OR s.loc_key LIKE ? ESCAPE '\\' OR s.base_zhs LIKE ? ESCAPE '\\' OR s.proposed_zhs LIKE ? ESCAPE '\\' OR s.rationale LIKE ? ESCAPE '\\' OR s.author_name LIKE ? ESCAPE '\\' OR s.id LIKE ? ESCAPE '\\')`
    );
    binds.push(term, term, term, term, term, term, term);
  }

  const whereClause = where.join(" AND ");
  let orderClause;
  if (sortParam === "newest") {
    orderClause = "s.created_at DESC, s.votes_count DESC, s.id DESC";
  } else if (sortParam === "discussed") {
    orderClause = "s.comments_count DESC, s.votes_count DESC, s.created_at DESC, s.id DESC";
  } else {
    orderClause = "s.votes_count DESC, s.upvotes_count DESC, s.created_at DESC, s.id DESC";
  }

  const {voterHash} = await computeIdentityHashes(req, env);

  const [rowsRes, countRes] = await Promise.all([
    env.DB.prepare(
      `SELECT ${PUBLIC_SUBMISSION_COLUMNS_ALIASED},
              COALESCE(v.vote, 0) AS viewer_vote
       FROM submissions s
       LEFT JOIN submission_votes v
         ON v.submission_id = s.id AND v.voter_hash = ?
       WHERE ${whereClause}
       ORDER BY ${orderClause}
       LIMIT ? OFFSET ?`
    ).bind(voterHash, ...binds, limit, offset).all(),
    env.DB.prepare(`SELECT COUNT(*) AS n FROM submissions s WHERE ${whereClause}`).bind(...binds).first(),
  ]);

  const items = (rowsRes.results || []).map((row) => sanitizeSubmissionRow(row));
  return respond({
    ok: true,
    total: Number(countRes?.n) || 0,
    limit,
    offset,
    items,
  });
}

async function handleCreateSubmission(req, env) {
  const body = await readJsonObject(req, 32768);
  const validated = validateSubmissionInput(body);
  if (!validated.ok) return fail(422, validated.error);

  const rate = await claimRateLimit(req, env, "submit", 1);
  if (!rate.allowed) return fail(429, "rate_limited", {"retry-after": "3600"});

  const identity = await computeIdentityHashes(req, env);
  const result = await upsertOrCreateSubmission(env, validated.value, identity);
  return respond(
    {ok: true, duplicate: result.duplicate, item: result.item},
    result.duplicate ? 200 : 201
  );
}

async function handleBatchSubmissions(req, env) {
  const body = await readJsonObject(req, 524288);
  if (!Array.isArray(body.items) || body.items.length < 1 || body.items.length > 50) {
    return fail(422, "invalid_batch_items");
  }

  let fallbackAuthor = "";
  if (body.author_name !== undefined && body.author_name !== null) {
    const parsedAuthor = parseAuthorName(body.author_name);
    if (!parsedAuthor.ok) return fail(422, parsedAuthor.error);
    fallbackAuthor = parsedAuthor.value;
  }

  const rate = await claimRateLimit(req, env, "submit", body.items.length);
  if (!rate.allowed) return fail(429, "rate_limited", {"retry-after": "3600"});

  const identity = await computeIdentityHashes(req, env);
  let created = 0;
  let duplicates = 0;
  let failed = 0;
  const items = [];
  const errors = [];

  for (let i = 0; i < body.items.length; i++) {
    const rawItem = body.items[i];
    const validated = validateSubmissionInput(rawItem, fallbackAuthor);
    if (!validated.ok) {
      failed++;
      errors.push({
        index: i,
        entry_id: typeof rawItem?.entry_id === "string" ? rawItem.entry_id.slice(0, 260) : "",
        error: validated.error,
      });
      continue;
    }
    const res = await upsertOrCreateSubmission(env, validated.value, identity);
    if (res.duplicate) duplicates++;
    else created++;
    items.push({...res.item, duplicate: res.duplicate});
  }

  return respond({
    ok: true,
    created,
    duplicates,
    failed,
    items,
    errors,
  });
}

async function parseVoteDirection(req) {
  const rawCt = (req.headers.get("content-type") || "").toLowerCase();
  const isJson = rawCt.startsWith("application/json");
  if (!req.body) {
    return 1;
  }
  const contentLength = Number(req.headers.get("content-length") || 0);
  if (contentLength > 1024) {
    throw new RequestFailure(413, "too_large");
  }
  const bytes = await readBoundedBytes(req.body, 1024, () => new RequestFailure(413, "too_large"));
  const text = decoder.decode(bytes).trim();
  if (!text) {
    return 1;
  }
  if (!isJson) {
    throw new RequestFailure(415, "invalid_content_type");
  }
  let parsed;
  try {
    parsed = JSON.parse(text);
  } catch {
    throw new RequestFailure(400, "invalid_json");
  }
  if (!parsed || typeof parsed !== "object" || Array.isArray(parsed)) {
    throw new RequestFailure(400, "invalid_json");
  }
  if (!Object.prototype.hasOwnProperty.call(parsed, "direction") || parsed.direction === undefined) {
    return 1;
  }
  const dir = parsed.direction;
  if (dir === 1 || dir === "up") return 1;
  if (dir === -1 || dir === "down") return -1;
  if (dir === 0 || dir === "clear") return 0;
  throw new RequestFailure(422, "invalid_direction");
}

async function handleToggleVote(req, env, id) {
  if (!SUBMISSION_ID_RE.test(id)) return fail(404, "not_found");

  const direction = await parseVoteDirection(req);

  const rate = await claimRateLimit(req, env, "vote", 1);
  if (!rate.allowed) return fail(429, "rate_limited", {"retry-after": "3600"});

  const exists = await env.DB.prepare("SELECT id FROM submissions WHERE id = ?").bind(id).first();
  if (!exists) return fail(404, "not_found");

  const {voterHash} = await computeIdentityHashes(req, env);
  const now = nowIso();

  const existingVoteRow = await env.DB.prepare(
    "SELECT vote FROM submission_votes WHERE submission_id = ? AND voter_hash = ?"
  ).bind(id, voterHash).first();
  const existingVote = existingVoteRow ? normalizeViewerVote(existingVoteRow.vote) : 0;

  const mutateStmt =
    direction === 0 || existingVote === direction
      ? env.DB.prepare(
          "DELETE FROM submission_votes WHERE submission_id = ? AND voter_hash = ?"
        ).bind(id, voterHash)
      : env.DB.prepare(
          `INSERT INTO submission_votes (submission_id, voter_hash, vote, created_at)
           SELECT ?, ?, ?, ? FROM submissions WHERE id = ?
           ON CONFLICT(submission_id, voter_hash) DO UPDATE SET vote = excluded.vote, created_at = excluded.created_at`
        ).bind(id, voterHash, direction, now, id);

  const [, , rowRes, voteCheckRes] = await env.DB.batch([
    mutateStmt,
    env.DB.prepare(
      `UPDATE submissions
       SET upvotes_count = (SELECT COUNT(*) FROM submission_votes WHERE submission_id = ? AND vote = 1),
           downvotes_count = (SELECT COUNT(*) FROM submission_votes WHERE submission_id = ? AND vote = -1),
           votes_count = (SELECT COALESCE(SUM(vote), 0) FROM submission_votes WHERE submission_id = ?)
       WHERE id = ?`
    ).bind(id, id, id, id),
    env.DB.prepare("SELECT votes_count, upvotes_count, downvotes_count FROM submissions WHERE id = ?").bind(id),
    env.DB.prepare("SELECT vote FROM submission_votes WHERE submission_id = ? AND voter_hash = ?").bind(id, voterHash),
  ]);

  const updated = rowRes.results?.[0];
  if (!updated) return fail(404, "not_found");
  const viewerVote = normalizeViewerVote(voteCheckRes.results?.[0]?.vote ?? 0);

  return respond({
    ok: true,
    id,
    voted: viewerVote === 1,
    viewer_vote: viewerVote,
    votes_count: Number(updated.votes_count) || 0,
    upvotes_count: Number(updated.upvotes_count) || 0,
    downvotes_count: Number(updated.downvotes_count) || 0,
  });
}

function validateEndorsementInput(body) {
  if (typeof body.entry_id !== "string") return {ok: false, error: "invalid_entry_id"};
  const entry_id = body.entry_id.trim();
  if (entry_id.length < 1 || entry_id.length > 260 || SINGLE_LINE_CONTROL_RE.test(entry_id)) {
    return {ok: false, error: "invalid_entry_id"};
  }
  const match = entry_id.match(ENTRY_ID_RE);
  if (!match || !ALLOWED_TABLES.has(match[1]) || !match[2].trim()) {
    return {ok: false, error: "invalid_entry_id"};
  }

  if (typeof body.zone_id !== "string") return {ok: false, error: "invalid_zone_id"};
  const zone_id = body.zone_id.trim();
  if (zone_id.length < 1 || zone_id.length > 80 || !ZONE_ID_RE.test(zone_id)) {
    return {ok: false, error: "invalid_zone_id"};
  }

  return {ok: true, entry_id, zone_id};
}

async function handleToggleEndorsement(req, env) {
  const body = await readJsonObject(req, 4096);
  const validated = validateEndorsementInput(body);
  if (!validated.ok) return fail(422, validated.error);

  const rate = await claimRateLimit(req, env, "vote", 1);
  if (!rate.allowed) return fail(429, "rate_limited", {"retry-after": "3600"});

  const {entry_id, zone_id} = validated;
  const {voterHash} = await computeIdentityHashes(req, env);
  const now = nowIso();

  const delRes = await env.DB.prepare(
    "DELETE FROM entry_endorsements WHERE entry_id = ? AND voter_hash = ?"
  ).bind(entry_id, voterHash).run();

  let countRes;
  let checkRes;
  if (delRes.meta?.changes > 0) {
    [countRes, checkRes] = await env.DB.batch([
      env.DB.prepare("SELECT COUNT(*) AS n FROM entry_endorsements WHERE entry_id = ?").bind(entry_id),
      env.DB.prepare("SELECT 1 AS present FROM entry_endorsements WHERE entry_id = ? AND voter_hash = ?").bind(entry_id, voterHash),
    ]);
  } else {
    [, countRes, checkRes] = await env.DB.batch([
      env.DB.prepare(
        "INSERT OR IGNORE INTO entry_endorsements (entry_id, zone_id, voter_hash, created_at) VALUES (?, ?, ?, ?)"
      ).bind(entry_id, zone_id, voterHash, now),
      env.DB.prepare("SELECT COUNT(*) AS n FROM entry_endorsements WHERE entry_id = ?").bind(entry_id),
      env.DB.prepare("SELECT 1 AS present FROM entry_endorsements WHERE entry_id = ? AND voter_hash = ?").bind(entry_id, voterHash),
    ]);
  }

  return respond({
    ok: true,
    entry_id,
    zone_id,
    endorsed: Boolean(checkRes.results?.[0]),
    count: Number(countRes.results?.[0]?.n) || 0,
  });
}

async function handleGetEndorsements(req, env) {
  const url = new URL(req.url);
  const zoneId = str(url.searchParams.get("zone_id"), 80).trim();
  const entryId = str(url.searchParams.get("entry_id"), 260).trim();

  const where = ["1=1"];
  const binds = [];
  if (zoneId) {
    where.push("zone_id = ?");
    binds.push(zoneId);
  }
  if (entryId) {
    where.push("entry_id = ?");
    binds.push(entryId);
  }
  const whereClause = where.join(" AND ");
  const {voterHash} = await computeIdentityHashes(req, env);

  const [countsRes, viewerRes] = await Promise.all([
    env.DB.prepare(
      `SELECT entry_id, COUNT(*) AS count
       FROM entry_endorsements
       WHERE ${whereClause}
       GROUP BY entry_id`
    ).bind(...binds).all(),
    env.DB.prepare(
      `SELECT entry_id
       FROM entry_endorsements
       WHERE voter_hash = ? AND ${whereClause}
       ORDER BY entry_id ASC`
    ).bind(voterHash, ...binds).all(),
  ]);

  const counts = {};
  for (const row of countsRes.results || []) {
    counts[row.entry_id] = Number(row.count) || 0;
  }
  const viewer_endorsed = (viewerRes.results || []).map((row) => row.entry_id);

  return respond({
    ok: true,
    counts,
    viewer_endorsed,
  });
}

async function handleListComments(env, id) {
  if (!SUBMISSION_ID_RE.test(id)) return fail(404, "not_found");

  const [exists, rowsRes, countRes] = await Promise.all([
    env.DB.prepare("SELECT id FROM submissions WHERE id = ?").bind(id).first(),
    env.DB.prepare(
      `SELECT id, submission_id, author_name, body, created_at
       FROM submission_comments
       WHERE submission_id = ?
       ORDER BY created_at ASC, id ASC
       LIMIT 200`
    ).bind(id).all(),
    env.DB.prepare("SELECT COUNT(*) AS n FROM submission_comments WHERE submission_id = ?").bind(id).first(),
  ]);

  if (!exists) return fail(404, "not_found");

  const items = (rowsRes.results || []).map((row) => ({
    id: row.id,
    submission_id: row.submission_id,
    author_name: row.author_name,
    body: row.body,
    created_at: row.created_at,
  }));

  return respond({
    ok: true,
    submission_id: id,
    total: Number(countRes?.n) || 0,
    items,
  });
}

async function handleCreateComment(req, env, id) {
  if (!SUBMISSION_ID_RE.test(id)) return fail(404, "not_found");

  const payload = await readJsonObject(req, 8192);
  if (typeof payload.body !== "string") return fail(422, "invalid_body");
  const commentBody = normalizeNewlines(payload.body).trim();
  if (commentBody.length < 1 || commentBody.length > 600 || CONTROL_CHARS_RE.test(commentBody)) {
    return fail(422, "invalid_body");
  }

  const authorRes = parseAuthorName(payload.author_name);
  if (!authorRes.ok) return fail(422, authorRes.error);

  const rate = await claimRateLimit(req, env, "comment", 1);
  if (!rate.allowed) return fail(429, "rate_limited", {"retry-after": "3600"});

  const exists = await env.DB.prepare("SELECT id FROM submissions WHERE id = ?").bind(id).first();
  if (!exists) return fail(404, "not_found");

  const {authorHash} = await computeIdentityHashes(req, env);
  const commentId = `CMT-${randomHex(6)}`;
  const now = nowIso();

  const [insertRes, , countRes] = await env.DB.batch([
    env.DB.prepare(
      `INSERT INTO submission_comments (id, submission_id, author_name, author_hash, body, created_at)
       SELECT ?, ?, ?, ?, ?, ? FROM submissions WHERE id = ?`
    ).bind(commentId, id, authorRes.value, authorHash, commentBody, now, id),
    env.DB.prepare(
      `UPDATE submissions
       SET comments_count = (SELECT COUNT(*) FROM submission_comments WHERE submission_id = ?)
       WHERE id = ?`
    ).bind(id, id),
    env.DB.prepare("SELECT comments_count FROM submissions WHERE id = ?").bind(id),
  ]);

  if (!insertRes.meta?.changes || !countRes.results?.[0]) {
    return fail(404, "not_found");
  }

  return respond(
    {
      ok: true,
      item: {
        id: commentId,
        submission_id: id,
        author_name: authorRes.value,
        body: commentBody,
        created_at: now,
      },
      comments_count: Number(countRes.results[0].comments_count) || 0,
    },
    201
  );
}

async function buildExportPayload(env, status, tableFilter = null) {
  const where = ["status = ?"];
  const binds = [status];
  if (tableFilter && tableFilter.length > 0) {
    where.push(`table_name IN (${tableFilter.map(() => "?").join(", ")})`);
    binds.push(...tableFilter);
  }

  const rowsRes = await env.DB.prepare(
    `SELECT ${PUBLIC_SUBMISSION_COLUMNS}
     FROM submissions
     WHERE ${where.join(" AND ")}
     ORDER BY table_name ASC, loc_key ASC, updated_at DESC, votes_count DESC, id ASC`
  ).bind(...binds).all();

  const tables = {};
  const submission_ids = [];
  const details = [];
  const creditMap = new Map();
  const seenKeys = new Set();

  for (const row of rowsRes.results || []) {
    if (!ALLOWED_TABLES.has(row.table_name)) continue;
    const dedupKey = `${row.table_name}::${row.loc_key}`;
    if (seenKeys.has(dedupKey)) continue;
    seenKeys.add(dedupKey);

    if (!tables[row.table_name]) tables[row.table_name] = {};
    tables[row.table_name][row.loc_key] = row.proposed_zhs;
    submission_ids.push(row.id);
    details.push(sanitizeSubmissionRow(row));
    creditMap.set(row.author_name, (creditMap.get(row.author_name) || 0) + 1);
  }

  const credits = [...creditMap.entries()]
    .map(([author_name, count]) => ({author_name, count}))
    .sort((a, b) => (b.count - a.count) || a.author_name.localeCompare(b.author_name, "zh-CN"));

  return {
    generated_at: nowIso(),
    count: details.length,
    tables,
    submission_ids,
    credits,
    details,
  };
}

async function handlePublicExportApproved(env) {
  const data = await buildExportPayload(env, "approved");
  return respond({
    ok: true,
    generated_at: data.generated_at,
    count: data.count,
    tables: data.tables,
    credits: data.credits,
  });
}

async function handleAdminLogin(req, env) {
  if (!env.ADMIN_PASSWORD || !env.SESSION_SECRET) {
    return fail(503, "admin_not_configured");
  }
  if (!sameOrigin(req)) return fail(403, "origin_mismatch");

  const rate = await claimRateLimit(req, env, "login", 1);
  if (!rate.allowed) return fail(429, "rate_limited", {"retry-after": "3600"});

  const body = await readJsonObject(req, 1024);
  const password = typeof body.password === "string" ? body.password : "";
  const passwordOk =
    password.length > 0 &&
    password.length <= 200 &&
    constantTimeEqual(await digest(password), await digest(env.ADMIN_PASSWORD));
  if (!passwordOk) return fail(401, "unauthorized");

  const token = await createSessionToken(env);
  return respond(
    {ok: true},
    200,
    {"set-cookie": formatCookie(ADMIN_COOKIE_NAME, token, SESSION_TTL_SECONDS)}
  );
}

async function handleAdminLogout(req, env) {
  const authInfo = await checkAdminAuth(req, env);
  if (authInfo.mode !== "bearer" && !sameOrigin(req)) {
    return fail(403, "origin_mismatch");
  }
  return respond(
    {ok: true},
    200,
    {"set-cookie": formatCookie(ADMIN_COOKIE_NAME, "", 0)}
  );
}

async function handleAdminPatchSubmission(req, env, id, authInfo) {
  if (!canMutate(req, authInfo)) return fail(403, "origin_mismatch");
  if (!SUBMISSION_ID_RE.test(id)) return fail(404, "not_found");

  const body = await readJsonObject(req, 16384);
  const allowedKeys = new Set(["status", "reviewer_note", "exclusive_approve"]);
  const keys = Object.keys(body);
  if (keys.length === 0 || keys.some((k) => !allowedKeys.has(k))) {
    return fail(422, "invalid_update");
  }

  const sets = [];
  const args = [];
  let nextStatus = null;

  if (Object.prototype.hasOwnProperty.call(body, "status")) {
    if (typeof body.status !== "string" || !STATUSES.has(body.status)) {
      return fail(422, "invalid_status");
    }
    nextStatus = body.status;
    sets.push("status = ?");
    args.push(body.status);
  }

  if (Object.prototype.hasOwnProperty.call(body, "reviewer_note")) {
    if (typeof body.reviewer_note !== "string") {
      return fail(422, "invalid_reviewer_note");
    }
    const note = normalizeNewlines(body.reviewer_note).trim();
    if (note.length > 1000 || CONTROL_CHARS_RE.test(note)) {
      return fail(422, "invalid_reviewer_note");
    }
    sets.push("reviewer_note = ?");
    args.push(note);
  }

  let exclusiveApprove = true;
  if (Object.prototype.hasOwnProperty.call(body, "exclusive_approve")) {
    if (typeof body.exclusive_approve !== "boolean") {
      return fail(422, "invalid_exclusive_approve");
    }
    exclusiveApprove = body.exclusive_approve;
  }

  if (sets.length === 0) return fail(422, "invalid_update");

  const target = await env.DB.prepare("SELECT id, entry_id FROM submissions WHERE id = ?").bind(id).first();
  if (!target) return fail(404, "not_found");

  const now = nowIso();
  sets.push("updated_at = ?");
  args.push(now);

  const statements = [];
  const shouldDemote = nextStatus === "approved" && exclusiveApprove;
  if (shouldDemote) {
    statements.push(
      env.DB.prepare(
        "UPDATE submissions SET status = 'pending', updated_at = ? WHERE entry_id = ? AND status = 'approved' AND id != ?"
      ).bind(now, target.entry_id, id)
    );
  }
  statements.push(
    env.DB.prepare(`UPDATE submissions SET ${sets.join(", ")} WHERE id = ?`).bind(...args, id),
    env.DB.prepare(`SELECT ${PUBLIC_SUBMISSION_COLUMNS} FROM submissions WHERE id = ?`).bind(id)
  );

  const results = await env.DB.batch(statements);
  const demoted = shouldDemote ? (results[0].meta?.changes || 0) : 0;
  const updatedRow = results[results.length - 1].results?.[0];
  if (!updatedRow) return fail(404, "not_found");

  return respond({
    ok: true,
    item: sanitizeSubmissionRow(updatedRow),
    demoted,
  });
}

async function handleAdminBatchReview(req, env, authInfo) {
  if (!canMutate(req, authInfo)) return fail(403, "origin_mismatch");
  const body = await readJsonObject(req, 65536);

  if (!Array.isArray(body.ids) || body.ids.length < 1 || body.ids.length > 500) {
    return fail(422, "invalid_ids");
  }
  const uniqueIds = [];
  const seen = new Set();
  for (const id of body.ids) {
    if (typeof id !== "string" || !SUBMISSION_ID_RE.test(id)) {
      return fail(422, "invalid_ids");
    }
    if (!seen.has(id)) {
      seen.add(id);
      uniqueIds.push(id);
    }
  }

  if (typeof body.status !== "string" || !STATUSES.has(body.status)) {
    return fail(422, "invalid_status");
  }

  const sets = ["status = ?"];
  const baseArgs = [body.status];

  if (Object.prototype.hasOwnProperty.call(body, "reviewer_note") && body.reviewer_note !== undefined) {
    if (typeof body.reviewer_note !== "string") {
      return fail(422, "invalid_reviewer_note");
    }
    const note = normalizeNewlines(body.reviewer_note).trim();
    if (note.length > 1000 || CONTROL_CHARS_RE.test(note)) {
      return fail(422, "invalid_reviewer_note");
    }
    sets.push("reviewer_note = ?");
    baseArgs.push(note);
  }

  sets.push("updated_at = ?");
  baseArgs.push(nowIso());

  const statements = [];
  for (let i = 0; i < uniqueIds.length; i += 50) {
    const slice = uniqueIds.slice(i, i + 50);
    statements.push(
      env.DB.prepare(
        `UPDATE submissions SET ${sets.join(", ")} WHERE id IN (${slice.map(() => "?").join(", ")})`
      ).bind(...baseArgs, ...slice)
    );
  }

  const results = await env.DB.batch(statements);
  let updated = 0;
  for (const r of results) updated += r.meta?.changes || 0;

  return respond({ok: true, updated});
}

async function handleAdminDeleteSubmission(req, env, id, authInfo) {
  if (!canMutate(req, authInfo)) return fail(403, "origin_mismatch");
  if (!SUBMISSION_ID_RE.test(id)) return fail(404, "not_found");

  const [, , subDel] = await env.DB.batch([
    env.DB.prepare("DELETE FROM submission_comments WHERE submission_id = ?").bind(id),
    env.DB.prepare("DELETE FROM submission_votes WHERE submission_id = ?").bind(id),
    env.DB.prepare("DELETE FROM submissions WHERE id = ?").bind(id),
  ]);

  if (!subDel.meta?.changes) return fail(404, "not_found");
  return respond({ok: true, deleted: id});
}

async function handleAdminDeleteComment(req, env, id, authInfo) {
  if (!canMutate(req, authInfo)) return fail(403, "origin_mismatch");
  if (!COMMENT_ID_RE.test(id)) return fail(404, "not_found");

  const existing = await env.DB.prepare(
    "SELECT id, submission_id FROM submission_comments WHERE id = ?"
  ).bind(id).first();
  if (!existing) return fail(404, "not_found");

  const [delRes, , countRes] = await env.DB.batch([
    env.DB.prepare("DELETE FROM submission_comments WHERE id = ?").bind(id),
    env.DB.prepare(
      `UPDATE submissions
       SET comments_count = (SELECT COUNT(*) FROM submission_comments WHERE submission_id = ?)
       WHERE id = ?`
    ).bind(existing.submission_id, existing.submission_id),
    env.DB.prepare("SELECT comments_count FROM submissions WHERE id = ?").bind(existing.submission_id),
  ]);

  if (!delRes.meta?.changes) return fail(404, "not_found");

  return respond({
    ok: true,
    deleted: id,
    submission_id: existing.submission_id,
    comments_count: Number(countRes.results?.[0]?.comments_count) || 0,
  });
}

async function handleAdminExportPatch(req, env) {
  const url = new URL(req.url);
  const status = (url.searchParams.get("status") || "approved").trim().toLowerCase();
  if (!STATUSES.has(status)) return fail(422, "invalid_status");

  let tableFilter = null;
  const rawTables = (url.searchParams.get("tables") || "").trim();
  if (rawTables) {
    const parts = rawTables.split(",").map((s) => s.trim()).filter(Boolean);
    if (parts.length === 0 || parts.some((t) => !ALLOWED_TABLES.has(t))) {
      return fail(422, "invalid_table_name");
    }
    tableFilter = [...new Set(parts)];
  }

  const data = await buildExportPayload(env, status, tableFilter);
  return respond({
    ok: true,
    status,
    generated_at: data.generated_at,
    count: data.count,
    tables: data.tables,
    submission_ids: data.submission_ids,
    credits: data.credits,
    details: data.details,
  });
}

function attachAssetSecurityHeaders(res) {
  const headers = new Headers(res.headers);
  headers.set("x-content-type-options", "nosniff");
  const contentType = (headers.get("content-type") || "").toLowerCase();
  if (contentType.startsWith("text/html")) {
    headers.set("content-security-policy", HTML_CSP);
    headers.set("referrer-policy", "same-origin");
    headers.set("x-frame-options", "DENY");
  }
  return new Response(res.body, {
    status: res.status,
    statusText: res.statusText,
    headers,
  });
}

async function serveSpaIndex(req, env) {
  if (!env.ASSETS || typeof env.ASSETS.fetch !== "function") {
    return fail(404, "not_found");
  }
  const init = {method: req.method, headers: req.headers};
  let res = await env.ASSETS.fetch(new Request(new URL("/", req.url), init));
  if (res.status === 404 || (res.status >= 300 && res.status < 400)) {
    res = await env.ASSETS.fetch(new Request(new URL("/index.html", req.url), init));
  }
  return attachAssetSecurityHeaders(res);
}

async function serveStaticAsset(req, env) {
  if (!env.ASSETS || typeof env.ASSETS.fetch !== "function") {
    return fail(404, "not_found");
  }
  const res = await env.ASSETS.fetch(req);
  return attachAssetSecurityHeaders(res);
}

function safeDecodeSegment(seg) {
  try {
    return decodeURIComponent(seg);
  } catch {
    return "";
  }
}

export default {
  async fetch(request, env) {
    const url = new URL(request.url);
    const pathname = url.pathname;
    const method = request.method;

    try {
      // Public API routes
      if (pathname === "/api/health") {
        if (method !== "GET") return fail(405, "method_not_allowed");
        return await handleHealth(env);
      }
      if (pathname === "/api/stats") {
        if (method !== "GET") return fail(405, "method_not_allowed");
        return await handleStats(request, env);
      }
      if (pathname === "/api/submissions") {
        if (method === "GET") return await handleListSubmissions(request, env);
        if (method === "POST") return await handleCreateSubmission(request, env);
        return fail(405, "method_not_allowed");
      }
      if (pathname === "/api/submissions/batch") {
        if (method !== "POST") return fail(405, "method_not_allowed");
        return await handleBatchSubmissions(request, env);
      }
      const voteMatch = pathname.match(/^\/api\/submissions\/([^/]+)\/vote$/);
      if (voteMatch) {
        if (method !== "POST") return fail(405, "method_not_allowed");
        return await handleToggleVote(request, env, safeDecodeSegment(voteMatch[1]));
      }
      const commentsMatch = pathname.match(/^\/api\/submissions\/([^/]+)\/comments$/);
      if (commentsMatch) {
        const subId = safeDecodeSegment(commentsMatch[1]);
        if (method === "GET") return await handleListComments(env, subId);
        if (method === "POST") return await handleCreateComment(request, env, subId);
        return fail(405, "method_not_allowed");
      }
      if (pathname === "/api/endorsements") {
        if (method !== "GET") return fail(405, "method_not_allowed");
        return await handleGetEndorsements(request, env);
      }
      if (pathname === "/api/endorsements/toggle") {
        if (method !== "POST") return fail(405, "method_not_allowed");
        return await handleToggleEndorsement(request, env);
      }
      if (pathname === "/api/export/approved") {
        if (method !== "GET") return fail(405, "method_not_allowed");
        return await handlePublicExportApproved(env);
      }

      // Admin authentication & session routes
      if (pathname === "/api/admin/login") {
        if (method !== "POST") return fail(405, "method_not_allowed");
        return await handleAdminLogin(request, env);
      }
      if (pathname === "/api/admin/logout") {
        if (method !== "POST") return fail(405, "method_not_allowed");
        return await handleAdminLogout(request, env);
      }
      if (pathname === "/api/admin/me") {
        if (method !== "GET") return fail(405, "method_not_allowed");
        const authInfo = await checkAdminAuth(request, env);
        return authInfo.ok
          ? respond({ok: true, authenticated: true, mode: authInfo.mode})
          : respond({ok: true, authenticated: false});
      }

      // Protected Admin API routes
      if (pathname.startsWith("/api/admin/")) {
        const authInfo = await checkAdminAuth(request, env);
        if (!authInfo.ok) return fail(401, "unauthorized");

        if (pathname === "/api/admin/submissions/batch-review") {
          if (method !== "POST") return fail(405, "method_not_allowed");
          return await handleAdminBatchReview(request, env, authInfo);
        }
        if (pathname === "/api/admin/export-patch") {
          if (method !== "GET") return fail(405, "method_not_allowed");
          return await handleAdminExportPatch(request, env);
        }

        const adminSubMatch = pathname.match(/^\/api\/admin\/submissions\/([^/]+)$/);
        if (adminSubMatch) {
          const id = safeDecodeSegment(adminSubMatch[1]);
          if (method === "PATCH") return await handleAdminPatchSubmission(request, env, id, authInfo);
          if (method === "DELETE") return await handleAdminDeleteSubmission(request, env, id, authInfo);
          return fail(405, "method_not_allowed");
        }
        const adminCommentMatch = pathname.match(/^\/api\/admin\/comments\/([^/]+)$/);
        if (adminCommentMatch) {
          if (method !== "DELETE") return fail(405, "method_not_allowed");
          return await handleAdminDeleteComment(request, env, safeDecodeSegment(adminCommentMatch[1]), authInfo);
        }
        return fail(404, "not_found");
      }

      // Any other /api/* route
      if (pathname === "/api" || pathname.startsWith("/api/")) {
        return fail(404, "not_found");
      }

      // Static assets & SPA entry points
      if (method === "GET" || method === "HEAD") {
        if (pathname === "/" || pathname === "/index.html" || pathname === "/admin" || pathname.startsWith("/admin/")) {
          return await serveSpaIndex(request, env);
        }
        return await serveStaticAsset(request, env);
      }

      return fail(404, "not_found");
    } catch (err) {
      if (err instanceof RequestFailure) {
        return fail(err.status, err.message);
      }
      console.error("worker error", err?.message);
      return fail(500, "server_error");
    }
  },
};
