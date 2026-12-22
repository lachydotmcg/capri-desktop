// Headless Chrome over the DevTools protocol, for the phone page tests: a fresh profile each run, one page, and the few
// calls the tests need. Node 22+ has the WebSocket it talks over.

import { spawn } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

export const chromePath = () => {
  if (process.env.CHROME_PATH) return existsSync(process.env.CHROME_PATH) ? process.env.CHROME_PATH : null;
  return [
    'C:/Program Files/Google/Chrome/Application/chrome.exe',
    'C:/Program Files (x86)/Google/Chrome/Application/chrome.exe',
    '/usr/bin/google-chrome',
    '/usr/bin/chromium',
    '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome'
  ].find(path => existsSync(path)) || null;
};

const wait = ms => new Promise(resolve => setTimeout(resolve, ms));
const STDERR_LIMIT = 16384;

const parseChromeArgs = () => {
  const raw = process.env.CAPRI_CHROME_ARGS;
  if (!raw) return [];
  let parsed;
  try { parsed = JSON.parse(raw); } catch (error) {
    throw new Error('CAPRI_CHROME_ARGS must be a JSON array of strings: ' + error.message);
  }
  if (!Array.isArray(parsed) || !parsed.every(item => typeof item === 'string')) {
    throw new Error('CAPRI_CHROME_ARGS must be a JSON array of strings');
  }
  return parsed;
};

const waitForExit = (chrome, ms) => new Promise(resolve => {
  if (chrome.exitCode !== null || chrome.signalCode !== null) { resolve(true); return; }
  const timer = setTimeout(() => { chrome.removeListener('exit', done); resolve(false); }, ms);
  const done = () => { clearTimeout(timer); resolve(true); };
  chrome.once('exit', done);
});

const stopChrome = async (chrome, profile) => {
  if (chrome && chrome.exitCode === null && chrome.signalCode === null) {
    try { chrome.kill('SIGTERM'); } catch {}
    const exited = await waitForExit(chrome, 3000);
    if (!exited) {
      try { chrome.kill('SIGKILL'); } catch {}
      await waitForExit(chrome, 2000);
    }
  }
  if (profile) {
    try { rmSync(profile, { recursive: true, force: true }); } catch {}
  }
};

const readDevToolsPort = (profile, stderr) => {
  const activePortFile = join(profile, 'DevToolsActivePort');
  if (existsSync(activePortFile)) {
    try {
      const firstLine = readFileSync(activePortFile, 'utf8').split(/\r?\n/, 1)[0].trim();
      const parsed = Number(firstLine);
      if (Number.isInteger(parsed) && parsed > 0 && parsed <= 65535) return parsed;
    } catch {}
  }
  const match = /DevTools listening on ws:\/\/127\.0\.0\.1:(\d+)\//.exec(stderr);
  if (match) {
    const parsed = Number(match[1]);
    if (Number.isInteger(parsed) && parsed > 0 && parsed <= 65535) return parsed;
  }
  return 0;
};

const isTransientUntilError = message =>
  /^(TypeError|ReferenceError):/.test(message) ||
  /Execution context was destroyed|Cannot find context/i.test(message);

// args: more switches, like the call test's fake mic.
export const launch = async ({ port = 0, width = 390, height = 844, args = [] } = {}) => {
  const executable = chromePath();
  if (!executable) {
    throw new Error(process.env.CHROME_PATH ? 'CHROME_PATH does not exist: ' + process.env.CHROME_PATH : 'Chrome or Chromium not found; set CHROME_PATH');
  }
  const extraArgs = parseChromeArgs();
  let chrome = null, profile = '', target = null, stderr = '';
  const stderrTail = () => stderr.trim().slice(-2000);
  for (let attempt = 0; attempt < 2 && !target; attempt++) {
    profile = mkdtempSync(join(tmpdir(), 'capri-phone-chrome-'));
    stderr = '';
    chrome = spawn(executable, ['--headless=new', '--remote-debugging-port=' + port, '--user-data-dir=' + profile, '--no-first-run', '--no-default-browser-check', '--disable-extensions', '--disable-background-networking', '--disable-component-update', '--disable-sync', '--disable-dev-shm-usage', '--disable-gpu', '--window-size=' + width + ',' + height, ...extraArgs, ...args, 'about:blank'], { stdio: ['ignore', 'ignore', 'pipe'] });
    chrome.stderr.on('data', chunk => {
      stderr += chunk.toString('utf8');
      if (stderr.length > STDERR_LIMIT) stderr = stderr.slice(-STDERR_LIMIT);
    });
    for (let tries = 0; tries < 250 && !target && chrome.exitCode === null && chrome.signalCode === null; tries++) {
      await wait(100);
      const activePort = port === 0 ? readDevToolsPort(profile, stderr) : port;
      if (!activePort) continue;
      try {
        const list = await (await fetch('http://127.0.0.1:' + activePort + '/json/list')).json();
        target = list.find(item => item.type === 'page');
      } catch {}
    }
    if (!target) await stopChrome(chrome, profile);
  }
  if (!target) {
    const tail = stderrTail();
    throw new Error('Chrome never opened its DevTools port' + (tail ? ': ' + tail : ''));
  }
  const socket = new WebSocket(target.webSocketDebuggerUrl);
  await new Promise((resolve, reject) => { socket.onopen = resolve; socket.onerror = reject; });
  let next = 0;
  const waiting = new Map();
  const listeners = [];
  socket.onclose = () => {
    for (const item of waiting.values()) item.reject(new Error('Chrome closed its DevTools connection'));
    waiting.clear();
  };
  socket.onmessage = event => {
    const message = JSON.parse(event.data);
    if (message.id && waiting.has(message.id)) {
      const { resolve, reject } = waiting.get(message.id);
      waiting.delete(message.id);
      if (message.error) reject(new Error(message.error.message)); else resolve(message.result);
    } else if (message.method) for (const listen of listeners) listen(message.method, message.params);
  };
  const send = (method, params = {}) => new Promise((resolve, reject) => {
    if (socket.readyState !== WebSocket.OPEN) { reject(new Error('Chrome is closed')); return; }
    const id = ++next;
    waiting.set(id, { resolve, reject });
    socket.send(JSON.stringify({ id, method, params }));
  });
  const on = listen => {
    listeners.push(listen);
    return () => {
      const index = listeners.indexOf(listen);
      if (index >= 0) listeners.splice(index, 1);
    };
  };
  await send('Page.enable');
  await send('Runtime.enable');
  await send('Network.enable');
  await send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 2, mobile: false });
  const page = {
    send,
    on,
    // A script's value, awaited when it's a promise. Throws what the page threw.
    run: async expression => {
      const result = await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true });
      if (result.exceptionDetails) throw new Error((result.exceptionDetails.exception && result.exceptionDetails.exception.description) || result.exceptionDetails.text);
      return result.result.value;
    },
    settle: () => page.run('new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))'),
    until: async (expression, what, ms = 12000) => {
      const end = Date.now() + ms;
      let lastError = '';
      for (;;) {
        if (chrome.exitCode !== null || chrome.signalCode !== null) {
          const tail = stderrTail();
          throw new Error('Chrome exited while waiting for ' + what + ' (code=' + chrome.exitCode + ', signal=' + chrome.signalCode + ')' + (tail ? ': ' + tail : ''));
        }
        let value = null;
        try { value = await page.run(expression); } catch (error) {
          const message = error && error.message ? error.message : String(error);
          if (!isTransientUntilError(message)) throw error;
          lastError = message;
        }
        if (value) return value;
        if (Date.now() > end) {
          throw new Error('Timed out waiting for ' + what + (lastError ? ' (last error: ' + lastError + ')' : ''));
        }
        await wait(60);
      }
    },
    go: async url => {
      let off = () => {};
      let timer;
      const loaded = new Promise(resolve => {
        timer = setTimeout(() => { off(); resolve(); }, 15000);
        off = on(method => {
          if (method === 'Page.loadEventFired') {
            clearTimeout(timer);
            off();
            resolve();
          }
        });
      });
      let nav;
      try {
        nav = await send('Page.navigate', { url });
      } catch (error) {
        clearTimeout(timer);
        off();
        throw error;
      }
      if (nav && nav.errorText) {
        clearTimeout(timer);
        off();
        throw new Error('Failed to navigate to ' + url + ': ' + nav.errorText);
      }
      await loaded;
      await page.settle();
    },
    shot: async path => { const { data } = await send('Page.captureScreenshot', { format: 'png' }); writeFileSync(path, Buffer.from(data, 'base64')); },
    close: async () => {
      try { await send('Browser.close'); } catch {}
      if (socket.readyState === WebSocket.OPEN || socket.readyState === WebSocket.CONNECTING) socket.close();
      await stopChrome(chrome, profile);
    }
  };
  return page;
};
