import { test } from 'node:test';
import assert from 'node:assert/strict';
import { mkdirSync, readFileSync } from 'node:fs';
import { createServer } from 'node:net';
import { join } from 'node:path';
import { runInNewContext } from 'node:vm';
import { chromePath, launch } from './lib/cdp.mjs';
import { earlyAccess, SITE, startSite } from './lib/site.mjs';

const reservePort = () => new Promise((resolve, reject) => {
  const probe = createServer();
  probe.once('error', reject);
  probe.listen(0, '127.0.0.1', () => {
    const address = probe.address();
    probe.close(error => error ? reject(error) : resolve(address.port));
  });
});

const startEphemeralSite = async () => {
  for (let attempt = 0; attempt < 5; attempt++) {
    const port = await reservePort();
    try {
      const site = await startSite(port);
      return { ...site, port };
    } catch (error) {
      if (error && error.code === 'EADDRINUSE' && attempt < 4) continue;
      throw error;
    }
  }
  throw new Error('Could not bind an ephemeral local port for the test site');
};

const board = () => {
  let state = 'connected', disabled = '', rows = [], messages = new Set(), states = new Set();
  const asked = [], calls = [];
  const send = packet => queueMicrotask(() => messages.forEach(fn => fn(packet)));
  const result = (re, details = {}) => send({ type: 'website.result', re, ok: true, ...details });
  const info = { pc: 'Fixture PC', features: ['website-checks', 'push'], room: 'fixture' };
  const request = (type, body = {}) => {
    if (state !== 'connected') return false;
    asked.push({ type, ...body });
    if (type === 'website.list') send({ type: 'website.state', re: body.id, list: rows, disabled, busy: '' });
    if (type === 'website.preview') result(body.id, { preview: '<script>window.didRun = true</script> Stock: 4 left' });
    if (type === 'website.save') {
      const previous = rows.find(row => row.id === body.check);
      const entry = { ...previous, ...body, paused: previous?.paused || false, id: body.check || 'check-one', next: Date.now() + 14400000, name: body.name || 'Fixture shop' };
      rows = [...rows.filter(row => row.id !== entry.id), entry];
      result(body.id, { check: entry.id });
    }
    if (type === 'website.run') {
      rows = rows.map(row => row.id === body.check ? { ...row, result: 'Changed', checked: Date.now(), changed: Date.now(), before: 'Stock: 4 left', after: 'Stock: 2 left' } : row);
      result(body.id);
    }
    if (type === 'website.pause') {
      rows = rows.map(row => row.id === body.check ? { ...row, paused: body.paused } : row);
      result(body.id);
    }
    if (type === 'website.remove') { rows = rows.filter(row => row.id !== body.check); result(body.id); }
    if (type === 'push.get') send({ type: 'push.state', key: '', on: false, web: false, app: false });
    return true;
  };
  const fixture = {
    get state() { return state; }, info, device: () => 'Fixture phone',
    connect() {}, cancelPairing() {}, unpair() {}, retry() {}, use() {},
    storedPairing: async () => ({ room: 'fixture', pc: 'Fixture PC' }), send: request,
    onMessage(fn) { messages.add(fn); return () => messages.delete(fn); },
    onState(fn) { states.add(fn); fn(state, info); return () => states.delete(fn); },
  };
  Object.defineProperty(window, 'CapriRemote', { get: () => fixture, set() {} });
  window.WebsiteFixture = { asked, calls, setRows: value => { rows = value; send({ type: 'website.updated' }); }, disabled: value => { disabled = value; send({ type: 'website.updated' }); }, change: kind => { state = kind; states.forEach(fn => fn(state, info)); } };
  Object.defineProperty(Notification, 'permission', { get: () => 'default' });
  Notification.requestPermission = async () => { calls.push(navigator.userActivation.isActive); return 'denied'; };
};

test('Website checks manages schedules, leaves preview inert, opens notification consent and handles denied and offline states', { timeout: 60000 }, async () => {
  assert.ok(chromePath(), process.env.CHROME_PATH ? 'CHROME_PATH does not exist: ' + process.env.CHROME_PATH : 'Chrome or Chromium is required; set CHROME_PATH');
  const site = await startEphemeralSite();
  let page;
  try {
    page = await launch({ port: 0, width: 320, height: 700 });
    await page.send('Page.addScriptToEvaluateOnNewDocument', { source: earlyAccess() + '\n(' + board.toString() + ')();' });
    await page.send('Network.setBlockedURLs', { urls: ['https://*', 'wss://*'] });
    await page.send('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: 'reduce' }] });
    await page.go('http://127.0.0.1:' + site.port + '/');
    const resize = async (width, height, mobile) => {
      await page.send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 1, mobile });
      await page.until(`window.innerWidth === ${width} && window.innerHeight === ${height}`, `viewport ${width}x${height}`);
      await page.settle();
    };
    const click = selector => page.run(`document.querySelector(${JSON.stringify(selector)}).click()`);
    const active = 'document.getElementById("website-checks").open';
    const button = (scope, title) => page.run(`Array.from(document.querySelectorAll(${JSON.stringify(scope + ' button')})).find(el => el.textContent === ${JSON.stringify(title)}).click()`);
    const status = words => page.until(`document.getElementById('website-checks').textContent.includes(${JSON.stringify(words)})`, words);
    const shot = async name => {
      if (!process.env.CAPRI_WEBSITE_SHOTS) return;
      mkdirSync(process.env.CAPRI_WEBSITE_SHOTS, { recursive: true });
      await page.shot(join(process.env.CAPRI_WEBSITE_SHOTS, name + '.png'));
    };
    await page.until(`document.querySelector('#d-websites button')`, 'Website checks menu');
    await click('#menu-open');
    await click('#d-websites button');
    await status('No websites checked yet.');
    assert.equal(await page.run(active), true);
    assert.equal(await page.run(`document.activeElement.textContent`), 'Close');
    await shot('websites-empty-phone');
    await button('.web-checks-body > .web-checks-actions', 'New check');
    await page.run(`document.querySelector('#website-checks input[type=url]').value = 'https://example.com/shop'; document.querySelector('#website-checks input[placeholder="A heading or phrase near what matters"]').value = 'Stock'`);
    await button('.web-check-editor', 'Preview');
    await status('Preview only.');
    assert.equal(await page.run(`window.didRun`), undefined);
    assert.match(await page.run(`document.querySelector('.web-check-excerpt').textContent`), /<script>/);
    assert.equal(await page.run(`document.querySelectorAll('.web-check-list li').length`), 0);
    await page.run(`document.querySelector('.web-check-editor').requestSubmit()`);
    await status('Fixture shop');
    await page.until(`!document.querySelector('.web-check button').disabled`, 'ready check');
    await button('.web-check', 'Run now');
    await status('Last change');
    await click('.web-check-change summary');
    assert.equal(await page.run(`document.querySelector('.web-check-comparison dd:last-child').textContent`), 'Stock: 2 left');
    assert.equal(await page.run(`document.querySelector('.web-checks-body').scrollWidth <= document.querySelector('.web-checks-body').clientWidth`), true);
    await shot('websites-change-phone');
    await resize(1220, 880, false);
    await shot('websites-change-desktop');
    await button('.web-check', 'Pause');
    await status('Paused');
    await button('.web-check', 'Edit');
    await page.run(`document.querySelector('.web-check-editor select').value = '24'; document.querySelector('.web-check-editor').requestSubmit()`);
    await status('Every day');
    await page.run(`WebsiteFixture.disabled('Your PC is in Offline mode.')`);
    await status('Your PC is in Offline mode.');
    assert.equal(await page.run(`document.querySelector('.web-check button').disabled`), true);
    await shot('websites-disabled-desktop');
    await page.run(`WebsiteFixture.disabled('')`);
    await page.until(`!document.querySelector('.web-check button').disabled`, 'available check');
    await button('.web-check', 'Remove');
    await status('Remove this check and its saved reading?');
    assert.equal(await page.run(`WebsiteFixture.asked.filter(entry => entry.type === 'website.remove').length`), 0);
    await button('.web-check', 'Keep check');
    await button('.web-check', 'Remove');
    await button('.web-check', 'Remove check');
    await status('Check removed.');
    await page.until(`document.querySelectorAll('.web-check-list li').length === 0`, 'removed check to leave the list');
    await resize(320, 700, true);
    await page.run(`WebsiteFixture.setRows([
      { id: 'topic-one', agent: true, name: 'Blue headphones', url: 'Topic watch', hours: 4, changed: Date.now(), before: 'Sold out', after: 'Back in stock', source: 'https://example.com/products/headphones' },
      { id: 'stock-one', agent: true, stock: true, name: 'MSFT', hours: 0, url: 'Finnhub · MSFT', changed: Date.now(), before: '$102.00', after: '$99.00', source: 'Finnhub · MSFT' }
    ])`);
    await status('Every 15 minutes');
    await page.until(`document.querySelectorAll('.web-check').length === 2 && !document.querySelector('.web-check button').disabled`, 'topic and price alerts');
    assert.deepEqual(await page.run(`Array.from(document.querySelectorAll('.web-check button'), el => el.textContent)`), ['Pause', 'Pause']);
    await click('.web-check-change summary');
    assert.equal(await page.run(`document.querySelector('.web-check-comparison dd:last-child').textContent`), 'https://example.com/products/headphones');
    assert.ok(await page.run(`document.querySelector('.web-checks-body').scrollWidth <= document.querySelector('.web-checks-body').clientWidth`));
    await shot('background-alerts-phone');
    await button('.web-check', 'Pause');
    await status('Resume on your computer');
    assert.equal(await page.run(`document.querySelectorAll('.web-check:first-child button').length`), 0);
    await page.run(`WebsiteFixture.setRows([])`);
    await page.until(`document.querySelectorAll('.web-check').length === 0`, 'empty after alerts');
    await resize(1220, 880, false);
    assert.equal(await page.run(`WebsiteFixture.calls.length`), 0);
    await button('.web-checks-body > .web-checks-actions', 'Notification settings');
    assert.equal(await page.run(`WebsiteFixture.calls.length`), 0);
    await page.until(`(() => {
      const dialog = document.getElementById('website-checks');
      const app = document.getElementById('app');
      const drawer = document.getElementById('drawer');
      const el = document.querySelector('#d-push-on');
      if (!dialog || dialog.open || !app.classList.contains('menu') || !drawer || drawer.inert || !el || el.disabled) return false;
      const style = getComputedStyle(drawer);
      return style.visibility === 'visible' && style.transform === 'none';
    })()`, 'notification settings drawer');
    await page.settle();
    const location = await page.run(`(async () => {
      const el = document.querySelector('#d-push-on');
      const nextFrame = () => new Promise(resolve => requestAnimationFrame(resolve));
      el.scrollIntoView({ block: 'center', behavior: 'instant' });
      let prev = '';
      for (let i = 0; i < 10; i++) {
        await nextFrame();
        const b = el.getBoundingClientRect();
        const x = b.left + b.width / 2;
        const y = b.top + b.height / 2;
        const key = [b.left, b.top, b.width, b.height].map(n => n.toFixed(1)).join(',');
        const hit = document.elementFromPoint(x, y);
        if (key === prev && b.width > 0 && b.height > 0 && hit && (hit === el || el.contains(hit))) {
          return { x, y };
        }
        prev = key;
      }
      const b = el.getBoundingClientRect();
      const hit = document.elementFromPoint(b.left + b.width / 2, b.top + b.height / 2);
      throw new Error('Notification toggle did not settle for click (rect=' + JSON.stringify(b.toJSON()) + ', hit=' + (hit ? hit.id || hit.tagName : 'null') + ')');
    })()`);
    await page.send('Input.dispatchMouseEvent', { type: 'mouseMoved', ...location });
    await page.send('Input.dispatchMouseEvent', { type: 'mousePressed', ...location, button: 'left', clickCount: 1 });
    await page.send('Input.dispatchMouseEvent', { type: 'mouseReleased', ...location, button: 'left', clickCount: 1 });
    await page.until(`document.querySelector('#d-push-note').textContent.includes('Notifications are blocked')`, 'permission denial');
    assert.deepEqual(await page.run(`WebsiteFixture.calls`), [true]);
    assert.equal(await page.run(`WebsiteFixture.asked.some(entry => entry.type === 'push.sub')`), false);
    await page.run(`WebsiteFixture.change('offline')`);
    await click('#d-websites button');
    await status('Your PC is offline. Reconnect to manage your checks.');
    await page.send('Input.dispatchKeyEvent', { type: 'keyDown', key: 'Escape', code: 'Escape', windowsVirtualKeyCode: 27 });
    await page.send('Input.dispatchKeyEvent', { type: 'keyUp', key: 'Escape', code: 'Escape', windowsVirtualKeyCode: 27 });
    await page.until('!' + active, 'Escape closes Website checks');
  } finally {
    if (page) await page.close();
    await site.close();
  }
});

test('Website change push groups by check and opens the saved check locally', async () => {
  const events = {};
  const shown = [], opened = [], posted = [];
  let page = { url: 'https://example.org/remote/', postMessage: message => posted.push(message), focus: async () => {} };
  const self = {
    addEventListener: (type, fn) => { events[type] = fn; },
    registration: { scope: 'https://example.org/remote/', showNotification: async (title, options) => shown.push({ title, options }) },
    clients: { matchAll: async () => page ? [page] : [], openWindow: async url => opened.push(url) },
  };
  runInNewContext(readFileSync(join(SITE, 'sw.js'), 'utf8'), { self, URL, encodeURIComponent });
  let finish;
  events.push({ data: { json: () => ({ kind: 'website-change', job: 'check-one', title: 'Website changed', body: 'Fixture shop' }) }, waitUntil: value => { finish = value; } });
  await finish;
  assert.equal(shown[0].options.tag, 'website-check-one');
  for (let i = 0; i < 2; i++) {
    events.notificationclick({ notification: { data: shown[0].options.data, close() {} }, waitUntil: value => { finish = value; } });
    await finish;
    page = null;
  }
  assert.equal(posted[0].website, 'check-one');
  assert.equal(opened[0], './?website=check-one');
});
