-- Flows players published, waiting to be looked at. status: new, added, or declined.
CREATE TABLE IF NOT EXISTS flows (
  id TEXT PRIMARY KEY,
  at INTEGER NOT NULL,
  hash TEXT NOT NULL UNIQUE,
  name TEXT NOT NULL,
  about TEXT NOT NULL,
  author TEXT NOT NULL DEFAULT '',
  version TEXT NOT NULL DEFAULT '',
  code TEXT NOT NULL,
  sender TEXT NOT NULL DEFAULT '',
  status TEXT NOT NULL DEFAULT 'new'
);
CREATE INDEX IF NOT EXISTS flows_status ON flows (status, at);
CREATE INDEX IF NOT EXISTS flows_sender ON flows (sender, at);

-- open = 0 turns publishing off. The daily key that scrambles addresses is kept here too.
CREATE TABLE IF NOT EXISTS settings (key TEXT PRIMARY KEY, value TEXT NOT NULL);
INSERT OR IGNORE INTO settings (key, value) VALUES ('open', '1');
