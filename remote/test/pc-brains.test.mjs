// SETTINGS on a paired PC (site/remote/native.js, PROTOCOL.md section 8.1) in a real browser: headless Chrome pairs the
// phone page with a stand-in PC (lib/fakes.mjs) through the relay under wrangler dev, then picks her brain and sends a
// key. The stand-in checks what arrives; the page must show the PC's words and keep nothing of the key. Then SETTINGS must
// fit every iPhone, in Safari and from the home screen (lib/fit.mjs). Ports 8792 and 8794, and a free one for the relay.
// Skipped where Chrome isn't installed. CAPRI_PHONE_SHOTS=<folder> saves screenshots.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { mkdirSync } from 'node:fs';
import { join } from 'node:path';
import { chromePath, launch } from './lib/cdp.mjs';
import { GOOD, startProvider } from './lib/fake-provider.mjs';
import { FakePc, FakePhone } from './lib/fakes.mjs';
import { HOME_SCREEN, IPHONES, SAFARI, misfitsOf, scrollSheet, setPhone } from './lib/fit.mjs';
import * as R from './lib/capri-remote.mjs';
import { startRelay } from './lib/relay-dev.mjs';
import { startLocalRelay } from './lib/local-relay.mjs';
import { earlyAccess, startSite } from './lib/site.mjs';

const SITE_PORT = 8792, PROVIDER_PORT = 8793, CHROME_PORT = 8794;
const SHOTS = process.env.CAPRI_PHONE_SHOTS || '';
const KEY = 'sk-ant-test-pc-key-000000000000000';
const FREE_KEY = 'nvapi-test-pc-key-000000000000000';
const WRONG = 'sk-ant-test-pc-wrong-0000000000000';

const openRelay = async () => {
  try { return await startRelay(); }
  catch (error) {
    if (/wrangler is not installed/.test(error?.message)) return await startLocalRelay();
    throw error;
  }
};

test('SETTINGS on a paired PC: her brain picked from the phone, and a key that goes to the PC only', { skip: !chromePath() && 'Chrome is not installed', timeout: 180000 }, async () => {
  const relay = await openRelay();
  const site = await startSite(SITE_PORT);
  const pc = new FakePc(relay);
  let page = null;
  try {
    await pc.connect();
    const qr = await pc.showCode();
    page = await launch({ port: CHROME_PORT });
    const click = selector => page.run(`(() => { const node = document.querySelector(${JSON.stringify(selector)}); if (!node) throw new Error('no ${selector}'); node.click(); return true; })()`);
    const type = (selector, text) => page.run(`(() => { const node = document.querySelector(${JSON.stringify(selector)}); node.value = ${JSON.stringify(text)}; node.dispatchEvent(new Event('input', { bubbles: true })); return true; })()`);
    const text = selector => page.run(`(document.querySelector(${JSON.stringify(selector)}) || {}).textContent || ''`);
    const shot = async name => { if (SHOTS) { mkdirSync(SHOTS, { recursive: true }); await page.shot(join(SHOTS, name + '.png')); } };
    // The next message of a type from the phone, past the relay's notices and anything else it sends.
    const next = async wanted => {
      for (;;) {
        const item = await pc.conn.next(10000);
        if (item.text) continue;
        const { device: id, envelope } = R.splitPcFrame(item.data);
        const message = await pc.devices.get(id).session.open(envelope);
        if (message.type === wanted) return { message };
      }
    };
    await page.send('Page.addScriptToEvaluateOnNewDocument', { source: earlyAccess() });
    await page.go(`http://127.0.0.1:${SITE_PORT}/?relay=${relay.ws}${qr.slice(qr.indexOf('#'))}`);
    const device = await pc.allow(await pc.pairRequest());
    await pc.conn.json('joined', 10000);
    await pc.acceptHello(['chat', 'brains']);
    await page.until(`document.querySelector('#app').dataset.link === 'connected'`, 'the paired PC');
    assert.equal(await text('#native-mode'), 'Your PC');

    // SETTINGS asks the PC for her brains and shows the rung in use.
    await click('#f-settings');
    await next('brain.get');
    const none = [{ id: 'normal', key: false }, { id: 'medium', key: false }, { id: 'max', key: false }];
    await pc.send(device.id, { type: 'brain.state', use: 'normal', name: 'Built-in · qwen3-4b', note: 'Running on this PC', brains: none });
    await page.until(`!document.querySelector('.native-brains').hidden`, 'her brains in SETTINGS');
    assert.equal(await page.run(`document.querySelector('.native-rung[aria-pressed="true"]').dataset.brain`), 'normal');
    assert.equal(await text('.native-now'), 'Now: Built-in · qwen3-4b. Running on this PC');
    assert.equal(await page.run(`document.querySelector('#pc-key').closest('div').hidden`), true);

    // Tapping MAX INTELLIGENCE picks it on the PC, and its key box shows.
    await click('.native-rung[data-brain="max"]');
    assert.equal((await next('brain.use')).message.brain, 'max');
    await pc.send(device.id, { type: 'brain.state', use: 'max', name: 'No brain yet', note: 'Paste a brain API key', brains: none });
    await page.until(`!document.querySelector('#pc-key').closest('div').hidden`, 'the key box for MAX');
    assert.equal(await text('label[for="pc-key"]'), 'Key for MAX INTELLIGENCE');

    // A key goes to the PC, end to end; the page shows the PC's notes and keeps nothing of it.
    await type('#pc-key', KEY);
    await click('.native-send');
    const sent = (await next('brain.key')).message;
    assert.equal(sent.brain, 'max');
    assert.equal(sent.key, KEY);
    assert.match(sent.id, /^[A-Za-z0-9_-]{1,64}$/);
    await pc.send(device.id, { type: 'brain.note', re: sent.id, state: 'checking', text: 'Checking key...' });
    await page.until(`document.querySelector('.native-brains .card-note').textContent === 'Checking key...'`, 'the checking note');
    await pc.send(device.id, { type: 'brain.note', re: sent.id, state: 'saved', text: 'Key saved. She uses it now.' });
    await pc.send(device.id, { type: 'brain.state', use: 'max', name: 'Claude · claude-haiku-5-5', note: 'Using your Anthropic key', brains: [{ id: 'normal', key: false }, { id: 'medium', key: false }, { id: 'max', key: true }] });
    await page.until(`document.querySelector('.native-brains .card-note').textContent === 'Key saved. She uses it now.' && !document.querySelector('.native-rung[data-brain="max"] .native-saved').hidden`, 'the saved key');
    assert.equal(await page.run(`document.querySelector('#pc-key').value`), '');
    assert.equal(await text('.native-now'), 'Now: Claude · claude-haiku-5-5. Using your Anthropic key');
    await shot('pc-brains');
    const kept = await page.run(`JSON.stringify(Object.assign({}, localStorage))`);
    assert.ok(!kept.includes(KEY), 'the key stayed on the phone');

    // A key the PC turns down: its words, and the key box stays for another try.
    await type('#pc-key', WRONG);
    await click('.native-send');
    const wrong = (await next('brain.key')).message;
    await pc.send(device.id, { type: 'brain.note', re: wrong.id, state: 'failed', text: 'Still using your Anthropic key. Anthropic rejected the key for my brain.' });
    await page.until(`document.querySelector('.native-brains .card-note').textContent.startsWith('Still using your Anthropic key.')`, 'the failed note');
    assert.equal(await page.run(`document.querySelector('#pc-key').closest('.field').classList.contains('bad')`), true);
    assert.equal(await page.run(`document.querySelector('#pc-key').value`), WRONG);

    // SETTINGS at its longest (MAX's key box, a note, In use, the home screen part) fits every iPhone from the SE to the Pro
    // Max, in Safari and as a home screen app under the notch and the home bar: nothing past the right edge, and the frame
    // holds all of it, scrolling inside. A long model name wraps instead of pushing the page wide.
    await pc.send(device.id, { type: 'brain.state', use: 'max', name: 'OpenRouter · nvidia/llama-3.1-nemotron-ultra-253b-v1:free', note: 'Using your OpenRouter key', brains: [{ id: 'normal', key: false }, { id: 'medium', key: true }, { id: 'max', key: true }] });
    await page.until(`document.querySelector('.native-now').textContent.includes('nemotron')`, 'the long brain name');
    for (const mode of [SAFARI, HOME_SCREEN]) {
      for (const size of IPHONES) {
        await setPhone(page, size, mode);
        assert.deepEqual(await misfitsOf(page, '#brain'), [], `SETTINGS at ${size.join('x')} (${mode.name})`);
        await scrollSheet(page, '#brain', false);
        await shot(`settings-${mode.name}-${size.join('x')}`);
        await scrollSheet(page, '#brain', true);
        await shot(`settings-${mode.name}-${size.join('x')}-end`);
      }
    }

    const tierCount = () => page.run(`[...document.querySelectorAll('.native-rung')].filter(n => !n.hidden).length`);
    const pcText = () => page.run(`document.querySelector('.native-pc-card').textContent`);
    const cases = [
      { state: { use: 'normal', provider: 'local', model: 'qwen3-4b', name: 'qwen3-4b', note: 'Local model · Ollama' }, kind: 'Local', provider: 'Local', model: 'qwen3-4b' },
      { state: { use: 'medium', provider: 'nvidia', model: 'meta/llama-3.3-70b-instruct', name: 'NVIDIA · meta/llama-3.3-70b-instruct', note: 'Key saved. She uses it now.' }, kind: 'Free', provider: 'NVIDIA', model: 'meta/llama-3.3-70b-instruct' },
      { state: { use: 'medium', provider: 'google', model: 'gemini-2.5-flash', name: 'Gemini · gemini-2.5-flash', note: 'Key saved. She uses it now.' }, kind: 'Free', provider: 'Google AI Studio', model: 'gemini-2.5-flash' },
      { state: { use: 'max', provider: 'google', model: 'gemini-2.5-pro', name: 'Gemini · gemini-2.5-pro', note: 'Key saved. She uses it now.' }, kind: 'Paid', provider: 'Google AI Studio', model: 'gemini-2.5-pro' },
      { state: { use: 'medium', provider: 'openrouter', model: 'vendor/model:free', name: 'OpenRouter · vendor/model:free', note: 'Key saved. She uses it now.' }, kind: 'Free', provider: 'OpenRouter', model: 'vendor/model:free' },
      { state: { use: 'max', provider: 'openrouter', model: 'vendor/model', name: 'OpenRouter · vendor/model', note: 'Key saved. She uses it now.' }, kind: 'Paid', provider: 'OpenRouter', model: 'vendor/model' },
      { state: { use: 'max', provider: 'openai', model: 'gpt-5', name: 'ChatGPT · gpt-5', note: 'Key saved. She uses it now.' }, kind: 'Paid', provider: 'OpenAI', model: 'gpt-5' },
      { state: { use: 'max', provider: 'anthropic', model: 'claude-haiku-5-5', name: 'Claude · claude-haiku-5-5', note: 'Key saved. She uses it now.' }, kind: 'Paid', provider: 'Anthropic', model: 'claude-haiku-5-5' },
      { state: { use: 'max', provider: 'deepseek', model: 'deepseek-chat', name: 'DeepSeek · deepseek-chat', note: 'Key saved. She uses it now.' }, kind: 'Paid', provider: 'DeepSeek', model: 'deepseek-chat' },
      { state: { use: 'max', provider: 'xai', model: 'grok-4', name: 'Grok · grok-4', note: 'Key saved. She uses it now.' }, kind: 'Paid', provider: 'xAI', model: 'grok-4' },
      { state: { use: 'max', provider: 'opencode', model: 'deepseek-v4.1-flash', name: 'OpenCode Go · deepseek-v4.1-flash', note: 'Using your OpenCode Go key' }, kind: 'Paid', provider: 'OpenCode Go', model: 'deepseek-v4.1-flash' },
      { state: { use: 'normal', provider: 'chatgpt-plan', model: 'gpt-5.4', name: 'gpt-5.4', note: 'ChatGPT plan · retained account' }, kind: 'Plan', provider: 'ChatGPT plan', model: 'gpt-5.4' },
      { state: { use: 'normal', provider: 'custom:home-gpu', model: 'qwen3-32b', name: 'qwen3-32b', note: 'http://localhost:8080' }, kind: 'Your server', provider: 'Custom provider', model: 'qwen3-32b' },
      { state: { use: 'normal', provider: 'server', model: 'llama-3.1-8b', name: 'llama-3.1-8b', note: 'http://127.0.0.1:8080' }, kind: 'Your server', provider: 'Your server', model: 'llama-3.1-8b' },
      { state: { use: 'normal', provider: 'no-ai', name: 'No AI', note: 'No brain runs, and nothing is sent anywhere.' }, kind: 'No AI', provider: 'No AI', model: '' },
      { state: { use: 'normal', name: 'No AI', note: 'No brain runs, and nothing is sent anywhere.' }, kind: 'No AI', provider: 'No AI', model: '' }
    ];
    for (const item of cases) {
      await pc.send(device.id, { type: 'brain.state', brains: [{ id: 'normal', key: false }, { id: 'medium', key: true }, { id: 'max', key: true }], ...item.state });
      await page.until(`document.querySelector('.native-pc-card') && !document.querySelector('.native-pc-card').hidden && document.querySelector('.native-pc-kind').textContent === ${JSON.stringify(item.kind)} && document.querySelector('.native-pc-provider').textContent === ${JSON.stringify(item.provider)}`, `provider-first card for ${item.provider} (${item.kind})`);
      assert.equal(await tierCount(), 0);
      assert.equal(await text('.native-pc-kind'), item.kind);
      assert.equal(await text('.native-pc-provider'), item.provider);
      if (item.model) assert.equal(await text('.native-pc-model'), item.model);
      const rendered = await pcText();
      assert.ok(!/NORMAL|MEDIUM INTELLIGENCE|MAX INTELLIGENCE/.test(rendered));
      assert.ok(!rendered.includes(KEY) && !rendered.includes(FREE_KEY));
    }

    await click('.native-pc-use[data-brain="normal"]');
    assert.equal((await next('brain.use')).message.brain, 'normal');
    await click('.native-pc-use[data-brain="medium"]');
    assert.equal((await next('brain.use')).message.brain, 'medium');

    await pc.send(device.id, { type: 'brain.state', use: 'normal', provider: 'local', model: 'qwen3-4b', name: 'qwen3-4b', note: 'Local model · Ollama', brains: none });
    await page.until(`document.querySelector('.native-pc-kind').textContent === 'Local'`, 'local state');
    await type('#pc-key', FREE_KEY);
    await click('.native-send');
    const freeSent = (await next('brain.key')).message;
    assert.equal(freeSent.brain, 'medium');
    assert.equal(freeSent.key, FREE_KEY);
    await pc.send(device.id, { type: 'brain.note', re: freeSent.id, state: 'saved', text: 'Key saved. She uses it now.' });
    await pc.send(device.id, { type: 'brain.state', use: 'medium', provider: 'nvidia', model: 'meta/llama-3.3-70b-instruct', name: 'NVIDIA · meta/llama-3.3-70b-instruct', note: 'Key saved. She uses it now.', brains: [{ id: 'normal', key: false }, { id: 'medium', key: true }, { id: 'max', key: false }] });
    await page.until(`document.querySelector('.native-pc-provider').textContent === 'NVIDIA' && document.querySelector('#pc-key').value === ''`, 'nvidia key saved');
    assert.ok(!(await page.run(`JSON.stringify(Object.assign({}, localStorage))`)).includes(FREE_KEY));

    await pc.send(device.id, { type: 'brain.state', use: 'max', provider: 'openrouter', model: 'nvidia/llama-3.1-nemotron-ultra-253b-v1:free', name: 'OpenRouter · nvidia/llama-3.1-nemotron-ultra-253b-v1:free', note: 'Key saved. She uses it now.', brains: [{ id: 'normal', key: false }, { id: 'medium', key: true }, { id: 'max', key: true }] });
    await page.until(`document.querySelector('.native-pc-model').textContent.includes('nemotron')`, 'long provider-first model');
    for (const mode of [SAFARI, HOME_SCREEN]) {
      for (const size of IPHONES) {
        await setPhone(page, size, mode);
        assert.deepEqual(await misfitsOf(page, '#brain'), [], `provider-first SETTINGS at ${size.join('x')} (${mode.name})`);
      }
    }

    await pc.send(device.id, { type: 'brain.state', use: 'normal', name: 'Built-in · qwen3-4b', note: 'Running on this PC', brains: none });
    await page.until(`document.querySelector('.native-pc-card').hidden && !document.querySelector('.native-rung[data-brain="normal"]').hidden`, 'fallback to legacy rungs');
    assert.equal(await tierCount(), 3);
  } finally {
    if (page) await page.close();
    pc.close();
    await site.close();
    await relay.stop();
  }
});

test('PC/phone switching: disconnect offer, passive reconnect, 4409 isolation, and No AI shortcut', { skip: !chromePath() && 'Chrome is not installed', timeout: 180000 }, async () => {
  const relay = await openRelay();
  const provider = await startProvider(PROVIDER_PORT);
  const site = await startSite(SITE_PORT);
  let pc = new FakePc(relay);
  let pc2 = null;
  let otherTab = null;
  let page = null;
  try {
    await pc.connect();
    const qr = await pc.showCode();
    page = await launch({ port: CHROME_PORT });
    const click = selector => page.run(`(() => { const node = document.querySelector(${JSON.stringify(selector)}); if (!node) throw new Error('no ${selector}'); node.click(); return true; })()`);
    const type = (selector, text) => page.run(`(() => { const node = document.querySelector(${JSON.stringify(selector)}); node.value = ${JSON.stringify(text)}; node.dispatchEvent(new Event('input', { bubbles: true })); return true; })()`);
    const text = selector => page.run(`(document.querySelector(${JSON.stringify(selector)}) || {}).textContent || ''`);
    const lastReply = `(() => { const all = [...document.querySelectorAll('.msg.capri.done')]; return all.length ? all[all.length - 1].textContent : ''; })()`;
    const acceptReconnected = async (pcObj, features) => {
      for (;;) {
        const item = await pcObj.conn.next(10000);
        if (item.text && item.data.t === 'joined') break;
      }
      return pcObj.acceptHello(features);
    };
    const nextFrom = async (pcObj, wanted) => {
      for (;;) {
        const item = await pcObj.conn.next(10000);
        if (item.text) continue;
        const { device: id, envelope } = R.splitPcFrame(item.data);
        const dev = pcObj.devices.get(id);
        if (!dev || !dev.session) continue;
        const message = await dev.session.open(envelope);
        if (message.type === wanted) return message;
      }
    };

    await page.send('Page.addScriptToEvaluateOnNewDocument', { source: earlyAccess() });
    await page.go(`http://127.0.0.1:${SITE_PORT}/?relay=${relay.ws}&provider=http://127.0.0.1:${PROVIDER_PORT}${qr.slice(qr.indexOf('#'))}`);
    const device = await pc.allow(await pc.pairRequest());
    await pc.conn.json('joined', 10000);
    await pc.acceptHello(['chat', 'brains', 'chat-seed']);
    await page.until(`document.querySelector('#app').dataset.link === 'connected'`, 'connected to PC');
    assert.equal(await text('#native-mode'), 'Your PC');
    assert.equal(await page.run(`document.querySelector('#banner').hidden`), true);

    // PC goes offline: #banner offers "Use phone" without auto-switching.
    pc.close();
    await page.until(`document.querySelector('#app').dataset.link === 'offline'`, 'PC offline');
    await page.until(`!document.querySelector('#banner').hidden && !document.querySelector('#banner-switch').hidden`, 'Use phone offer');
    assert.equal(await text('#banner-switch'), 'Use phone');
    assert.equal(await page.run(`CapriRemote.info.native`), false);
    for (const mode of [SAFARI, HOME_SCREEN]) {
      for (const size of IPHONES) {
        await setPhone(page, size, mode);
        assert.deepEqual(await misfitsOf(page), [], `offline banner at ${size.join('x')} (${mode.name})`);
      }
    }
    await setPhone(page, [390, 844], SAFARI);

    // No phone brain configured yet: clicking "Use phone" opens SETTINGS on This phone tab.
    await click('#banner-switch');
    await page.until(`!document.querySelector('#brain').hidden`, 'phone settings opened');
    assert.equal(await page.run(`document.querySelector('.native-modes .nbtn:last-child').getAttribute('aria-pressed')`), 'true');
    assert.equal(await page.run(`CapriRemote.info.native`), false);

    // Configure phone brain -> switches to phone mode cleanly.
    await click('#brain .native-own-key');
    await type('#brain-key', GOOD.anthropic);
    await click('.native-row .nbtn.solid');
    await page.until(`CapriRemote.info.native === true && document.querySelector('#native-mode').textContent === 'This phone'`, 'switched to phone');
    assert.equal(await page.run(`document.querySelector('#banner').hidden`), true);

    // Chat on phone works while PC is offline.
    await type('#msg', 'offline pc phone msg');
    await click('#send');
    await page.until(`${lastReply} === 'Capri: Got it: offline pc phone msg'`, 'phone reply');

    // Passive PC reconnect: phone stays active and banner offers "PC back online" + "Use PC".
    pc2 = new FakePc(relay, { room: pc.room, token: pc.token });
    pc2.devices = pc.devices;
    await pc2.connect();
    await pc2.acceptHello(['chat', 'brains', 'chat-seed']);
    await nextFrom(pc2, 'brain.get');
    await page.until(`CapriRemote.info.pcOnline === true && !document.querySelector('#banner').hidden`, 'PC back online banner');
    assert.equal(await page.run(`CapriRemote.info.native`), true, 'never auto-switches');
    assert.equal(await text('#native-mode'), 'This phone');
    assert.equal(await text('#banner-title'), 'PC back online');
    assert.equal(await text('#banner-switch'), 'Use PC');
    for (const mode of [SAFARI, HOME_SCREEN]) {
      for (const size of IPHONES) {
        await setPhone(page, size, mode);
        assert.deepEqual(await misfitsOf(page), [], `reconnect banner at ${size.join('x')} (${mode.name})`);
      }
    }
    await setPhone(page, [390, 844], SAFARI);

    // Duplicate device auth from another tab triggers 4409 on passive pcLink without interrupting phone chat.
    const stored = await page.run(`new Promise(resolve => { const req = indexedDB.open('capri-remote', 1); req.onsuccess = () => { const tx = req.result.transaction('device', 'readonly'); const g = tx.objectStore('device').get('current'); g.onsuccess = () => resolve({ room: g.result.room, device: g.result.device, token: g.result.token }); }; })`);
    otherTab = new FakePhone(relay);
    otherTab.creds = stored;
    await otherTab.connect();
    for (let lefts = 0, joins = 0; lefts < 1 || joins < 1;) {
      const item = await pc2.conn.next(10000);
      if (item.text && item.data.t === 'left') lefts++;
      if (item.text && item.data.t === 'joined') joins++;
    }
    await page.until(`CapriRemote.info.pcReplaced === true && CapriRemote.info.pcOnline === false`, 'passive pcLink 4409 replaced');
    assert.equal(await page.run(`CapriRemote.info.native`), true);
    assert.equal(await page.run(`document.querySelector('#app').dataset.link`), 'connected');
    assert.equal(await page.run(`document.querySelector('#banner').hidden`), true);
    await type('#msg', 'still on phone after 4409');
    await click('#send');
    await page.until(`${lastReply} === 'Capri: Got it: still on phone after 4409'`, 'phone chat uninterrupted after 4409');
    otherTab.close();
    otherTab = null;
    for (;;) {
      const item = await pc2.conn.next(10000);
      if (item.text && item.data.t === 'left') break;
    }

    // Switch back to PC via Settings -> Your PC -> Use your PC (consent modal -> Start fresh),
    // and check No AI banner + shortcut to PC settings.
    await click('#f-settings');
    await page.until(`!document.querySelector('#brain').hidden`, 'SETTINGS');
    await click('.native-modes .nbtn:first-child');
    await click('#brain .native-use-pc');
    await page.until(`!document.querySelector('#switch-consent').hidden`, 'consent modal');
    await click('#switch-fresh');
    await acceptReconnected(pc2, ['chat', 'brains', 'chat-seed']);
    await page.until(`CapriRemote.info.native === false && document.querySelector('#app').dataset.link === 'connected'`, 'reconnected to PC');
    assert.equal(await text('#native-mode'), 'Your PC');

    await pc2.send(device.id, { type: 'brain.state', use: 'normal', provider: 'no-ai', name: 'No AI', note: 'No brain runs.', brains: [{ id: 'normal', key: false }, { id: 'medium', key: false }, { id: 'max', key: false }] });
    await page.until(`!document.querySelector('#banner').hidden && document.querySelector('#banner-title').textContent === 'PC is set to No AI'`, 'No AI banner');
    assert.equal(await text('#banner-switch'), 'Change her brain');
    for (const mode of [SAFARI, HOME_SCREEN]) {
      for (const size of IPHONES) {
        await setPhone(page, size, mode);
        assert.deepEqual(await misfitsOf(page), [], `No AI banner at ${size.join('x')} (${mode.name})`);
      }
    }
    await click('#banner-switch');
    await page.until(`!document.querySelector('#brain').hidden`, 'SETTINGS opened from No AI banner');
    assert.equal(await page.run(`document.querySelector('.native-modes .nbtn:first-child').getAttribute('aria-pressed')`), 'true');
  } finally {
    if (otherTab) otherTab.close();
    if (page) await page.close();
    pc.close();
    if (pc2) pc2.close();
    await site.close();
    await provider.close();
    await relay.stop();
  }
});

test('History consent modal: bounds, preview, confirm chat.seed, decline startChat, cancel, and fallback', { skip: !chromePath() && 'Chrome is not installed', timeout: 180000 }, async () => {
  const relay = await openRelay();
  const provider = await startProvider(PROVIDER_PORT);
  const site = await startSite(SITE_PORT);
  const pc = new FakePc(relay);
  let page = null;
  try {
    await pc.connect();
    const qr = await pc.showCode();
    page = await launch({ port: CHROME_PORT });
    const click = selector => page.run(`(() => { const node = document.querySelector(${JSON.stringify(selector)}); if (!node) throw new Error('no ${selector}'); node.click(); return true; })()`);
    const type = (selector, text) => page.run(`(() => { const node = document.querySelector(${JSON.stringify(selector)}); node.value = ${JSON.stringify(text)}; node.dispatchEvent(new Event('input', { bubbles: true })); return true; })()`);
    const text = selector => page.run(`(document.querySelector(${JSON.stringify(selector)}) || {}).textContent || ''`);
    const nextFrom = async (pcObj, wanted) => {
      for (;;) {
        const item = await pcObj.conn.next(10000);
        if (item.text) continue;
        const { device: id, envelope } = R.splitPcFrame(item.data);
        const message = await pcObj.devices.get(id).session.open(envelope);
        if (message.type === wanted) return message;
      }
    };
    const next = wanted => nextFrom(pc, wanted);
    const acceptReconnected = async (pcObj, features) => {
      for (;;) {
        const item = await pcObj.conn.next(10000);
        if (item.text && item.data.t === 'joined') break;
      }
      return pcObj.acceptHello(features);
    };
    const drainTypes = async pcObj => {
      const types = [];
      while (pcObj.conn.inbox.length) {
        const item = pcObj.conn.inbox.shift();
        if (item.text) continue;
        const { device: id, envelope } = R.splitPcFrame(item.data);
        const dev = pcObj.devices.get(id);
        if (dev && dev.session) types.push((await dev.session.open(envelope)).type);
      }
      return types;
    };

    await page.send('Page.addScriptToEvaluateOnNewDocument', { source: earlyAccess() });
    await page.go(`http://127.0.0.1:${SITE_PORT}/?relay=${relay.ws}&provider=http://127.0.0.1:${PROVIDER_PORT}${qr.slice(qr.indexOf('#'))}`);
    const device = await pc.allow(await pc.pairRequest());
    await pc.conn.json('joined', 10000);
    await pc.acceptHello(['chat', 'brains', 'chat-seed']);
    await page.until(`document.querySelector('#app').dataset.link === 'connected'`, 'connected to PC');

    // Switch PC -> phone (empty chat -> no modal), configure phone key.
    await click('#f-settings');
    await page.until(`!document.querySelector('#brain').hidden`, 'SETTINGS');
    await click('.native-modes .nbtn:last-child');
    await click('#brain .native-own-key');
    await type('#brain-key', GOOD.anthropic);
    await click('.native-row .nbtn.solid');
    await page.until(`CapriRemote.info.native === true`, 'on phone');

    // Populate active visible chat with 10 messages + tool + sys + [picture] + empty + multi-byte UTF-8.
    const bigUtf8 = 'あ'.repeat(4000); // 4000 chars = 12000 UTF-8 bytes (> 8192)
    await page.run(`(() => {
      const chat = {
        id: 'c-bounds',
        at: Date.now() - 60000,
        last: Date.now(),
        msgs: [
          { role: 'you', text: 'turn 1 old', at: 1 },
          { role: 'capri', text: 'reply 1 old', at: 2 },
          { role: 'you', text: ${JSON.stringify(bigUtf8)}, at: 3 },
          { role: 'tool', name: 'play_music', text: 'ignored tool', status: 'done', at: 4 },
          { role: 'sys', text: 'ignored sys', at: 5 },
          { role: 'you', text: '[picture]', at: 6 },
          { role: 'capri', text: '   ', at: 7 },
          { role: 'you', text: 'keep-a', at: 8 },
          { role: 'capri', text: 'keep-b', at: 9 },
          { role: 'you', text: 'keep-c', at: 10 },
          { role: 'capri', text: 'keep-d', at: 11 }
        ]
      };
      localStorage.setItem('capri-remote-chats', JSON.stringify({ chats: [chat], current: 'c-bounds' }));
      return true;
    })()`);
    await page.go(`http://127.0.0.1:${SITE_PORT}/?relay=${relay.ws}&provider=http://127.0.0.1:${PROVIDER_PORT}`);
    await acceptReconnected(pc, ['chat', 'brains', 'chat-seed']);
    await page.until(`CapriRemote.info.native === true && CapriRemote.info.pcOnline === true`, 'reloaded on phone with passive PC online');
    assert.equal(await text('#banner-title'), 'PC back online');

    // Trigger consent modal from banner "Use PC": bigUtf8 (12KB) + keep-a..d fits within 16384 bytes?
    // 12000 + ~24 = 12024 <= 16384, and reply 1 old is before it; test exact UTF-8 cap next too!
    await click('#banner-switch');
    await page.until(`!document.querySelector('#switch-consent').hidden`, 'consent modal shown');
    const previewText = await text('#switch-preview');
    assert.ok(!previewText.includes('ignored tool') && !previewText.includes('ignored sys') && !previewText.includes('[picture]'));
    assert.ok(/no memories, files, or screen content/i.test(await text('#switch-bounds')));
    assert.ok(previewText.includes('keep-d'));
    for (const mode of [SAFARI, HOME_SCREEN]) {
      for (const size of IPHONES) {
        await setPhone(page, size, mode);
        assert.deepEqual(await misfitsOf(page, '#switch-consent'), [], `consent sheet at ${size.join('x')} (${mode.name})`);
        await scrollSheet(page, '#switch-consent', true);
      }
    }
    await setPhone(page, [390, 844], SAFARI);

    // Cancel / Escape / Scrim keep phone mode.
    await page.send('Input.dispatchKeyEvent', { type: 'keyDown', key: 'Escape', code: 'Escape', windowsVirtualKeyCode: 27 });
    await page.send('Input.dispatchKeyEvent', { type: 'keyUp', key: 'Escape', code: 'Escape', windowsVirtualKeyCode: 27 });
    await page.until(`document.querySelector('#switch-consent').hidden`, 'closed on Escape');
    assert.equal(await page.run(`CapriRemote.info.native`), true);

    await click('#banner-switch');
    await page.until(`!document.querySelector('#switch-consent').hidden`, 'reopened');
    await click('#scrim');
    await page.until(`document.querySelector('#switch-consent').hidden`, 'closed on scrim');
    assert.equal(await page.run(`CapriRemote.info.native`), true);

    // Confirm ("Continue with this chat"): sends bounded chat.seed, waits for chat.seeded before chat.send.
    await click('#banner-switch');
    await page.until(`!document.querySelector('#switch-consent').hidden`, 'consent before confirm');
    await click('#switch-continue');
    await page.until(`document.querySelector('#switch-consent').hidden && CapriRemote.info.native === false`, 'switched to PC');
    const seed = await next('chat.seed');
    assert.match(seed.id, /^[A-Za-z0-9_-]{1,64}$/);
    assert.equal(seed.turns.length, 7);
    assert.deepEqual(seed.turns.slice(-4), [
      { role: 'user', text: 'keep-a' },
      { role: 'assistant', text: 'keep-b' },
      { role: 'user', text: 'keep-c' },
      { role: 'assistant', text: 'keep-d' }
    ]);
    const totalBytes = seed.turns.reduce((sum, turn) => sum + Buffer.byteLength(turn.text, 'utf8'), 0);
    assert.ok(totalBytes <= 16384, `UTF-8 bytes ${totalBytes} <= 16384`);
    await drainTypes(pc);
    await type('#msg', 'after seed');
    await click('#send');
    await new Promise(resolve => setTimeout(resolve, 150));
    assert.equal((await drainTypes(pc)).includes('chat.send'), false, 'chat.send waits for chat.seeded');
    await pc.send(device.id, { type: 'chat.seeded', re: seed.id });
    const afterSeed = await next('chat.send');
    assert.equal(afterSeed.text, 'after seed');
    await pc.send(device.id, { type: 'chat.reply', id: 'r-pc', re: afterSeed.id, text: 'PC got it', done: true });

    // Check 8-turn cap with 10 short messages, then test 16384-byte UTF-8 cutoff + Decline ("Start fresh") -> startChat() + turns: [].
    await click('#f-settings');
    await page.until(`!document.querySelector('#brain').hidden`, 'SETTINGS for phone switch');
    await click('.native-modes .nbtn:last-child');
    await click('.native-row .nbtn.solid');
    await page.until(`!document.querySelector('#switch-consent').hidden`, 'PC -> phone consent');
    await click('#switch-fresh');
    await page.until(`CapriRemote.info.native === true && document.querySelectorAll('.msg').length === 0`, 'fresh phone chat');

    // 10 short turns -> capped at latest 8 turns; plus single >16KB UTF-8 turn falls back to 0 turns.
    await page.run(`(() => {
      const msgs = [];
      for (let i = 1; i <= 10; i++) msgs.push({ role: i % 2 ? 'you' : 'capri', text: 'short-' + i, at: i });
      const chat = { id: 'c-eight', at: Date.now(), last: Date.now(), msgs };
      localStorage.setItem('capri-remote-chats', JSON.stringify({ chats: [chat], current: 'c-eight' }));
      return true;
    })()`);
    await page.go(`http://127.0.0.1:${SITE_PORT}/?relay=${relay.ws}&provider=http://127.0.0.1:${PROVIDER_PORT}`);
    await acceptReconnected(pc, ['chat', 'brains', 'chat-seed']);
    await page.until(`CapriRemote.info.native === true && CapriRemote.info.pcOnline === true`, 'reloaded for 8-turn cap check');
    await click('#banner-switch');
    await page.until(`!document.querySelector('#switch-consent').hidden`, 'consent for 8-turn cap');
    assert.equal(await page.run(`document.querySelectorAll('#switch-preview > li').length`), 8, 'capped at 8 messages');
    assert.ok(!(await text('#switch-preview')).includes('short-2') && (await text('#switch-preview')).includes('short-3') && (await text('#switch-preview')).includes('short-10'));
    await click('#switch-cancel');
    await page.until(`document.querySelector('#switch-consent').hidden`, 'cancelled 8-turn modal');

    // Add 10 turns where latest 3 are 6000 UTF-8 bytes each (total > 16384 -> only latest 2 = 12000 bytes fit!)
    const sixKb = 'é'.repeat(3000); // 3000 chars = 6000 UTF-8 bytes
    await page.run(`(() => {
      const msgs = [];
      for (let i = 1; i <= 7; i++) msgs.push({ role: i % 2 ? 'you' : 'capri', text: 'm' + i, at: i });
      msgs.push({ role: 'you', text: ${JSON.stringify('A' + sixKb)}, at: 8 });
      msgs.push({ role: 'capri', text: ${JSON.stringify('B' + sixKb)}, at: 9 });
      msgs.push({ role: 'you', text: ${JSON.stringify('C' + sixKb)}, at: 10 });
      const chat = { id: 'c-utf8', at: Date.now(), last: Date.now(), msgs };
      localStorage.setItem('capri-remote-chats', JSON.stringify({ chats: [chat], current: 'c-utf8' }));
      return true;
    })()`);
    await page.go(`http://127.0.0.1:${SITE_PORT}/?relay=${relay.ws}&provider=http://127.0.0.1:${PROVIDER_PORT}`);
    await acceptReconnected(pc, ['chat', 'brains', 'chat-seed']);
    await page.until(`CapriRemote.info.native === true && CapriRemote.info.pcOnline === true`, 'reloaded for UTF-8 bound check');
    await click('#banner-switch');
    await page.until(`!document.querySelector('#switch-consent').hidden`, 'consent for UTF-8 tail');
    assert.equal(await page.run(`document.querySelectorAll('#switch-preview > li').length`), 2, 'only latest 2 x 6KB turns fit in 16KB UTF-8');
    await click('#switch-fresh');
    await page.until(`CapriRemote.info.native === false && document.querySelectorAll('.msg').length === 0`, 'started fresh on PC');
    const emptySeed = await next('chat.seed');
    assert.deepEqual(emptySeed.turns, []);
    await pc.send(device.id, { type: 'chat.seeded', re: emptySeed.id });

    // Single message > 16384 UTF-8 bytes (7000 3-byte chars = 21000 bytes) cannot be bounded safely -> defaults to no history (no modal, no chat.seed).
    await click('#f-settings');
    await page.until(`!document.querySelector('#brain').hidden`, 'SETTINGS');
    await click('.native-modes .nbtn:last-child');
    await click('.native-row .nbtn.solid');
    await page.until(`CapriRemote.info.native === true`, 'back on phone (empty)');
    const over16k = 'あ'.repeat(7000);
    await page.run(`(() => {
      const chat = { id: 'c-over', at: Date.now(), last: Date.now(), msgs: [{ role: 'you', text: 'tiny', at: 1 }, { role: 'capri', text: ${JSON.stringify(over16k)}, at: 2 }] };
      localStorage.setItem('capri-remote-chats', JSON.stringify({ chats: [chat], current: 'c-over' }));
      return true;
    })()`);
    await page.go(`http://127.0.0.1:${SITE_PORT}/?relay=${relay.ws}&provider=http://127.0.0.1:${PROVIDER_PORT}`);
    await acceptReconnected(pc, ['chat', 'brains', 'chat-seed']);
    await page.until(`CapriRemote.info.native === true && CapriRemote.info.pcOnline === true`, 'reloaded with >16KB message');
    await drainTypes(pc);
    await click('#banner-switch');
    await page.until(`CapriRemote.info.native === false && document.querySelector('#app').dataset.link === 'connected'`, 'switched directly without unsafe seed');
    assert.equal(await page.run(`document.querySelector('#switch-consent').hidden`), true);
    await new Promise(resolve => setTimeout(resolve, 150));
    assert.equal((await drainTypes(pc)).includes('chat.seed'), false);

    // Clean fallback when PC does NOT offer 'chat-seed' feature.
    const pcNoSeed = new FakePc(relay, { room: pc.room, token: pc.token });
    pcNoSeed.devices = pc.devices;
    pc.close();
    await pcNoSeed.connect();
    await pcNoSeed.acceptHello(['chat', 'brains']);
    await page.until(`document.querySelector('#app').dataset.link === 'connected'`, 'older PC without chat-seed');
    await click('#f-settings');
    await page.until(`!document.querySelector('#brain').hidden`, 'SETTINGS');
    await click('.native-modes .nbtn:last-child');
    await click('.native-row .nbtn.solid');
    await page.until(`CapriRemote.info.native === true`, 'back on phone (over-16KB chat cannot be bounded)');
    await click('#menu-open');
    await click('#d-new');
    await type('#msg', 'no seed feature test');
    await click('#send');
    await page.until(`document.querySelectorAll('.msg.capri.done').length === 1`, 'phone reply');
    await click('#f-settings');
    await page.until(`!document.querySelector('#brain').hidden`, 'SETTINGS for older PC');
    await click('.native-modes .nbtn:first-child');
    await click('#brain .native-use-pc');
    await page.until(`!document.querySelector('#switch-consent').hidden`, 'consent before older PC');
    await drainTypes(pcNoSeed);
    await click('#switch-continue');
    await page.until(`CapriRemote.info.native === false && document.querySelector('#app').dataset.link === 'connected'`, 'switched cleanly without chat-seed');
    await new Promise(resolve => setTimeout(resolve, 200));
    assert.equal((await drainTypes(pcNoSeed)).includes('chat.seed'), false, 'never sends chat.seed when chat-seed feature absent');

    // PC -> Phone Continue with 10 PC turns + [picture] only sends the 8 consented turns (not turns 1-2 or [picture]), even after reload.
    await page.run(`(() => {
      const msgs = [];
      for (let i = 1; i <= 10; i++) {
        msgs.push({ role: i % 2 ? 'you' : 'capri', text: 'pc-turn-' + String(i).padStart(2, '0'), at: i });
        if (i === 5) msgs.push({ role: 'you', text: '[picture]', at: i + 0.5 });
      }
      const chat = { id: 'c-pc-to-phone', at: Date.now(), last: Date.now(), msgs };
      localStorage.setItem('capri-remote-chats', JSON.stringify({ chats: [chat], current: 'c-pc-to-phone' }));
      return true;
    })()`);
    await page.go(`http://127.0.0.1:${SITE_PORT}/?relay=${relay.ws}&provider=http://127.0.0.1:${PROVIDER_PORT}`);
    await acceptReconnected(pcNoSeed, ['chat', 'brains']);
    await page.until(`CapriRemote.info.native === false && document.querySelector('#app').dataset.link === 'connected'`, 'reloaded in PC mode for PC->Phone consent test');
    await click('#f-settings');
    await page.until(`!document.querySelector('#brain').hidden`, 'SETTINGS for PC->Phone Continue');
    await click('.native-modes .nbtn:last-child');
    await click('.native-row .nbtn.solid');
    await page.until(`!document.querySelector('#switch-consent').hidden`, 'PC->Phone consent modal');
    assert.equal(await page.run(`document.querySelectorAll('#switch-preview > li').length`), 8, 'PC->Phone previews latest 8 turns');
    await click('#switch-continue');
    await page.until(`CapriRemote.info.native === true && document.querySelector('#switch-consent').hidden`, 'switched PC->Phone with Continue');
    await page.go(`http://127.0.0.1:${SITE_PORT}/?relay=${relay.ws}&provider=http://127.0.0.1:${PROVIDER_PORT}`);
    await acceptReconnected(pcNoSeed, ['chat', 'brains']);
    await page.until(`CapriRemote.info.native === true`, 'reloaded in phone mode preserving pcOnly boundary');
    const beforeCalls = provider.got.length;
    await type('#msg', 'phone-after-pc');
    await click('#send');
    await page.until(`document.querySelectorAll('.msg.capri.done').length === 6`, 'phone reply after PC->Phone Continue');
    const chatCall = provider.got.slice(beforeCalls).find(req => req.method === 'POST' && /\/(messages|chat\/completions)$/.test(req.path));
    assert.ok(chatCall && Array.isArray(chatCall.body.messages), 'phone provider received messages');
    const sentText = chatCall.body.messages.map(m => String(m.content)).join('\n');
    assert.ok(!sentText.includes('pc-turn-01') && !sentText.includes('pc-turn-02'), 'unconsented older PC turns must not be sent to phone provider');
    assert.ok(!sentText.includes('[picture]'), '[picture] placeholders must not be sent to phone provider');
    assert.ok(sentText.includes('pc-turn-03') && sentText.includes('pc-turn-10') && sentText.includes('phone-after-pc'), 'consented 8 turns + new message sent');

    // PC -> Phone with >16KB latest PC turn skips consent AND sends 0 prior PC history to phone provider.
    await click('#f-settings');
    await page.until(`!document.querySelector('#brain').hidden`, 'SETTINGS back to PC');
    await click('.native-modes .nbtn:first-child');
    await click('#brain .native-use-pc');
    await page.until(`!document.querySelector('#switch-consent').hidden`, 'consent back to PC');
    await click('#switch-fresh');
    await page.until(`CapriRemote.info.native === false`, 'back on PC for >16KB PC->Phone test');
    await page.run(`(() => {
      const chat = { id: 'c-pc-over16k', at: Date.now(), last: Date.now(), msgs: [{ role: 'you', text: 'secret-pc-small', at: 1 }, { role: 'capri', text: ${JSON.stringify(over16k)}, at: 2 }] };
      localStorage.setItem('capri-remote-chats', JSON.stringify({ chats: [chat], current: 'c-pc-over16k' }));
      return true;
    })()`);
    await page.go(`http://127.0.0.1:${SITE_PORT}/?relay=${relay.ws}&provider=http://127.0.0.1:${PROVIDER_PORT}`);
    await acceptReconnected(pcNoSeed, ['chat', 'brains']);
    await page.until(`CapriRemote.info.native === false && document.querySelector('#app').dataset.link === 'connected'`, 'reloaded >16KB PC chat');
    await click('#f-settings');
    await page.until(`!document.querySelector('#brain').hidden`, 'SETTINGS for >16KB PC->Phone');
    await click('.native-modes .nbtn:last-child');
    await click('.native-row .nbtn.solid');
    await page.until(`CapriRemote.info.native === true`, 'switched directly to phone without modal');
    assert.equal(await page.run(`document.querySelector('#switch-consent').hidden`), true);
    const beforeOverCalls = provider.got.length;
    await type('#msg', 'fresh-after-over16k');
    await click('#send');
    await page.until(`document.querySelectorAll('.msg.capri.done').length === 2`, 'phone reply after >16KB PC->Phone');
    const overCall = provider.got.slice(beforeOverCalls).find(req => req.method === 'POST' && /\/(messages|chat\/completions)$/.test(req.path));
    assert.ok(overCall && Array.isArray(overCall.body.messages), 'phone provider received message');
    const overSent = overCall.body.messages.map(m => String(m.content)).join('\n');
    assert.ok(!overSent.includes('secret-pc-small') && !overSent.includes('ああああ'), 'zero prior PC history sent after >16KB switch');
    assert.ok(overSent.includes('fresh-after-over16k'), 'new phone prompt sent cleanly');

    pcNoSeed.close();
  } finally {
    if (page) await page.close();
    pc.close();
    await site.close();
    await provider.close();
    await relay.stop();
  }
});
