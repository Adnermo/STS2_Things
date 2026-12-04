CREATE INDEX IF NOT EXISTS idx_reports_desync_date ON reports(has_desync, created_at DESC);
