// Runs the service against a real SQLite database in memory: node --test submit/worker.test.mjs
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { gzipSync } from "node:zlib";
import { DatabaseSync } from "node:sqlite";
import worker, { LIMITS } from "./worker.js";

// The part of D1 the service uses.
function d1() {
  const db = new DatabaseSync(":memory:");
  db.exec(readFileSync(new URL("./schema.sql", import.meta.url), "utf8"));
  const prepare = (sql, args = []) => ({
    bind: (...next) => prepare(sql, next),
    all: async () => ({ results: db.prepare(sql).all(...args) }),
    run: async () => ({ meta: { changes: Number(db.prepare(sql).run(...args).changes) } }),
    first: async (column) => db.prepare(sql).get(...args)?.[column],
    now: () => (/^\s*select/i.test(sql) ? { results: db.prepare(sql).all(...args) } : (db.prepare(sql).run(...args), { results: [] })),
  });
  return { raw: db, prepare, batch: async (list) => list.map((s) => s.now()) };
}

const code = (flow) => "SF1." + gzipSync(JSON.stringify(flow)).toString("base64url");
const flow = (value = "busy", more = {}) => ({
  Id: Math.random().toString(16), Name: "x", Cards: [
    { Id: "a", Section: "When", Type: "state", Value: "InDuty" },
    { Id: "b", Section: "Do", Type: "online", Value: value },
  ], ...more,
});
const good = (value) => ({ name: "Busy in duties", about: "Sets busy while you are in a duty.", author: "", version: "0.0.4.0", code: code(flow(value)) });

async function send(env, body, ip = "1.2.3.4", method = "POST", path = "/submit") {
  const raw = typeof body === "string" ? body : JSON.stringify(body);
  const waits = [];
  const response = await worker.fetch(
    new Request("https://flows.example" + path, { method, headers: { "cf-connecting-ip": ip }, body: method === "POST" ? raw : undefined }),
    env, { waitUntil: (p) => waits.push(p) });
  await Promise.all(waits);
  return { status: response.status, ...(await response.json()) };
}

test("keeps a good flow", async () => {
  const env = { DB: d1() };
  const answer = await send(env, good());
  assert.equal(answer.status, 200);
  assert.equal(answer.ok, true);
  const row = env.DB.raw.prepare("SELECT * FROM flows").get();
  assert.equal(row.name, "Busy in duties");
  assert.equal(row.status, "new");
  assert.ok(!JSON.stringify(row).includes("1.2.3.4"));
});

test("the same flow twice is one flow", async () => {
  const env = { DB: d1() };
  await send(env, good());
  const again = await send(env, { ...good(), name: "Another name" }, "9.9.9.9");
  assert.match(again.message, /already/);
  assert.equal(env.DB.raw.prepare("SELECT COUNT(*) n FROM flows").get().n, 1);
});

test("one sender is slowed down, others are not", async () => {
  const env = { DB: d1() };
  for (let i = 0; i < LIMITS.perHour; i++) assert.equal((await send(env, good("s" + i))).status, 200);
  assert.equal((await send(env, good("more"))).status, 429);
  assert.equal((await send(env, good("more"), "5.6.7.8")).status, 200);
});

test("addresses are dropped after a day", async () => {
  const env = { DB: d1() };
  await send(env, good());
  env.DB.raw.exec("UPDATE flows SET at = at - 90000000; INSERT INTO settings VALUES ('salt:2000-01-01', 'old')");
  await send(env, good("next"));
  assert.equal(env.DB.raw.prepare("SELECT COUNT(*) n FROM flows WHERE sender <> ''").get().n, 1);
  assert.equal(env.DB.raw.prepare("SELECT COUNT(*) n FROM settings WHERE key LIKE 'salt:%'").get().n, 1);
});

test("can be closed", async () => {
  const env = { DB: d1() };
  env.DB.raw.exec("UPDATE settings SET value = '0' WHERE key = 'open'");
  assert.equal((await send(env, good())).status, 503);
});

test("refuses what isn't a flow", async () => {
  const env = { DB: d1() };
  const bad = {
    "not json": "hello",
    "null": "null",
    "no code": { ...good(), code: undefined },
    "damaged code": { ...good(), code: good().code.slice(0, -12) },
    "no name": { ...good(), name: " " },
    "no description": { ...good(), about: "" },
    "long description": { ...good(), about: "x".repeat(LIMITS.about + 1) },
    "a link": { ...good(), about: "Get it at https://example.com now" },
    "a list of flows": { ...good(), code: code([flow(), flow()]) },
    "no cards": { ...good(), code: code(flow("x", { Cards: [] })) },
    "odd section": { ...good(), code: code(flow("x", { Cards: [{ Section: "Else", Type: "state" }] })) },
    "nothing to do": { ...good(), code: code(flow("x", { Cards: [{ Section: "When", Type: "state" }] })) },
    "webhook card": { ...good(), code: code(flow("x", { Cards: [{ Section: "Do", Type: "webhook", Value: "https://x.example/abc" }] })) },
    "webhook in a command": { ...good(), code: code(flow("discord.com/api/webhooks/1/abc")) },
    "unpacks too big": { ...good(), code: code(flow("x".repeat(LIMITS.json))) },
    "too big": "x".repeat(LIMITS.body + 1),
  };
  for (const [what, body] of Object.entries(bad)) {
    const answer = await send(env, body);
    assert.ok(answer.status >= 400 && answer.status < 500, `${what}: ${answer.status} ${answer.message}`);
    assert.equal(answer.ok, false, what);
  }
  assert.equal(env.DB.raw.prepare("SELECT COUNT(*) n FROM flows").get().n, 0);
});

test("hidden characters are taken out of names", async () => {
  const env = { DB: d1() };
  await send(env, { ...good(), name: "Busy\u202e in\n\u200b duties" });
  assert.equal(env.DB.raw.prepare("SELECT name FROM flows").get().name, "Busy in duties");
});

test("nothing can be read back", async () => {
  const env = { DB: d1() };
  await send(env, good());
  assert.equal((await send(env, "", "1.1.1.1", "GET")).status, 405);
  assert.equal((await send(env, "", "1.1.1.1", "GET", "/flows")).status, 404);
});

test("the note to Discord can't ping or format", async () => {
  const env = { DB: d1(), NOTIFY_URL: "https://notify.example" };
  const real = globalThis.fetch;
  let sent;
  globalThis.fetch = async (_, init) => ((sent = JSON.parse(init.body)), new Response(""));
  try { await send(env, { ...good(), name: "@everyone **hi**" }); } finally { globalThis.fetch = real; }
  assert.ok(!/[@*]/.test(sent.content));
  assert.deepEqual(sent.allowed_mentions, { parse: [] });
});
