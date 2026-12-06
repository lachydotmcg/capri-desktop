import assert from 'node:assert/strict';
import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { DatabaseSync } from 'node:sqlite';
import { fileURLToPath, pathToFileURL } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const room = mkdtempSync(join(here, 'shared-'));
const sdk = join(room, 'node_modules', '@anthropic-ai', 'sdk');
mkdirSync(sdk, { recursive: true });
writeFileSync(join(sdk, 'package.json'), JSON.stringify({ name: '@anthropic-ai/sdk', type: 'module', main: 'index.js' }));
writeFileSync(join(sdk, 'index.js'), 'export default class Anthropic {}');
writeFileSync(join(room, 'package.json'), JSON.stringify({ type: 'module' }));
writeFileSync(join(room, 'index.js'), readFileSync(join(here, 'src', 'index.js'), 'utf8') + '\nexport { sharedGuess, sharedWho };\n');
const { default: worker, sharedGuess, sharedWho } = await import(pathToFileURL(join(room, 'index.js')).href);
process.on('exit', () => rmSync(room, { recursive: true, force: true }));

class Database {
  sqlite = new DatabaseSync(':memory:');
  constructor() {
    for (const file of ['0007_codes.sql', '0012_code_kinds.sql', '0015_max_passes.sql', '0016_points_ledger.sql', '0016_shared_code.sql']) this.sqlite.exec(readFileSync(join(here, 'migrations', file), 'utf8'));
  }
  row(id) { return { ...this.sqlite.prepare('SELECT * FROM codes WHERE id = ?').get(id) }; }
  people(id) { return this.sqlite.prepare('SELECT * FROM code_people WHERE code = ? ORDER BY day, who').all(id).map(row => ({ ...row })); }
  get flights() { return this.sqlite.prepare('SELECT * FROM code_flights').all().map(row => ({ ...row })); }
  set(id, fields) { this.sqlite.prepare('UPDATE codes SET ' + Object.keys(fields).map(name => name + ' = ?').join(', ') + ' WHERE id = ?').run(...Object.values(fields), id); }
  prepare(sql) {
    const db = this;
    let values = [];
    const execute = method => {
      const query = db.sqlite.prepare(sql);
      if (method === 'first') return query.get(...values) ?? null;
      if (method === 'all') return { results: query.all(...values) };
      return { meta: { changes: Number(query.run(...values).changes) } };
    };
    return {
      bind(...sent) { values = sent; return this; },
      async first() { return execute('first'); },
      async all() { return execute('all'); },
      async run() { return execute('run'); },
      execute() { return execute(sql.startsWith('SELECT ') ? 'all' : 'run'); }
    };
  }
  async batch(statements) {
    this.sqlite.exec('BEGIN');
    try {
      const results = statements.map(statement => statement.execute());
      this.sqlite.exec('COMMIT');
      return results;
    } catch (error) { this.sqlite.exec('ROLLBACK'); throw error; }
  }
}

const env = { DB: new Database(), SALT: 'local-salt', CODES_SECRET: 'local-admin-secret', ANTHROPIC_API_KEY: 'local-upstream-key', CODES_KEY_STAFF: 'local-staff-key', CODES_KEY_GIVEAWAY: 'local-giveaway-key' };
const pending = [];
const ctx = { waitUntil(promise) { pending.push(promise); } };
const settle = async () => { await Promise.all(pending.splice(0)); };
const originalFetch = globalThis.fetch;
const originalLog = console.log;
const originalNow = Date.now;
let now = Date.UTC(2026, 11, 5, 6, 0, 0);
Date.now = () => now;
const day = 86400000;
const keys = [];
let upstream = async () => Response.json({ usage: { input_tokens: 2000, output_tokens: 300 }, content: [] });
globalThis.fetch = async (url, options) => {
  assert.equal(url, 'https://api.anthropic.com/v1/messages');
  keys.push(options.headers.get('x-api-key'));
  return upstream();
};
console.log = () => {};
const admin = { Authorization: 'Bearer ' + env.CODES_SECRET };
const call = (path, method, body, headers = {}) => worker.fetch(new Request('https://local.test' + path, { method, headers: { ...(body === undefined ? {} : { 'Content-Type': 'application/json' }), ...headers }, ...(body === undefined ? {} : { body: JSON.stringify(body) }) }), env, ctx);
let code;
const brain = (address = '203.0.113.7', body = { messages: [{ role: 'user', content: 'hi' }], max_tokens: 16000 }) => call('/brain/v1/messages', 'POST', body, { 'x-api-key': code, 'CF-Connecting-IP': address });
const failure = async (response, status, message) => {
  assert.equal(response.status, status);
  assert.equal((await response.json()).error.message, message);
  return response;
};

try {
  assert.equal(sharedWho('203.0.113.7'), '203.0.113.7');
  assert.equal(sharedWho('2001:db8:aa:bb:1:2:3:4'), '2001:db8:aa:bb::/64');
  assert.equal(sharedWho('2001:DB8::1'), '2001:db8:0:0::/64');
  assert.equal(sharedWho('2001:db8:0:0:9::1'), sharedWho('2001:db8::7'));
  const small = { messages: [{ role: 'user', content: 'hi' }], max_tokens: 16000 };
  assert.ok(sharedGuess(small, JSON.stringify(small)) < 20000);
  const picture = { messages: [{ role: 'user', content: [{ type: 'image', source: { type: 'base64', media_type: 'image/png', data: 'A'.repeat(2000000) } }] }], max_tokens: 4000 };
  assert.equal(sharedGuess(picture, JSON.stringify(picture)), Math.ceil(0.10 * (Math.ceil((JSON.stringify(picture).length - 2000000) / 2) + 5000) * 2 + 0.50 * 4000));

  let response = await call('/codes', 'POST', { name: 'Everyone', kind: 'shared', dollars: 30 }, admin);
  assert.equal(response.status, 400);
  assert.match((await response.json()).error, /needs days/);
  response = await call('/codes', 'POST', { name: 'Everyone', kind: 'shared', dollars: 30, days: 3, tag: 'FREE' }, admin);
  assert.equal(response.status, 200);
  const made = await response.json();
  assert.equal(made.kind, 'shared');
  assert.equal(made.dollars, 30);
  assert.equal(made.expires, now + 3 * day);
  code = made.named;
  assert.match(code, /^CAPRI-FREE(-[0-9A-HJKMNP-TV-Z]{4}){4}$/);

  response = await brain();
  assert.equal(response.status, 200);
  assert.equal(response.headers.get('capri-code-left'), '30.00');
  await settle();
  const cost = Math.ceil(0.10 * 2000 + 0.50 * 300);
  let row = env.DB.row(made.id);
  assert.equal(row.spent, cost);
  assert.equal(row.pool_spent, cost);
  assert.equal(row.requests, 1);
  assert.deepEqual(env.DB.people(made.id).map(person => [person.day, person.spent, person.requests]), [[0, cost, 1]]);
  assert.equal(env.DB.flights.length, 0);
  assert.equal(keys.at(-1), 'local-giveaway-key');

  env.DB.set(made.id, { pool_spent: 30000000 - 5000 });
  response = await failure(await brain('198.51.100.20'), 429, 'This Capri code is used up for today. It refills in about 24 hours.');
  assert.equal(response.headers.get('retry-after'), String(day / 1000));
  assert.equal(response.headers.get('capri-code-left'), '0.01');

  now += day;
  response = await brain('198.51.100.20');
  assert.equal(response.status, 200);
  assert.equal(response.headers.get('capri-code-left'), '30.00');
  await settle();
  row = env.DB.row(made.id);
  assert.equal(row.pool_day, 1);
  assert.equal(row.pool_spent, cost);
  assert.equal(row.spent, 2 * cost);

  const list = await (await call('/codes', 'GET', undefined, admin)).json();
  const listed = list.codes.find(entry => entry.id === made.id);
  assert.equal(listed.today, cost / 1000000);
  assert.equal(listed.left, (30000000 - cost) / 1000000);

  const db = env.DB.sqlite;
  const who = db.prepare('SELECT who FROM code_people WHERE code = ? AND day = 1').get(made.id).who;
  db.prepare('UPDATE code_people SET spent = ? WHERE code = ? AND day = 1 AND who = ?').run(500000 - 1000, made.id, who);
  response = await failure(await brain('198.51.100.20'), 429, "You've used your share of this Capri code for today. It refills in about 24 hours.");
  assert.ok(Number(response.headers.get('retry-after')) > 0);
  assert.equal((await brain('198.51.100.21')).status, 200);
  await settle();

  const gates = [];
  upstream = () => new Promise(resolve => gates.push(() => resolve(Response.json({ usage: { input_tokens: 10, output_tokens: 10 }, content: [] }))));
  const waiting = [brain('192.0.2.50'), brain('192.0.2.50'), brain('192.0.2.50')];
  while (gates.length < 3) await new Promise(resolve => setTimeout(resolve, 5));
  await failure(await brain('192.0.2.50'), 429, 'That Capri code is busy. Try again in a moment.');
  const other = brain('192.0.2.51');
  while (gates.length < 4) await new Promise(resolve => setTimeout(resolve, 5));
  for (const open of gates) open();
  for (const response of [...await Promise.all(waiting), await other]) assert.equal(response.status, 200);
  await settle();
  assert.equal(env.DB.flights.length, 0);
  upstream = async () => Response.json({ usage: { input_tokens: 2000, output_tokens: 300 }, content: [] });

  now += day;
  env.DB.set(made.id, { pool_spent: 30000000 });
  assert.equal((await brain('192.0.2.60')).status, 200);
  await settle();
  assert.equal(env.DB.row(made.id).pool_day, 2);
  assert.equal(env.DB.row(made.id).pool_spent, cost);
  env.DB.set(made.id, { pool_spent: 30000000 - 5000 });
  await failure(await brain('192.0.2.60'), 403, 'That Capri code has used up its budget.');

  now = made.expires;
  await failure(await brain('192.0.2.61'), 403, 'That Capri code has expired.');

  const total = env.DB.row(made.id);
  assert.ok(total.spent <= 3 * 30000000);
  assert.ok(env.DB.people(made.id).every(person => person.day >= 0));
} finally {
  globalThis.fetch = originalFetch;
  console.log = originalLog;
  Date.now = originalNow;
  env.DB.sqlite.close();
}

console.log('PASS shared code: a dollar limit per 24-hour day, refills, last-day end, a share per address, busy limits, small holds, expiry and spend accounting');
