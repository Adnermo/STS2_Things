import fs from "node:fs";
import path from "node:path";
import {spawnSync} from "node:child_process";
import {fileURLToPath} from "node:url";

const root = path.dirname(fileURLToPath(import.meta.url));
export const DATABASE_NAME = "sts2-things-text-contrib";

export const BASE_TABLES_DDL = [
  `CREATE TABLE IF NOT EXISTS submissions (
    id TEXT PRIMARY KEY,
    entry_id TEXT NOT NULL,
    table_name TEXT NOT NULL,
    loc_key TEXT NOT NULL,
    zone_id TEXT NOT NULL,
    base_zhs TEXT NOT NULL,
    proposed_zhs TEXT NOT NULL,
    rationale TEXT NOT NULL DEFAULT '',
    author_name TEXT NOT NULL,
    author_hash TEXT NOT NULL,
    status TEXT NOT NULL DEFAULT 'pending',
    reviewer_note TEXT NOT NULL DEFAULT '',
    votes_count INTEGER NOT NULL DEFAULT 1,
    upvotes_count INTEGER NOT NULL DEFAULT 1,
    downvotes_count INTEGER NOT NULL DEFAULT 0,
    comments_count INTEGER NOT NULL DEFAULT 0,
    has_var_warning INTEGER NOT NULL DEFAULT 0,
    created_at TEXT NOT NULL,
    updated_at TEXT NOT NULL
  )`,
  `CREATE TABLE IF NOT EXISTS submission_votes (
    submission_id TEXT NOT NULL,
    voter_hash TEXT NOT NULL,
    vote INTEGER NOT NULL DEFAULT 1,
    created_at TEXT NOT NULL,
    PRIMARY KEY (submission_id, voter_hash)
  )`,
  `CREATE TABLE IF NOT EXISTS entry_endorsements (
    entry_id TEXT NOT NULL,
    zone_id TEXT NOT NULL,
    voter_hash TEXT NOT NULL,
    created_at TEXT NOT NULL,
    PRIMARY KEY (entry_id, voter_hash)
  )`,
  `CREATE TABLE IF NOT EXISTS submission_comments (
    id TEXT PRIMARY KEY,
    submission_id TEXT NOT NULL,
    author_name TEXT NOT NULL,
    author_hash TEXT NOT NULL,
    body TEXT NOT NULL,
    created_at TEXT NOT NULL
  )`,
  `CREATE TABLE IF NOT EXISTS rate_limits (
    bucket TEXT PRIMARY KEY,
    count INTEGER NOT NULL,
    updated_at TEXT NOT NULL
  )`,
];

export const SUBMISSION_COLUMN_MIGRATIONS = [
  ["rationale", "ALTER TABLE submissions ADD COLUMN rationale TEXT NOT NULL DEFAULT ''"],
  ["status", "ALTER TABLE submissions ADD COLUMN status TEXT NOT NULL DEFAULT 'pending'"],
  ["reviewer_note", "ALTER TABLE submissions ADD COLUMN reviewer_note TEXT NOT NULL DEFAULT ''"],
  ["votes_count", "ALTER TABLE submissions ADD COLUMN votes_count INTEGER NOT NULL DEFAULT 1"],
  ["upvotes_count", "ALTER TABLE submissions ADD COLUMN upvotes_count INTEGER NOT NULL DEFAULT 1"],
  ["downvotes_count", "ALTER TABLE submissions ADD COLUMN downvotes_count INTEGER NOT NULL DEFAULT 0"],
  ["comments_count", "ALTER TABLE submissions ADD COLUMN comments_count INTEGER NOT NULL DEFAULT 0"],
  ["has_var_warning", "ALTER TABLE submissions ADD COLUMN has_var_warning INTEGER NOT NULL DEFAULT 0"],
  ["updated_at", "ALTER TABLE submissions ADD COLUMN updated_at TEXT NOT NULL DEFAULT ''"],
];

export const VOTE_COLUMN_MIGRATIONS = [
  ["vote", "ALTER TABLE submission_votes ADD COLUMN vote INTEGER NOT NULL DEFAULT 1"],
];

export const INDEX_DDL = [
  "CREATE INDEX IF NOT EXISTS idx_sub_entry_status_votes ON submissions(entry_id, status, votes_count DESC, created_at DESC)",
  "CREATE INDEX IF NOT EXISTS idx_sub_zone_status ON submissions(zone_id, status, votes_count DESC)",
  "CREATE INDEX IF NOT EXISTS idx_sub_status_date ON submissions(status, created_at DESC)",
  "CREATE INDEX IF NOT EXISTS idx_sub_author ON submissions(author_name, created_at DESC)",
  "CREATE INDEX IF NOT EXISTS idx_votes_sub ON submission_votes(submission_id)",
  "CREATE INDEX IF NOT EXISTS idx_rate_updated ON rate_limits(updated_at)",
  "CREATE INDEX IF NOT EXISTS idx_endorse_zone ON entry_endorsements(zone_id, entry_id)",
  "CREATE INDEX IF NOT EXISTS idx_endorse_voter ON entry_endorsements(voter_hash, zone_id)",
  "CREATE INDEX IF NOT EXISTS idx_comments_sub_date ON submission_comments(submission_id, created_at ASC)",
];

export const BACKFILL_COUNTERS_SQL = `UPDATE submissions
  SET upvotes_count = (SELECT COUNT(*) FROM submission_votes WHERE submission_id = submissions.id AND vote = 1),
      downvotes_count = (SELECT COUNT(*) FROM submission_votes WHERE submission_id = submissions.id AND vote = -1),
      votes_count = (SELECT COALESCE(SUM(vote), 0) FROM submission_votes WHERE submission_id = submissions.id),
      comments_count = (SELECT COUNT(*) FROM submission_comments WHERE submission_id = submissions.id)`;

export function missingColumns(existing) {
  const columns = new Set(existing);
  return SUBMISSION_COLUMN_MIGRATIONS
    .filter(([name]) => !columns.has(name))
    .map(([, statement]) => statement);
}

export function missingVoteColumns(existing) {
  const columns = new Set(existing);
  return VOTE_COLUMN_MIGRATIONS
    .filter(([name]) => !columns.has(name))
    .map(([, statement]) => statement);
}

function resolveWranglerEntrypoint() {
  const candidates = [
    process.env.WRANGLER_JS,
    process.env.APPDATA ? path.join(process.env.APPDATA, "npm/node_modules/wrangler/bin/wrangler.js") : null,
  ].filter(Boolean);
  for (const candidate of candidates) {
    if (fs.existsSync(candidate)) return candidate;
  }
  throw new Error("Set WRANGLER_JS to the installed Wrangler entrypoint");
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const remote = process.argv.includes("--remote");
  const local = process.argv.includes("--local");
  if (!remote && !local) throw new Error("Specify --local or --remote explicitly");
  if (remote && local) throw new Error("Specify only one of --local or --remote");

  const script = resolveWranglerEntrypoint();

  function query(sql) {
    const compact = sql.replace(/\s+/g, " ").trim();
    const result = spawnSync(
      process.execPath,
      [script, "d1", "execute", DATABASE_NAME, remote ? "--remote" : "--local", "--json", "--command", compact],
      {cwd: root, encoding: "utf8", timeout: 60000}
    );
    if (result.status !== 0) {
      throw new Error("D1 migration command failed: " + (result.stderr || result.stdout || "unknown error"));
    }
    return JSON.parse(result.stdout);
  }

  for (const ddl of BASE_TABLES_DDL) query(ddl);

  const info = query("PRAGMA table_info(submissions)");
  const existingCols = info.flatMap(r => r.results || []).map(r => r.name);
  const addedSub = missingColumns(existingCols);
  for (const sql of addedSub) query(sql);

  const voteInfo = query("PRAGMA table_info(submission_votes)");
  const existingVoteCols = voteInfo.flatMap(r => r.results || []).map(r => r.name);
  const addedVote = missingVoteColumns(existingVoteCols);
  for (const sql of addedVote) query(sql);

  if (addedSub.length > 0 || addedVote.length > 0) {
    query(BACKFILL_COUNTERS_SQL);
  }

  for (const ddl of INDEX_DDL) query(ddl);

  const finalInfo = query("PRAGMA table_info(submissions)");
  const finalCols = finalInfo.flatMap(r => r.results || []).map(r => r.name);
  const finalVoteInfo = query("PRAGMA table_info(submission_votes)");
  const finalVoteCols = finalVoteInfo.flatMap(r => r.results || []).map(r => r.name);
  console.log(JSON.stringify({
    ok: true,
    database: DATABASE_NAME,
    target: remote ? "remote" : "local",
    added_columns: addedSub.length + addedVote.length,
    added_submission_columns: addedSub.length,
    added_vote_columns: addedVote.length,
    total_columns: finalCols.length,
    total_vote_columns: finalVoteCols.length,
    reentrant: missingColumns(finalCols).length === 0 && missingVoteColumns(finalVoteCols).length === 0,
  }));
}
