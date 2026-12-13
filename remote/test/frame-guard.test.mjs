import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createServer } from 'node:http';
import { readFileSync } from 'node:fs';
import { chromePath, launch } from './lib/cdp.mjs';

test('the Remote frame guard leaves the top page interactive and hides embedded controls', { skip: !chromePath() && 'Chrome is not installed' }, async () => {
  const guard = readFileSync(new URL('../../site/remote/frame-guard.js', import.meta.url));
  const server = createServer((request, response) => {
    if (request.url === '/frame-guard.js') {
      response.setHeader('Content-Type', 'text/javascript');
      return response.end(guard);
    }
    response.setHeader('Content-Type', 'text/html');
    response.setHeader('Content-Security-Policy', "script-src 'self'; style-src 'self'");
    if (request.url === '/outer') return response.end('<iframe src="/inner" title="Fixture"></iframe>');
    response.end('<!doctype html><script src="/frame-guard.js"></script><button>Allow</button>');
  });
  await new Promise((resolve, reject) => { server.on('error', reject); server.listen(0, '127.0.0.1', resolve); });
  const base = 'http://127.0.0.1:' + server.address().port;
  let page;
  try {
    page = await launch({ port: 8918 });
    await page.go(base + '/inner');
    await page.until('document.querySelector("button")?.getBoundingClientRect().width', 'the top-level control');
    assert.equal(await page.run('document.documentElement.inert'), false);
    await page.go(base + '/outer');
    await page.until('document.querySelector("iframe")?.contentDocument?.querySelector("button")', 'the embedded fixture document');
    assert.deepEqual(await page.run(`(() => {
      const root = document.querySelector("iframe").contentDocument.documentElement;
      return { inert: root.inert, shown: root.getBoundingClientRect().height, outer: location.pathname };
    })()`), { inert: true, shown: 0, outer: '/outer' });
  } finally {
    if (page) await page.close();
    await new Promise(resolve => server.close(resolve));
  }
});
