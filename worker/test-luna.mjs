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
const env = { DB: db, SALT: 'luna-salt', MAX_SECRET: 'luna-max-secret', OPENAI_API_KEY: 'sk-test-luna-key', LUNA_DAILY_DOLLARS: '28' };
const pending = [];
const ctx = { waitUntil(p) { pending.push(p); } };
const settle = async () => { await Promise.all(pending.splice(0)); };

let now = Date.UTC(2026, 11, 28, 12, 0, 0);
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

async function pointsPost(dev, path, bodyObj, purpose) {
  const proof = await dev.sign('POST', path, purpose);
  return worker.fetch(new Request('https://capri.test' + path, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', 'capri-max': '1', 'CF-Connecting-IP': dev.ip },
    body: JSON.stringify({ device: dev.device, ...bodyObj, proof })
  }), env, ctx);
}

// 1. Register device & check GET /luna/v1/models reflects the 7-day free event (250/150, 30s watch min, ends Jan 5 2027)
const dev = await makeDevice();
const modelsRes = await lunaCall(dev, '/luna/v1/models');
assert.equal(modelsRes.status, 200);
assert.equal(modelsRes.headers.get('capri-luna-tier'), 'event');
assert.equal(modelsRes.headers.get('capri-luna-chats-left'), '250');
assert.equal(modelsRes.headers.get('capri-luna-chats-max'), '250');
assert.equal(modelsRes.headers.get('capri-luna-glances-left'), '150');
assert.equal(modelsRes.headers.get('capri-luna-glances-max'), '150');
assert.equal(modelsRes.headers.get('capri-luna-decisions-left'), '1000');
assert.equal(modelsRes.headers.get('capri-luna-decisions-max'), '1000');
assert.equal(modelsRes.headers.get('capri-luna-watch-min'), '30');
assert.equal(modelsRes.headers.get('capri-luna-ends'), '2027-01-05T00:00:00.000Z');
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
assert.equal(chatRes.headers.get('capri-luna-chats-left'), '249');
assert.equal(chatRes.headers.get('capri-luna-glances-left'), '150');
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

// 3. Separate glance bucket: 150 free glances, 151st blocked while chat still works
db.sqlite.prepare("UPDATE luna_days SET glances = 149 WHERE day = '2026-12-28' AND device = ?").run(dev.device);
const glance150 = await lunaCall(dev, '/luna/v1/chat/completions', {
  messages: [{ role: 'system', content: 'Capri' }, { role: 'user', content: 'screen' }],
  max_completion_tokens: 200
}, { 'capri-luna-kind': 'glance' });
assert.equal(glance150.status, 200);
assert.equal(glance150.headers.get('capri-luna-glances-left'), '0');
const glance151 = await lunaCall(dev, '/luna/v1/chat/completions', {
  messages: [{ role: 'user', content: 'screen again' }],
  max_completion_tokens: 200
}, { 'capri-luna-kind': 'glance' });
assert.equal(glance151.status, 429);
assert.equal((await glance151.json()).error.code, 'luna_glances_used');

// Chat still works after glances are exhausted!
const chatStillWorks = await lunaCall(dev, '/luna/v1/chat/completions', {
  messages: [{ role: 'user', content: 'still chatting' }],
  max_completion_tokens: 400
});
assert.equal(chatStillWorks.status, 200);
assert.equal(chatStillWorks.headers.get('capri-luna-chats-left'), '248');

// 4. Glance spoofing with tools counts against chats, not glances!
const spoofed = await lunaCall(dev, '/luna/v1/chat/completions', {
  messages: [{ role: 'user', content: 'click button' }],
  tools: [{ type: 'function', function: { name: 'click', parameters: {} } }],
  max_completion_tokens: 200
}, { 'capri-luna-kind': 'glance' });
assert.equal(spoofed.status, 200);
assert.equal(spoofed.headers.get('capri-luna-chats-left'), '247');

// 5. Upstream 502 error refunds the user's turn count
upstreamHandler = async () => new Response('boom', { status: 502 });
const failed = await lunaCall(dev, '/luna/v1/chat/completions', {
  messages: [{ role: 'user', content: 'should refund' }],
  max_completion_tokens: 200
});
assert.equal(failed.status, 502);
assert.equal(failed.headers.get('capri-luna-chats-left'), '247');
upstreamHandler = async () => Response.json({
  id: 'chatcmpl-ok',
  choices: [{ index: 0, message: { role: 'assistant', content: 'ok' }, finish_reason: 'stop' }],
  usage: { prompt_tokens: 500, completion_tokens: 50 }
});

// 6. Points state reports luna_open + luna_ends, and Join The Guild Discord (follow id 8) pays +100 once!
const stateRes = await pointsPost(dev, '/points/state', {}, 'state');
assert.equal(stateRes.status, 200);
const stateJson = await stateRes.json();
assert.equal(stateJson.luna_open, true);
assert.equal(stateJson.luna_ends, Date.UTC(2027, 0, 5, 0, 0, 0));
assert.equal(stateJson.luna.chats_max, 250);
assert.equal(stateJson.luna.glances_max, 150);

const guildEarn1 = await pointsPost(dev, '/points/earn', { kind: 'follow', id: 8, double_flip: false }, 'earn\nfollow\n8\n0');
assert.equal(guildEarn1.status, 200);
const guildJson1 = await guildEarn1.json();
assert.equal(guildJson1.ok, true);
assert.equal(guildJson1.amount, 100);
assert.equal(guildJson1.balance, 100);

const guildEarn2 = await pointsPost(dev, '/points/earn', { kind: 'follow', id: 8, double_flip: false }, 'earn\nfollow\n8\n0');
assert.equal(guildEarn2.status, 200);
const guildJson2 = await guildEarn2.json();
assert.equal(guildJson2.ok, false);
assert.equal(guildJson2.error, 'already_claimed');
assert.equal(guildJson2.balance, 100);

// 7. Luna passes are disabled during the free 7-day event (no points deducted)
const redemption = crypto.randomUUID();
const redeemProof = await dev.sign('POST', '/max/redeem', 'luna_day\n' + redemption);
const redeemRes = await worker.fetch(new Request('https://capri.test/max/redeem', {
  method: 'POST',
  headers: { 'Content-Type': 'application/json', 'capri-max': '1', 'CF-Connecting-IP': dev.ip },
  body: JSON.stringify({ device: dev.device, pass: 'luna_day', redemption, proof: redeemProof })
}), env, ctx);
assert.equal(redeemRes.status, 400);
assert.equal((await redeemRes.json()).error, 'luna_free_event');
const balRow = db.sqlite.prepare('SELECT balance FROM device_points WHERE device = ?').get(dev.device);
assert.equal(balRow.balance, 100);

// 8. Decisions API (/luna/v1/decisions): separate 1000/day bucket, $0 output cost, refund on 5xx, validation & origin block
const originBlocked = await lunaCall(dev, '/luna/v1/decisions', { input: 'hi', questions: [{ type: 'predicate', name: 'ok', instructions: 'ok?' }] }, { Origin: 'https://evil.test' });
assert.equal(originBlocked.status, 403);
const badDec = await lunaCall(dev, '/luna/v1/decisions', { input: '', questions: [] });
assert.equal(badDec.status, 400);

const spentBeforeDec = db.sqlite.prepare("SELECT spent FROM luna_days WHERE device = 'pool'").get().spent;
upstreamHandler = async (url, body) => {
  assert.equal(url, 'https://api.openai.com/v1/decisions');
  assert.equal(body.model, 'gpt-6-luna');
  assert.equal(body.questions.length, 2);
  return Response.json({
    model: 'gpt-6-luna',
    answers: [
      { type: 'choice', name: 'move', choice: 'click:t2', confidence: 0.94, probabilities: [{ value: 'click:t2', probability: 0.94 }, { value: 'escalate', probability: 0.06 }] },
      { type: 'predicate', name: 'safe', probability: 0.98 }
    ],
    usage: { input_tokens: 1000, input_tokens_details: { cached_tokens: 0 }, output_tokens: 0 }
  });
};
const decRes = await lunaCall(dev, '/luna/v1/decisions', {
  input: 'Goal: click Search\n[2] button "Search"',
  questions: [
    { type: 'choice', name: 'move', instructions: 'Pick next step', choices: [{ value: 'click:t2', description: 'Click Search' }, { value: 'escalate', description: 'Escalate' }] },
    { type: 'predicate', name: 'safe', instructions: 'Is this safe?' }
  ]
});
assert.equal(decRes.status, 200);
assert.equal(decRes.headers.get('capri-luna-decisions-left'), '999');
assert.equal(decRes.headers.get('capri-luna-chats-left'), '247');
assert.equal(decRes.headers.get('capri-luna-glances-left'), '0');
const spentAfterDec = db.sqlite.prepare("SELECT spent, held FROM luna_days WHERE device = 'pool'").get();
assert.equal(spentAfterDec.spent - spentBeforeDec, 100); // 1000 * 0.10 + 0 output
assert.equal(spentAfterDec.held, 0);

// Upstream 500 and 401 refund decision count
upstreamHandler = async () => new Response('fail', { status: 500 });
const decFail = await lunaCall(dev, '/luna/v1/decisions', {
  input: 'Goal: test refund',
  questions: [{ type: 'predicate', name: 'ok', instructions: 'Is ok?' }]
});
assert.equal(decFail.status, 500);
assert.equal(decFail.headers.get('capri-luna-decisions-left'), '999');

upstreamHandler = async () => Response.json({ error: { code: 'missing_scope' } }, { status: 401 });
const decUnauth = await lunaCall(dev, '/luna/v1/decisions', {
  input: 'Goal: test 401 refund',
  questions: [{ type: 'predicate', name: 'ok', instructions: 'Is ok?' }]
});
assert.equal(decUnauth.status, 401);
assert.equal(decUnauth.headers.get('capri-luna-decisions-left'), '999');

// Per-device 1000/day decision cap
db.sqlite.prepare("UPDATE luna_days SET decisions = 1000 WHERE day = '2026-12-28' AND device = ?").run(dev.device);
const decCap = await lunaCall(dev, '/luna/v1/decisions', {
  input: 'Goal: over limit',
  questions: [{ type: 'predicate', name: 'ok', instructions: 'Is ok?' }]
});
assert.equal(decCap.status, 429);
assert.equal((await decCap.json()).error.code, 'luna_decisions_used');
db.sqlite.prepare("UPDATE luna_days SET decisions = 1 WHERE day = '2026-12-28' AND device = ?").run(dev.device);

// 9. $28/day hard pool ceiling protects the $200 credit (chat + decisions)
db.sqlite.prepare("UPDATE luna_days SET spent = 28000000 WHERE device = 'pool'").run();
const capped = await lunaCall(dev, '/luna/v1/chat/completions', {
  messages: [{ role: 'user', content: 'over pool' }],
  max_completion_tokens: 100
});
assert.equal(capped.status, 429);
assert.equal((await capped.json()).error.code, 'luna_pool_full');
const decPoolCapped = await lunaCall(dev, '/luna/v1/decisions', {
  input: 'over pool',
  questions: [{ type: 'predicate', name: 'ok', instructions: 'Is ok?' }]
});
assert.equal(decPoolCapped.status, 429);
assert.equal((await decPoolCapped.json()).error.code, 'luna_pool_full');

// 10. After the 7-day cutoff, luna_open is false, luna_passes_open is true, and /luna returns 503 luna_ended without a pass
now = Date.UTC(2027, 0, 5, 0, 0, 1);
db.sqlite.prepare("UPDATE luna_days SET spent = 0, held = 0, chats = 0, glances = 0, decisions = 0").run();
const endedState = await (await pointsPost(dev, '/points/state', {}, 'state')).json();
assert.equal(endedState.luna_open, false);
assert.equal(endedState.luna_passes_open, true);
assert.equal(endedState.luna.tier, 'ended');
const endedCall = await lunaCall(dev, '/luna/v1/models');
assert.equal(endedCall.status, 503);
assert.equal((await endedCall.json()).error.code, 'luna_ended');
const endedDec = await lunaCall(dev, '/luna/v1/decisions', {
  input: 'after cutoff',
  questions: [{ type: 'predicate', name: 'ok', instructions: 'Is ok?' }]
});
assert.equal(endedDec.status, 503);
assert.equal((await endedDec.json()).error.code, 'luna_ended');

// 11. Post-event Luna Day pass: 80 PTS -> 24h pass, deducts 80 PTS, unlocks /luna/v1/chat/completions AND /luna/v1/decisions
const postRedemption = crypto.randomUUID();
const postProof = await dev.sign('POST', '/max/redeem', 'luna_day\n' + postRedemption);
const postRedeemRes = await worker.fetch(new Request('https://capri.test/max/redeem', {
  method: 'POST',
  headers: { 'Content-Type': 'application/json', 'capri-max': '1', 'CF-Connecting-IP': dev.ip },
  body: JSON.stringify({ device: dev.device, pass: 'luna_day', redemption: postRedemption, proof: postProof })
}), env, ctx);
assert.equal(postRedeemRes.status, 200);
const postRedeem = await postRedeemRes.json();
assert.equal(postRedeem.pass, 'luna_day');
assert.equal(postRedeem.balance, 20);
assert.equal(postRedeem.chat_limit, 250);
assert.equal(postRedeem.glance_limit, 150);

upstreamHandler = async () => Response.json({
  choices: [{ message: { role: 'assistant', content: 'hey from luna pass' } }],
  usage: { prompt_tokens: 100, completion_tokens: 20 }
});
const passChat = await lunaCall(dev, '/luna/v1/chat/completions', {
  messages: [{ role: 'user', content: 'hi' }],
  max_completion_tokens: 100
});
assert.equal(passChat.status, 200);
assert.equal(passChat.headers.get('capri-luna-tier'), 'luna_day');
assert.equal(passChat.headers.get('capri-luna-chats-left'), '249');

// 12. Equivalence checks for single-batch /luna/v1/decisions (score levels objects, warm 1-batch D1 spy,
//     replay guard, UTC rollover replay, quota/pool/ended no-op pool.held, post-event valid pass + replay nonce, Server-Timing).
let dbBatchCalls = 0, dbFirstCalls = 0, upstreamBatchCalls = 0, upstreamFirstCalls = 0;
const origPrepare = db.prepare.bind(db);
const origBatch = db.batch.bind(db);
db.prepare = sql => {
  const stmt = origPrepare(sql);
  const origFirst = stmt.first.bind(stmt);
  stmt.first = async () => { dbFirstCalls++; return origFirst(); };
  return stmt;
};
db.batch = async stmts => { dbBatchCalls++; return origBatch(stmts); };

upstreamHandler = async (url, body) => {
  upstreamBatchCalls = dbBatchCalls;
  upstreamFirstCalls = dbFirstCalls;
  assert.equal(url, 'https://api.openai.com/v1/decisions');
  assert.deepEqual(body.questions[0].levels, [
    { label: 'Low', description: 'Low' },
    { label: 'High', description: 'High risk' }
  ]);
  return Response.json({
    model: 'gpt-6-luna',
    answers: [{ type: 'score', name: 'risk', score: 0.1 }],
    usage: { input_tokens: 200, output_tokens: 0 }
  });
};
const passDecBody = {
  input: 'Goal: click Settings',
  questions: [{ type: 'score', name: 'risk', instructions: 'Risk?', levels: ['Low', { label: 'High', description: 'High risk' }] }]
};
const passDecRaw = JSON.stringify(passDecBody);
const passDecProof = await dev.sign('POST', '/luna/v1/decisions', 'luna\n' + sha256Hex(passDecRaw));
const passDecReq = () => new Request('https://capri.test/luna/v1/decisions', {
  method: 'POST',
  headers: {
    'Content-Type': 'application/json',
    'CF-Connecting-IP': dev.ip,
    'capri-device': dev.device,
    'capri-max-time': String(passDecProof.timestamp),
    'capri-max-nonce': passDecProof.nonce,
    'capri-max-signature': passDecProof.signature,
    'capri-bench': '1'
  },
  body: passDecRaw
});
// Warm cache: dev pubkey cached from prior /luna calls -> 0 first(), 1 batch() before upstream, settlement handed to waitUntil!
const pendingBeforePassDec = pending.length;
const passDecRes = await worker.fetch(passDecReq(), env, ctx);
assert.equal(passDecRes.status, 200);
assert.equal(upstreamFirstCalls, 0, 'Warm decision call must hit isolate pubkey cache (0 D1 first() reads before upstream)');
assert.equal(upstreamBatchCalls, 1, 'Decision call must execute exactly 1 D1 batch() before upstream');
assert.equal(dbFirstCalls, 0, 'Warm decision call must hit isolate pubkey cache (0 D1 first() reads)');
assert.equal(dbBatchCalls, 2, 'Decision call must use 1 reservation batch() + 1 unawaited waitUntil settlement batch()');
assert.equal(pending.length - pendingBeforePassDec, 1, 'Settlement batch must be handed to ctx.waitUntil');
assert.ok(passDecRes.headers.get('Server-Timing')?.includes('key;dur='));
await settle();
assert.equal(passDecRes.headers.get('capri-luna-tier'), 'luna_day');
assert.equal(passDecRes.headers.get('capri-luna-decisions-left'), '999');

// Replay nonce after cutoff WITH valid active pass -> 401 bad_proof replay, 0 change to decisions or pool.held!
const decBeforeReplay = db.sqlite.prepare('SELECT decisions FROM luna_days WHERE device = ?').get(dev.device).decisions;
const heldBeforeReplay = db.sqlite.prepare("SELECT held FROM luna_days WHERE device = 'pool'").get().held;
const replayRes = await worker.fetch(passDecReq(), env, ctx);
assert.equal(replayRes.status, 401);
const replayJson = await replayRes.json();
assert.equal(replayJson.error.code, 'bad_proof');
assert.equal(replayJson.error.reason, 'replay');
assert.equal(typeof replayJson.error.server_time, 'number');
await settle();
assert.equal(db.sqlite.prepare('SELECT decisions FROM luna_days WHERE device = ?').get(dev.device).decisions, decBeforeReplay);
assert.equal(db.sqlite.prepare("SELECT held FROM luna_days WHERE device = 'pool'").get().held, heldBeforeReplay);

// Device cap exhausted -> 429 luna_decisions_used with pool.held untouched (changes() reset check)
db.sqlite.prepare('UPDATE luna_days SET decisions = 1000 WHERE day = ? AND device = ?').run('2027-01-05', dev.device);
const capHeldBefore = db.sqlite.prepare("SELECT held FROM luna_days WHERE device = 'pool'").get().held;
const capRes = await lunaCall(dev, '/luna/v1/decisions', { input: 'over cap', questions: [{ type: 'predicate', name: 'ok', instructions: 'ok?' }] });
assert.equal(capRes.status, 429);
assert.equal((await capRes.json()).error.code, 'luna_decisions_used');
assert.equal(db.sqlite.prepare("SELECT held FROM luna_days WHERE device = 'pool'").get().held, capHeldBefore);

// Pool full -> 429 luna_pool_full with decisions & held untouched
db.sqlite.prepare('UPDATE luna_days SET decisions = 1 WHERE day = ? AND device = ?').run('2027-01-05', dev.device);
db.sqlite.prepare("UPDATE luna_days SET spent = 28000000 WHERE day = '2027-01-05' AND device = 'pool'").run();
const fullRes = await lunaCall(dev, '/luna/v1/decisions', { input: 'pool full', questions: [{ type: 'predicate', name: 'ok', instructions: 'ok?' }] });
assert.equal(fullRes.status, 429);
assert.equal((await fullRes.json()).error.code, 'luna_pool_full');
assert.equal(db.sqlite.prepare('SELECT decisions FROM luna_days WHERE device = ?').get(dev.device).decisions, 1);
assert.equal(db.sqlite.prepare("SELECT held FROM luna_days WHERE device = 'pool'").get().held, capHeldBefore);

// Restore mocks
db.prepare = origPrepare;
db.batch = origBatch;

// Post-cutoff ended without pass must NOT increment pool.held or decisions
const dev2 = await makeDevice('198.51.100.11');
db.sqlite.prepare("UPDATE luna_days SET spent = 0, held = 0 WHERE day = '2027-01-05' AND device = 'pool'").run();
const endedNoPass = await lunaCall(dev2, '/luna/v1/decisions', { input: 'no pass', questions: [{ type: 'predicate', name: 'ok', instructions: 'ok?' }] });
assert.equal(endedNoPass.status, 503);
assert.equal((await endedNoPass.json()).error.code, 'luna_ended');
assert.equal(db.sqlite.prepare("SELECT held FROM luna_days WHERE day = '2027-01-05' AND device = 'pool'").get().held, 0);

// Rollover day replay with same nonce (day row INSERT OR IGNORE = 1 followed by max_proofs conflict = 0)
now = Date.UTC(2027, 0, 5, 23, 59, 55);
const rolloverProof = await dev.sign('POST', '/luna/v1/decisions', 'luna\n' + sha256Hex(passDecRaw));
const rolloverReq = () => new Request('https://capri.test/luna/v1/decisions', {
  method: 'POST',
  headers: {
    'Content-Type': 'application/json',
    'CF-Connecting-IP': dev.ip,
    'capri-device': dev.device,
    'capri-max-time': String(rolloverProof.timestamp),
    'capri-max-nonce': rolloverProof.nonce,
    'capri-max-signature': rolloverProof.signature
  },
  body: passDecRaw
});
const rolloverFirst = await worker.fetch(rolloverReq(), env, ctx);
assert.equal(rolloverFirst.status, 200);
await settle();
now = Date.UTC(2027, 0, 6, 0, 0, 5);
const rolloverReplay = await worker.fetch(rolloverReq(), env, ctx);
assert.equal(rolloverReplay.status, 401);
assert.equal((await rolloverReplay.json()).error.reason, 'replay');
await settle();

// 13. Post-cutoff Claude Max pass grants /luna/v1/decisions ONLY (never /luna/v1/chat/completions),
//     respects revoke/expiry, stays 1-batch D1, and luna_passes takes priority when both are active.
now = Date.UTC(2027, 0, 5, 1, 0, 0);
db.sqlite.prepare("UPDATE luna_days SET spent = 0, held = 0 WHERE day = '2027-01-05' AND device = 'pool'").run();
const devMax = await makeDevice('198.51.100.12');
const maxRedemption = crypto.randomUUID();
db.sqlite.prepare(`INSERT INTO codes (hash, name, budget, spent, created, expires, off, kind, share, device, day, address, network, redemption, request_limit)
  VALUES (?, 'max-test', 1000, 0, ?, ?, 0, 'max', 'giveaway', ?, '2027-01-05', '198.51.100.12', '198.51.100.0/24', ?, 150)`)
  .run(sha256Hex('capri-max-test-code'), now - 60000, now + 3600000, devMax.device, maxRedemption);

upstreamHandler = async url => {
  assert.equal(url, 'https://api.openai.com/v1/decisions');
  return Response.json({
    model: 'gpt-6-luna',
    answers: [{ type: 'predicate', name: 'ok', probability: 0.95 }],
    usage: { input_tokens: 120, output_tokens: 0 }
  });
};
// Warm devMax pubkey cache first with a chat attempt (which MUST still be blocked with 503 luna_ended!).
const maxChatBlocked = await lunaCall(devMax, '/luna/v1/chat/completions', {
  messages: [{ role: 'user', content: 'try free chat on max pass' }],
  max_completion_tokens: 64
});
assert.equal(maxChatBlocked.status, 503);
assert.equal((await maxChatBlocked.json()).error.code, 'luna_ended');

let maxBatchCalls = 0, maxFirstCalls = 0, maxUpstreamBatchCalls = 0, maxUpstreamFirstCalls = 0;
upstreamHandler = async url => {
  maxUpstreamBatchCalls = maxBatchCalls;
  maxUpstreamFirstCalls = maxFirstCalls;
  assert.equal(url, 'https://api.openai.com/v1/decisions');
  return Response.json({
    model: 'gpt-6-luna',
    answers: [{ type: 'predicate', name: 'ok', probability: 0.95 }],
    usage: { input_tokens: 120, output_tokens: 0 }
  });
};
const origPrepMax = db.prepare.bind(db);
const origBatchMax = db.batch.bind(db);
db.prepare = sql => {
  const stmt = origPrepMax(sql);
  const origFirst = stmt.first.bind(stmt);
  stmt.first = async () => { maxFirstCalls++; return origFirst(); };
  return stmt;
};
db.batch = async stmts => { maxBatchCalls++; return origBatchMax(stmts); };

const maxDecBody = { input: 'Goal: open Settings', questions: [{ type: 'predicate', name: 'ok', instructions: 'ok?' }] };
const maxDecRaw = JSON.stringify(maxDecBody);
const maxDecProof = await devMax.sign('POST', '/luna/v1/decisions', 'luna\n' + sha256Hex(maxDecRaw));
const maxDecReq = () => new Request('https://capri.test/luna/v1/decisions', {
  method: 'POST',
  headers: {
    'Content-Type': 'application/json',
    'CF-Connecting-IP': devMax.ip,
    'capri-device': devMax.device,
    'capri-max-time': String(maxDecProof.timestamp),
    'capri-max-nonce': maxDecProof.nonce,
    'capri-max-signature': maxDecProof.signature
  },
  body: maxDecRaw
});
const pendingBeforeMaxDec = pending.length;
const maxDecRes = await worker.fetch(maxDecReq(), env, ctx);
assert.equal(maxDecRes.status, 200);
assert.equal(maxUpstreamFirstCalls, 0, 'Warm Claude Max decision call must hit isolate pubkey cache before upstream');
assert.equal(maxUpstreamBatchCalls, 1, 'Claude Max decision call must execute exactly 1 D1 batch() before upstream');
assert.equal(maxFirstCalls, 0, 'Warm Claude Max decision call must hit isolate pubkey cache');
assert.equal(maxBatchCalls, 2, 'Claude Max decision call must use 1 reservation batch() + 1 unawaited waitUntil settlement batch()');
assert.equal(pending.length - pendingBeforeMaxDec, 1, 'Claude Max settlement batch must be handed to ctx.waitUntil');
assert.equal(maxDecRes.headers.get('capri-luna-tier'), 'max');
assert.equal(maxDecRes.headers.get('capri-luna-decisions-left'), '999');
assert.equal(maxDecRes.headers.get('capri-luna-chats-max'), '0');
assert.equal(maxDecRes.headers.get('capri-luna-glances-max'), '0');
await settle();

// Replay nonce on Claude Max pass -> 401 bad_proof replay, 0 change to decisions or pool.held
const maxDecBeforeReplay = db.sqlite.prepare("SELECT decisions FROM luna_days WHERE day = '2027-01-05' AND device = ?").get(devMax.device).decisions;
const maxHeldBeforeReplay = db.sqlite.prepare("SELECT held FROM luna_days WHERE day = '2027-01-05' AND device = 'pool'").get().held;
const maxReplay = await worker.fetch(maxDecReq(), env, ctx);
assert.equal(maxReplay.status, 401);
assert.equal((await maxReplay.json()).error.reason, 'replay');
await settle();
assert.equal(db.sqlite.prepare("SELECT decisions FROM luna_days WHERE day = '2027-01-05' AND device = ?").get(devMax.device).decisions, maxDecBeforeReplay);
assert.equal(db.sqlite.prepare("SELECT held FROM luna_days WHERE day = '2027-01-05' AND device = 'pool'").get().held, maxHeldBeforeReplay);

db.prepare = origPrepMax;
db.batch = origBatchMax;

// Revoked Claude Max pass -> 503 luna_ended, pool.held untouched
db.sqlite.prepare("UPDATE codes SET off = 1 WHERE device = ?").run(devMax.device);
const maxRevoked = await lunaCall(devMax, '/luna/v1/decisions', maxDecBody);
assert.equal(maxRevoked.status, 503);
assert.equal((await maxRevoked.json()).error.code, 'luna_ended');
assert.equal(db.sqlite.prepare("SELECT held FROM luna_days WHERE day = '2027-01-05' AND device = 'pool'").get().held, maxHeldBeforeReplay);

// Expired Claude Max pass -> 503 luna_ended, pool.held untouched
db.sqlite.prepare("UPDATE codes SET off = 0, expires = ? WHERE device = ?").run(now - 1, devMax.device);
const maxExpired = await lunaCall(devMax, '/luna/v1/decisions', maxDecBody);
assert.equal(maxExpired.status, 503);
assert.equal((await maxExpired.json()).error.code, 'luna_ended');
assert.equal(db.sqlite.prepare("SELECT held FROM luna_days WHERE day = '2027-01-05' AND device = 'pool'").get().held, maxHeldBeforeReplay);

// Both active (luna_day pass + Claude Max pass with longer expiry) -> prefers luna_day on decisions AND allows chat
db.sqlite.prepare(`INSERT INTO codes (hash, name, budget, spent, created, expires, off, kind, share, device, day, address, network, redemption, request_limit)
  VALUES (?, 'max-both', 1000, 0, ?, ?, 0, 'max', 'giveaway', ?, '2027-01-05', '198.51.100.10', '198.51.100.0/24', ?, 150)`)
  .run(sha256Hex('capri-max-both-code'), now - 60000, now + 86400000 * 10, dev.device, crypto.randomUUID());
db.sqlite.prepare("UPDATE luna_days SET chats = 0, decisions = 0 WHERE day = '2027-01-05' AND device = ?").run(dev.device);
const bothDec = await lunaCall(dev, '/luna/v1/decisions', maxDecBody);
assert.equal(bothDec.status, 200);
assert.equal(bothDec.headers.get('capri-luna-tier'), 'luna_day');
await settle();
upstreamHandler = async () => Response.json({
  choices: [{ message: { role: 'assistant', content: 'still works on luna pass' } }],
  usage: { prompt_tokens: 50, completion_tokens: 10 }
});
const bothChat = await lunaCall(dev, '/luna/v1/chat/completions', {
  messages: [{ role: 'user', content: 'hi' }],
  max_completion_tokens: 64
});
assert.equal(bothChat.status, 200);
assert.equal(bothChat.headers.get('capri-luna-tier'), 'luna_day');
await settle();

console.log('PASS GPT-6 Luna 7-day free event + post-event 80/290 PTS passes (250/150/1000 decisions, 30s watch, $28/day cap, Jan 5 cutoff) + Claude Max decisions-only pass + 1-batch D1 equivalence + Join The Guild Discord (+100 PTS)');
