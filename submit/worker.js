// Takes the flows players publish from Starflow and holds them until someone has looked at them.
// There is no way to read a flow back from here: the list players see is the flows folder on GitHub.

export const LIMITS = {
  body: 64 * 1024, // bytes sent
  json: 512 * 1024, // bytes once the code is unpacked
  cards: 80,
  name: 60,
  about: 200,
  author: 40,
  perHour: 5, // from one sender
  waiting: 500, // flows not looked at yet
};

const SECTIONS = ["When", "Do", "Until", "After"];
const LINK = /:\/\/|\bwww\.|discord\.gg|\]\(/i;
const WEBHOOK = /discord(?:app)?\.com\/api\/webhooks/i;

class Refuse extends Error {
  constructor(message, status = 400) {
    super(message);
    this.status = status;
  }
}

export default {
  async fetch(request, env, ctx) {
    const { pathname } = new URL(request.url);
    if (pathname === "/") return reply(200, "Starflow sends published flows here. Get Starflow at https://github.com/ShadowstarTech/Starflow", true);
    if (pathname !== "/submit") return reply(404, "Nothing here.");
    if (request.method !== "POST") return reply(405, "Publish from inside Starflow.");
    try {
      const flow = await readFlow(request);
      return await store(request, env, ctx, flow);
    } catch (error) {
      if (error instanceof Refuse) return reply(error.status, error.message);
      console.error(error);
      return reply(500, "Something went wrong here. Try again later.");
    }
  },
};

function reply(status, message, ok = false) {
  return Response.json({ ok, message }, { status, headers: { "cache-control": "no-store", "x-content-type-options": "nosniff" } });
}

// Reads at most max bytes, whatever the sender claims the size is.
async function readAll(stream, max, tooBig) {
  const parts = [];
  let size = 0;
  const reader = stream.getReader();
  for (;;) {
    const { done, value } = await reader.read();
    if (done) break;
    size += value.length;
    if (size > max) {
      await reader.cancel().catch(() => {});
      throw new Refuse(tooBig, 413);
    }
    parts.push(value);
  }
  const all = new Uint8Array(size);
  let at = 0;
  for (const part of parts) {
    all.set(part, at);
    at += part.length;
  }
  return new TextDecoder().decode(all);
}

function line(value, max, what, needed) {
  // Control and direction characters can hide or flip text.
  const text = String(value ?? "")
    .replace(/[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]+/gu, " ")
    .replace(/\s+/g, " ")
    .trim();
  if (needed && text.length < 3) throw new Refuse(`Fill in ${what}.`);
  if (text.length > max) throw new Refuse(`Keep ${what} under ${max} characters.`);
  if (LINK.test(text)) throw new Refuse(`Leave links out of ${what}.`);
  return text;
}

async function unpack(code) {
  if (typeof code !== "string" || !code.startsWith("SF1.")) throw new Refuse("That isn't a Starflow share code.");
  let text;
  try {
    const bytes = Uint8Array.from(atob(code.slice(4).replace(/-/g, "+").replace(/_/g, "/")), (c) => c.charCodeAt(0));
    text = await readAll(new Blob([bytes]).stream().pipeThrough(new DecompressionStream("gzip")), LIMITS.json, "That flow is too big.");
    return JSON.parse(text);
  } catch (error) {
    if (error instanceof Refuse) throw error;
    throw new Refuse("That share code is damaged.");
  }
}

export async function readFlow(request) {
  if (!request.body) throw new Refuse("Nothing was sent.");
  let sent;
  try {
    sent = JSON.parse(await readAll(request.body, LIMITS.body, "That flow is too big."));
  } catch (error) {
    if (error instanceof Refuse) throw error;
    throw new Refuse("That isn't a flow.");
  }
  if (!sent || typeof sent !== "object") throw new Refuse("That isn't a flow.");

  const name = line(sent.name, LIMITS.name, "the name", true);
  const about = line(sent.about, LIMITS.about, "the description", true);
  const author = line(sent.author, LIMITS.author, "your name", false);
  const version = line(sent.version, 20, "the version", false);

  const flow = await unpack(sent.code);
  if (!flow || typeof flow !== "object" || Array.isArray(flow)) throw new Refuse("Publish one flow at a time.");
  const cards = flow.Cards;
  if (!Array.isArray(cards) || cards.length === 0) throw new Refuse("That flow has no cards.");
  if (cards.length > LIMITS.cards) throw new Refuse(`Keep it to ${LIMITS.cards} cards.`);
  for (const card of cards) {
    if (!card || typeof card !== "object" || typeof card.Type !== "string" || !SECTIONS.includes(card.Section)) throw new Refuse("That flow has a card this can't read.");
    if (card.Type === "webhook" && String(card.Value ?? "").trim()) throw new Refuse("Take the webhook link out first.");
  }
  if (!cards.some((c) => c.Section === "Do" && !c.Off)) throw new Refuse("That flow does nothing yet. Add a Do card.");
  if (WEBHOOK.test(JSON.stringify(flow))) throw new Refuse("Take the webhook link out first.");

  // The same flow sent twice is one flow, so names and ids are left out of the comparison.
  const same = JSON.stringify(cards, (key, value) => (key === "Id" || key === "Note" ? undefined : value));
  return { name, about, author, version, code: sent.code, hash: await sha(same) };
}

async function sha(text) {
  const bytes = new Uint8Array(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(text)));
  return [...bytes].map((b) => b.toString(16).padStart(2, "0")).join("");
}

async function store(request, env, ctx, flow) {
  const now = Date.now();
  const day = new Date(now).toISOString().slice(0, 10);
  const salt = crypto.randomUUID() + crypto.randomUUID();
  const old = now - 24 * 3600 * 1000;

  // The sender's address is only kept scrambled with a key that changes daily, and is dropped after a day.
  const rows = await env.DB.batch([
    env.DB.prepare("DELETE FROM settings WHERE key LIKE 'salt:%' AND key <> ?1").bind(`salt:${day}`),
    env.DB.prepare("INSERT OR IGNORE INTO settings (key, value) VALUES (?1, ?2)").bind(`salt:${day}`, salt),
    env.DB.prepare("UPDATE flows SET sender = '' WHERE sender <> '' AND at < ?1").bind(old),
    env.DB.prepare("SELECT key, value FROM settings WHERE key IN (?1, 'open')").bind(`salt:${day}`),
    env.DB.prepare("SELECT COUNT(*) AS n FROM flows WHERE status = 'new'"),
    env.DB.prepare("SELECT status FROM flows WHERE hash = ?1").bind(flow.hash),
  ]);
  const settings = Object.fromEntries(rows[3].results.map((r) => [r.key, r.value]));
  if (settings.open === "0") throw new Refuse("Publishing is closed for now. Try again another day.", 503);
  if (rows[4].results[0].n >= LIMITS.waiting) throw new Refuse("A lot of flows are waiting to be looked at. Try again another day.", 503);
  if (rows[5].results.length > 0) return reply(200, "This one was already sent.", true);

  const sender = await sha(settings[`salt:${day}`] + (request.headers.get("cf-connecting-ip") ?? ""));
  const recent = await env.DB.prepare("SELECT COUNT(*) AS n FROM flows WHERE sender = ?1 AND at > ?2").bind(sender, now - 3600 * 1000).first("n");
  if (recent >= LIMITS.perHour) throw new Refuse("That's a lot of flows at once. Try again in an hour.", 429);

  const added = await env.DB.prepare(
    "INSERT OR IGNORE INTO flows (id, at, hash, name, about, author, version, code, sender, status) VALUES (?1, ?2, ?3, ?4, ?5, ?6, ?7, ?8, ?9, 'new')",
  )
    .bind(crypto.randomUUID(), now, flow.hash, flow.name, flow.about, flow.author, flow.version, flow.code, sender)
    .run();
  if (added.meta.changes === 0) return reply(200, "This one was already sent.", true);

  if (env.NOTIFY_URL) ctx.waitUntil(notify(env.NOTIFY_URL, flow));
  return reply(200, "Sent. Once it's approved, it shows in Shared flows.", true);
}

// Optional: a note to a private Discord channel. NOTIFY_URL is a secret on the service, not in this repo.
async function notify(url, flow) {
  const content = `New flow to look at: ${flow.name}\n${flow.about}`.replace(/[`*_~|<>@]/g, "").slice(0, 400);
  try {
    await fetch(url, { method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify({ content, allowed_mentions: { parse: [] } }) });
  } catch (error) {
    console.error("notify failed", error);
  }
}
