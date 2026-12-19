import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { DatabaseSync } from 'node:sqlite';
import { fileURLToPath, pathToFileURL } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const room = mkdtempSync(join(here, 'luna-'));
const sdk = join(room, 'node_modules', '@anthropic-ai', 'sdk');
mkdirSync(sdk, { recursive: true });
writeFileSync(join(sdk, 'package.json'), JSON.stringify({ name: '@anthropic-ai/sdk', type: 'module', main: 'index.js' }));
writeFileSync(join(sdk, 'index.js'), 'export default class Anthropic {}');
writeFileSync(join(room, 'package.json'), JSON.stringify({ type: 'module' }));
writeFileSync(join(room, 'index.js'), readFileSync(join(here, 'src', 'index.js'), 'utf8'));
const { default: worker } = await import(pathToFileURL(join(room, 'index.js')).href);
process.on('exit', () => rmSync(room, { recursive: true, force: true }));

class Database {
  sqlite = new DatabaseSync(':memory:');
  constructor() {
    for (const file of ['0007_codes.sql', '0012_code_kinds.sql', '0015_max_passes.sql', '0016_points_ledger.sql', '0016_shared_code.sql', '0018_points_treats.sql', '0019_luna_free.sql']) {
      this.sqlite.exec(readFileSync(join(here, 'migrations', file), 'utf8'));
    }
  }
  prepare(sql) {
    const db = this;
    let values = [];
    const execute = method => {
      const query = db.sqlite.prepare(sql);
      if (method === 'first') return query.get(...values) ?? null;
      if (method === 'all') return { results: query.all(...values) };
      const result = query.run(...values);
      return { meta: { changes: Number(result.changes) } };
    };
    return {
      sql,
      bind(...sent) { values = sent; return this; },
      async first() { return execute('first'); },
      async all() { return execute('all'); },
      async run() { return execute('run'); },
      execute() { return execute(sql.startsWith('SELECT ') || /\bRETURNING\b/i.test(sql) ? 'all' : 'run'); }
    };
  }
  async batch(statements) {
    this.sqlite.exec('BEGIN');
    try {
      const results = statements.map(s => s.execute());
      this.sqlite.exec('COMMIT');
      return results;
    } catch (e) { this.sqlite.exec('ROLLBACK'); throw e; }
  }
}

const b64url = buf => Buffer.from(buf).toString('base64').replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
const sha256Hex = s => createHash('sha256').update(s).digest('hex');

const db = new Database();
const env = { DB: db, SALT: 'luna-salt', MAX_SECRET: 'luna-max-secret', OPENAI_API_KEY: 'sk-test-luna-key', LUNA_DAILY_DOLLARS: '6.5' };
const pending = [];
const ctx = { waitUntil(p) { pending.push(p); } };
const settle = async () => { await Promise.all(pending.splice(0)); };

let now = Date.UTC(2026, 11, 20, 12, 0, 0);
Date.now = () => now;

const forwarded = [];
let upstreamHandler = async (url, body) => Response.json({
  id: 'chatcmpl-test',
  object: 'chat.completion',
  model: body.model,
  choices: [{ index: 0, message: { role: 'assistant', content: 'hey choom' }, finish_reason: 'stop' }],
  usage: { prompt_tokens: 2500, completion_tokens: 100, prompt_tokens_details: { cached_tokens: 2000 } }
});

globalThis.fetch = async (url, options) => {
  const body = JSON.parse(options.body);
  forwarded.push({ url, auth: options.headers.Authorization, body });
  return upstreamHandler(url, body);
};

async function makeDevice(ip = '198.51.100.10') {
  const pair = await crypto.subtle.generateKey({ name: 'ECDSA', namedCurve: 'P-256' }, true, ['sign', 'verify']);
  const rawPub = await crypto.subtle.exportKey('raw', pair.publicKey);
  const pub = b64url(rawPub);
  const res = await worker.fetch(new Request('https://capri.test/max/device', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', 'capri-max': '1', 'CF-Connecting-IP': ip },
    body: JSON.stringify({ public_key: pub })
  }), env, ctx);
  assert.equal(res.status, 200);
  const { device } = await res.json();
  const sign = async (method, path, purpose) => {
    const timestamp = now;
    const nonce = crypto.randomUUID();
    const text = ['capri-max-v1', method, path, device, timestamp, nonce, purpose].join('\n');
    const sig = await crypto.subtle.sign({ name: 'ECDSA', hash: 'SHA-256' }, pair.privateKey, new TextEncoder().encode(text));
    return { timestamp, nonce, signature: b64url(sig) };
  };
  return { device, sign, ip };
}

async function lunaCall(dev, path, bodyObj = null, extraHeaders = {}) {
  const method = bodyObj === null ? 'GET' : 'POST';
  const raw = bodyObj === null ? '' : JSON.stringify(bodyObj);
  const proof = await dev.sign(method, path, 'luna\n' + sha256Hex(raw));
  const res = await worker.fetch(new Request('https://capri.test' + path, {
    method,
    headers: {
      ...(bodyObj === null ? {} : { 'Content-Type': 'application/json' }),
      'CF-Connecting-IP': dev.ip,
      'capri-device': dev.device,
      'capri-max-time': String(proof.timestamp),
      'capri-max-nonce': proof.nonce,
      'capri-max-signature': proof.signature,
      ...extraHeaders
    },
    ...(bodyObj === null ? {} : { body: raw })
  }), env, ctx);
  await settle();
  return res;
}

// 1. Register device & check GET /luna/v1/models
const dev = await makeDevice();
const modelsRes = await lunaCall(dev, '/luna/v1/models');
assert.equal(modelsRes.status, 200);
assert.equal(modelsRes.headers.get('capri-luna-tier'), 'free');
assert.equal(modelsRes.headers.get('capri-luna-chats-left'), '20');
assert.equal(modelsRes.headers.get('capri-luna-glances-left'), '20');
assert.equal(modelsRes.headers.get('capri-luna-watch-min'), '45');
const modelsJson = await modelsRes.json();
assert.equal(modelsJson.data[0].id, 'gpt-6-luna');

// 2. Chat request: prefix preserved, long history trimmed, cost settled with 90% cache discount
const longMsgs = [{ role: 'system', content: 'You are Capri.' }];
for (let i = 0; i < 20; i++) {
  longMsgs.push({ role: 'user', content: 'msg ' + i });
  longMsgs.push({ role: 'assistant', content: 'rep ' + i });
}
longMsgs.push({ role: 'user', content: 'latest' });
const chatRes = await lunaCall(dev, '/luna/v1/chat/completions', {
  model: 'anything',
  messages: longMsgs,
  max_completion_tokens: 500,
  stream: true
});
assert.equal(chatRes.status, 200);
assert.equal(chatRes.headers.get('capri-luna-chats-left'), '19');
assert.equal(chatRes.headers.get('capri-luna-glances-left'), '20');
assert.equal(forwarded.length, 1);
assert.equal(forwarded[0].body.model, 'gpt-6-luna');
assert.equal(forwarded[0].body.stream, false);
assert.equal(forwarded[0].body.messages[0].role, 'system');
assert.ok(forwarded[0].body.messages.length <= 17);
assert.equal(forwarded[0].body.messages[1].role, 'user');

// Verify micro-dollar cost: 500*0.10 + 2000*0.01 + 100*0.50 = 50 + 20 + 50 = 120 micro-dollars
const poolRow = db.sqlite.prepare("SELECT spent, held FROM luna_days WHERE device = 'pool'").get();
assert.equal(poolRow.spent, 120);
assert.equal(poolRow.held, 0);

// 3. Separate glance bucket: exhausting 20 glances blocks glance with luna_glances_used, while chat still works!
for (let i = 0; i < 20; i++) {
  const g = await lunaCall(dev, '/luna/v1/chat/completions', {
    messages: [{ role: 'system', content: 'Capri' }, { role: 'user', content: 'screen' }],
    max_completion_tokens: 200
  }, { 'capri-luna-kind': 'glance' });
  assert.equal(g.status, 200);
}
const glance21 = await lunaCall(dev, '/luna/v1/chat/completions', {
  messages: [{ role: 'user', content: 'screen again' }],
  max_completion_tokens: 200
}, { 'capri-luna-kind': 'glance' });
assert.equal(glance21.status, 429);
const glanceErr = await glance21.json();
assert.equal(glanceErr.error.code, 'luna_glances_used');

// Chat still works after glances are exhausted!
const chatStillWorks = await lunaCall(dev, '/luna/v1/chat/completions', {
  messages: [{ role: 'user', content: 'still chatting' }],
  max_completion_tokens: 400
});
assert.equal(chatStillWorks.status, 200);
assert.equal(chatStillWorks.headers.get('capri-luna-chats-left'), '18');

// 4. Glance spoofing with tools counts against chats, not glances!
const spoofed = await lunaCall(dev, '/luna/v1/chat/completions', {
  messages: [{ role: 'user', content: 'click button' }],
  tools: [{ type: 'function', function: { name: 'click', parameters: {} } }],
  max_completion_tokens: 200
}, { 'capri-luna-kind': 'glance' });
assert.equal(spoofed.status, 200);
assert.equal(spoofed.headers.get('capri-luna-chats-left'), '17');

// 5. Upstream 500 error refunds the user's turn count
upstreamHandler = async () => new Response('boom', { status: 502 });
const failed = await lunaCall(dev, '/luna/v1/chat/completions', {
  messages: [{ role: 'user', content: 'should refund' }],
  max_completion_tokens: 200
});
assert.equal(failed.status, 502);
assert.equal(failed.headers.get('capri-luna-chats-left'), '17');
upstreamHandler = async (url, body) => Response.json({
  id: 'chatcmpl-ok',
  choices: [{ index: 0, message: { role: 'assistant', content: 'ok' }, finish_reason: 'stop' }],
  usage: { prompt_tokens: 500, completion_tokens: 50 }
});

// 6. Instant Luna Day Pass redemption (no 1-hour wait!) upgrades limits to 250/150 & watch_min 30s
db.sqlite.prepare("INSERT OR REPLACE INTO device_points (device, balance, lifetime, day, updated) VALUES (?, 100, 100, '2026-12-20', ?)").run(dev.device, now);
const redemption = crypto.randomUUID();
const redeemProof = await dev.sign('POST', '/max/redeem', 'luna_day\n' + redemption);
const redeemRes = await worker.fetch(new Request('https://capri.test/max/redeem', {
  method: 'POST',
  headers: { 'Content-Type': 'application/json', 'capri-max': '1', 'CF-Connecting-IP': dev.ip },
  body: JSON.stringify({ device: dev.device, pass: 'luna_day', redemption, proof: redeemProof })
}), env, ctx);
assert.equal(redeemRes.status, 200);
const redeemJson = await redeemRes.json();
assert.equal(redeemJson.code, 'capri-luna');
assert.equal(redeemJson.balance, 75);
assert.equal(redeemJson.chat_limit, 250);
assert.equal(redeemJson.glance_limit, 150);
assert.equal(redeemJson.watch_min, 30);

// Glances immediately work again under Luna Day Pass!
const passGlance = await lunaCall(dev, '/luna/v1/chat/completions', {
  messages: [{ role: 'user', content: 'pass glance' }],
  max_completion_tokens: 200
}, { 'capri-luna-kind': 'glance' });
assert.equal(passGlance.status, 200);
assert.equal(passGlance.headers.get('capri-luna-tier'), 'luna_day');
assert.equal(passGlance.headers.get('capri-luna-watch-min'), '30');
assert.equal(passGlance.headers.get('capri-luna-chats-max'), '250');
assert.equal(passGlance.headers.get('capri-luna-glances-max'), '150');

// 7. Priority pool protection: at 90% of daily budget, free user gets 429 luna_pool_full while Luna Pass user succeeds!
db.sqlite.prepare("UPDATE luna_days SET spent = 5900000 WHERE device = 'pool'").run();
const freeDev = await makeDevice('198.51.100.22');
const freeBlocked = await lunaCall(freeDev, '/luna/v1/chat/completions', {
  messages: [{ role: 'user', content: 'hi' }],
  max_completion_tokens: 100
});
assert.equal(freeBlocked.status, 429);
assert.equal((await freeBlocked.json()).error.code, 'luna_pool_full');
const passPriority = await lunaCall(dev, '/luna/v1/chat/completions', {
  messages: [{ role: 'user', content: 'priority hi' }],
  max_completion_tokens: 100
});
assert.equal(passPriority.status, 200);

// 8. Streak escalation: Day 2 -> 25/25, Day 3 -> 30/30
now += 86400000;
const day2 = await lunaCall(freeDev, '/luna/v1/models');
assert.equal(day2.headers.get('capri-luna-streak'), '2');
assert.equal(day2.headers.get('capri-luna-chats-max'), '25');
assert.equal(day2.headers.get('capri-luna-glances-max'), '25');
now += 86400000;
const day3 = await lunaCall(freeDev, '/luna/v1/models');
assert.equal(day3.headers.get('capri-luna-streak'), '3');
assert.equal(day3.headers.get('capri-luna-chats-max'), '30');
assert.equal(day3.headers.get('capri-luna-glances-max'), '30');

console.log('PASS GPT-6 Luna free tier, separate glance bucket, prefix trim, cost metering, refund on 5xx, Luna Passes, priority pool and streak escalation');
