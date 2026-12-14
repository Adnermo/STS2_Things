CREATE TABLE IF NOT EXISTS submissions (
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
);

CREATE TABLE IF NOT EXISTS submission_votes (
  submission_id TEXT NOT NULL,
  voter_hash TEXT NOT NULL,
  vote INTEGER NOT NULL DEFAULT 1,
  created_at TEXT NOT NULL,
  PRIMARY KEY (submission_id, voter_hash)
);

CREATE TABLE IF NOT EXISTS entry_endorsements (
  entry_id TEXT NOT NULL,
  zone_id TEXT NOT NULL,
  voter_hash TEXT NOT NULL,
  created_at TEXT NOT NULL,
  PRIMARY KEY (entry_id, voter_hash)
);

CREATE TABLE IF NOT EXISTS submission_comments (
  id TEXT PRIMARY KEY,
  submission_id TEXT NOT NULL,
  author_name TEXT NOT NULL,
  author_hash TEXT NOT NULL,
  body TEXT NOT NULL,
  created_at TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS rate_limits (
  bucket TEXT PRIMARY KEY,
  count INTEGER NOT NULL,
  updated_at TEXT NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_sub_entry_status_votes ON submissions(entry_id, status, votes_count DESC, created_at DESC);
CREATE INDEX IF NOT EXISTS idx_sub_zone_status ON submissions(zone_id, status, votes_count DESC);
CREATE INDEX IF NOT EXISTS idx_sub_status_date ON submissions(status, created_at DESC);
CREATE INDEX IF NOT EXISTS idx_sub_author ON submissions(author_name, created_at DESC);
CREATE INDEX IF NOT EXISTS idx_votes_sub ON submission_votes(submission_id);
CREATE INDEX IF NOT EXISTS idx_rate_updated ON rate_limits(updated_at);
CREATE INDEX IF NOT EXISTS idx_endorse_zone ON entry_endorsements(zone_id, entry_id);
CREATE INDEX IF NOT EXISTS idx_endorse_voter ON entry_endorsements(voter_hash, zone_id);
CREATE INDEX IF NOT EXISTS idx_comments_sub_date ON submission_comments(submission_id, created_at ASC);
