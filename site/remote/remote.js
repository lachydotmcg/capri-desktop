/* Capri Remote's link to her PC. The app only talks to the PC through this module, in the message names and fields of
   remote/PROTOCOL.md (section 8):
     CapriRemote.connect(options)   pair from the QR code's #fragment, or the PC this phone was allowed on, or the demo
     CapriRemote.send(type, body)   'chat.send' { id, text }; true if it went out
     CapriRemote.use(mode)          'phone' runs her on this phone with its own key (native.js), 'pc' goes back to the PC
     CapriRemote.onMessage(fn)      fn(message), where message.type is one of:
                                      'chat.typing'  { on, re }                        Capri is thinking (a receipt for re)
                                      'chat.tool'    { id, name, summary, state, re }  state 'running', 'done' or 'failed'
                                      'chat.reply'   { id, text, done, re }            one reply, streamed in parts
                                      'error'        { code, message, re }             'busy', 'bad-message', 'not-allowed'
                                      'presence'     { pc }                            the PC came online or went away
                                      'pair.link'    { re, url, ttl }                  a pairing link for the home screen app
     CapriRemote.onState(fn)        fn(state, info), state is one of:
                                      'unpaired'   no PC: show how to scan the code (info.reason says why a pairing ended)
                                      'pairing'    waiting for "Allow this phone?" on the PC; info.code is the code to match
                                      'connecting' reaching the relay and the PC
                                      'offline'    paired, but Capri is closed or the PC is asleep (info.reason says more)
                                      'connected'  live
   The real link is relay.js (PROTOCOL.md sections 3 to 9, crypto in crypto.js); the demo stand-in is demo.js; her brain
   on this phone, with no PC, is native.js. A revoke from the PC forgets the pairing here. */
(() => {
  'use strict';
  const SAVED = 'capri-remote-pairing';
  const config = window.CAPRI_CONFIG || {};
  // The relay isn't deployed yet (PROTOCOL.md section 3); this is its planned host. On localhost, ?relay=ws://127.0.0.1:8787
  // points the app at a relay from `npm --prefix remote/relay run dev`.
  const RELAY = 'wss://capri-remote.lachydotmcg.workers.dev';
  const relayUrl = () => {
    const local = /^(localhost|127\.0\.0\.1|\[::1\])$/.test(location.hostname);
    const asked = local ? new URLSearchParams(location.search).get('relay') : '';
    if (asked && /^wss?:\/\/[A-Za-z0-9.:[\]-]+$/.test(asked)) return asked;
    return typeof config.relay === 'string' && /^wss:\/\//.test(config.relay) ? config.relay : RELAY;
  };
  // What the PC's "Allow this phone?" and its PHONES list show, and this phone's own label in the menu. A home screen app
  // says so, so the PC can tell it from the same phone's Safari (app.js's ?ios=app acts one out).
  const deviceName = (() => {
    const agent = navigator.userAgent;
    const kind = (() => {
      if (/iPhone/.test(agent)) return 'iPhone';
      if (/iPad/.test(agent) || (/Macintosh/.test(agent) && navigator.maxTouchPoints > 1)) return 'iPad';
      if (/Android/.test(agent)) return /Mobile/.test(agent) ? 'Android phone' : 'Android tablet';
      const browser = /Edg\//.test(agent) ? 'Edge' : /Firefox\//.test(agent) ? 'Firefox' : /Chrome\//.test(agent) ? 'Chrome' : /Safari\//.test(agent) ? 'Safari' : 'Browser';
      const system = /Windows/.test(agent) ? 'Windows' : /Mac OS X/.test(agent) ? 'Mac' : /Linux/.test(agent) ? 'Linux' : '';
      return system ? browser + ' on ' + system : browser;
    })();
    let app = false;
    try { app = navigator.standalone === true || matchMedia('(display-mode: standalone)').matches || new URLSearchParams(location.search).get('ios') === 'app'; } catch (error) {}
    if (window.CapriAndroid) return kind + ' app';
    return app ? kind + ' home screen' : kind;
  })();

  const hooks = { message: new Set(), state: new Set() };
  let state = 'unpaired';
  let info = { demo: false, native: false, pc: '', code: '', reason: '', pairedAt: 0, pcOnline: false, pcReplaced: false, pcState: 'unpaired', pcReason: '', pcFeatures: [] };
  let link = null;
  let pcLink = null;
  let pcState = 'unpaired';
  let pcMeta = { pc: '', pairedAt: 0, features: [], reason: '', online: false, replaced: false };
  let pcGeneration = 0;
  let pairing = null;
  let pendingPair = null;
  let cancelScan = null;
  let generation = 0;

  const pcSnapshot = () => ({
    pcOnline: !!pcMeta.online,
    pcReplaced: !!pcMeta.replaced,
    pcState,
    pcReason: pcMeta.reason || '',
    pcFeatures: pcMeta.features || []
  });
  const closePcLink = () => {
    pcGeneration++;
    if (pcLink) { try { pcLink.close(); } catch (error) {} pcLink = null; }
    pcState = 'unpaired';
    pcMeta = { pc: '', pairedAt: 0, features: [], reason: '', online: false, replaced: false };
  };

  const tell = (set, ...values) => {
    for (const fn of set) {
      try { fn(...values); } catch (error) { console.error(error); }
    }
  };
  const setState = (next, extra) => {
    state = next;
    info = Object.assign({}, info, extra || {});
    // The demo PC allowed this phone: keep that, so a reload goes straight back to the chat.
    if (next === 'connected' && pairing && pairing.demo && !pairing.kept) { pairing.allowed = pairing.kept = true; keep(pairing); }
    tell(hooks.state, state, info);
  };

  // localStorage keeps only which PC this phone is paired with, and since when. The device id, token and key are the relay
  // link's, in IndexedDB (PROTOCOL.md section 9). The QR's pairing key is only ever in memory. Storage can be blocked or
  // wiped (private windows, cleared site data), so every read and write is guarded.
  const read = () => {
    try {
      const saved = JSON.parse(localStorage.getItem(SAVED));
      return saved && typeof saved === 'object' && (saved.demo === true || saved.device === true) ? saved : null;
    } catch (error) { return null; }
  };
  const write = value => {
    try {
      if (value) localStorage.setItem(SAVED, JSON.stringify(value));
      else localStorage.removeItem(SAVED);
    } catch (error) {}
  };
  const keep = value => write({ demo: !!value.demo, device: !value.demo, pc: String(value.pc || '').slice(0, 64), pairedAt: value.pairedAt || Date.now(), allowed: !!value.allowed });
  const storedDevice = () => new Promise(resolve => {
    let request;
    try { request = indexedDB.open('capri-remote', 1); } catch (error) { resolve(null); return; }
    request.onupgradeneeded = () => request.transaction.abort();
    request.onerror = () => resolve(null);
    request.onsuccess = () => {
      const db = request.result;
      try {
        const tx = db.transaction('device', 'readonly');
        const item = tx.objectStore('device').get('current');
        tx.oncomplete = () => { db.close(); resolve(item.result || null); };
        tx.onerror = tx.onabort = () => { db.close(); resolve(null); };
      } catch (error) { db.close(); resolve(null); }
    };
  });
  const savedPairing = record => read() || (record ? { device: true, pc: record.pc || '', pairedAt: record.pairedAt, allowed: true } : null);

  // The QR code opens capriai.app/remote/#r=<room>&c=<one-time code>&k=<pairing key>. A #fragment never reaches a server.
  // It's read once and wiped from the address bar and history straight away.
  const fromFragment = (hash = location.hash) => {
    if (!/[#&](r|c|k)=/.test(hash)) return null;
    try { history.replaceState(null, '', location.pathname + location.search); } catch (error) {}
    try {
      return { scan: window.CapriCrypto.parseFragment(hash), viaPhone: /[#&]via=phone(&|$)/.test(hash), pc: '', pairedAt: Date.now(), allowed: false };
    } catch (error) { return { bad: true }; }
  };

  // Messages coming in. A revoke means the PC removed this phone: forget the pairing.
  const deliver = message => {
    if (!message || typeof message !== 'object' || typeof message.type !== 'string') return;
    if (message.type === 'revoke') { forget('revoked'); return; }
    tell(hooks.message, message);
  };
  const forget = reason => {
    generation++;
    if (pendingPair) { pendingPair.resolve(false); pendingPair = null; }
    cancelScan = null;
    if (link && link !== pcLink) { try { link.close(); } catch (error) {} }
    link = null;
    closePcLink();
    const wasDemo = pairing && pairing.demo;
    pairing = null;
    write(null);
    if (!wasDemo && window.CapriRelay) window.CapriRelay.clear();
    setState('unpaired', Object.assign({ demo: false, native: false, pc: '', code: '', reason: reason || '', pairReason: '', viaPhone: false, pairedAt: 0 }, pcSnapshot()));
  };
  const revokePassive = () => {
    closePcLink();
    write(null);
    if (window.CapriRelay) window.CapriRelay.clear();
    if (pairing && pairing.native) {
      pairing.pc = '';
      pairing.pairedAt = 0;
      setState(state, Object.assign({ pc: '', pairedAt: 0 }, pcSnapshot()));
    }
  };

  const openPcLink = (value, options = {}) => {
    closePcLink();
    const mine = window.CapriRelay.link({ relay: relayUrl(), name: deviceName });
    pcLink = mine;
    const myGen = ++pcGeneration;
    const room = value.scan && value.scan.room;
    let waiting = !!room;
    let committing = null;
    pcState = 'connecting';
    pcMeta = { pc: value.pc || '', pairedAt: value.pairedAt || 0, features: [], reason: '', online: false, replaced: false };
    const failed = reason => {
      if (pcLink !== mine || myGen !== pcGeneration) return;
      if (link === mine) {
        cancelScan = null;
        if (waiting && options.previous) openPairing(options.previous, { pairReason: reason });
        else forget(reason);
      } else {
        revokePassive();
      }
    };
    if (waiting && !options.passive) cancelScan = () => failed('');
    try {
      mine.open(value, {
        state: (next, extra) => {
          const apply = () => {
            if (pcLink !== mine || myGen !== pcGeneration) return;
            pcState = next;
            const nextInfo = extra || {};
            if (typeof nextInfo.pc === 'string' && nextInfo.pc) pcMeta.pc = nextInfo.pc;
            if (Array.isArray(nextInfo.features)) pcMeta.features = nextInfo.features;
            if (typeof nextInfo.reason === 'string') pcMeta.reason = nextInfo.reason;
            else if (next === 'connected' || next === 'connecting') pcMeta.reason = '';
            pcMeta.online = next === 'connected';
            pcMeta.replaced = next === 'offline' && pcMeta.reason === 'replaced';
            if (link === mine) {
              setState(next, Object.assign({}, nextInfo, pcSnapshot()));
            } else if (pairing && pairing.native) {
              const patch = pcSnapshot();
              if (pcMeta.pc) { pairing.pc = pcMeta.pc; patch.pc = pcMeta.pc; }
              if (pcMeta.pairedAt) { pairing.pairedAt = pcMeta.pairedAt; patch.pairedAt = pcMeta.pairedAt; }
              setState(state, patch);
            }
          };
          if (committing) committing.then(apply);
          else apply();
        },
        message: message => {
          if (pcLink !== mine || myGen !== pcGeneration) return;
          if (link === mine) { deliver(message); return; }
          if (!message || typeof message !== 'object' || typeof message.type !== 'string') return;
          if (message.type === 'revoke') { revokePassive(); return; }
          if (message.type === 'brain.state' || message.type === 'brain.note') tell(hooks.message, message);
        },
        forget: failed,
        paired: pc => {
          if (pcLink !== mine || myGen !== pcGeneration || !pairing) return;
          committing = storedDevice().then(record => {
            if (pcLink !== mine || myGen !== pcGeneration || !pairing) return;
            if (!record || record.room !== room || options.oldDevice && record.device === options.oldDevice.device) { failed('ended'); return; }
            waiting = false;
            cancelScan = null;
            pairing.pc = pc || pairing.pc;
            pairing.allowed = true;
            pairing.pairedAt = record.pairedAt || Date.now();
            delete pairing.scan;
            delete pairing.viaPhone;
            keep(pairing);
            pcMeta.pc = pairing.pc;
            pcMeta.pairedAt = pairing.pairedAt;
            info = Object.assign({}, info, { pc: pairing.pc, pairedAt: pairing.pairedAt });
          });
        }
      });
    } catch (error) { failed('network'); return null; }
    return mine;
  };

  const ensurePassivePcLink = (saved, run) => {
    if (!saved || saved.demo || !window.CapriRelay || pcLink) return;
    storedDevice().then(record => {
      if (run !== generation || !pairing || !pairing.native || pcLink) return;
      if (!record || !record.room || !record.device || !record.token || !record.key) return;
      openPcLink({ device: true, pc: record.pc || saved.pc || '', pairedAt: record.pairedAt || saved.pairedAt || 0, allowed: true }, { passive: true });
    });
  };

  const openPairing = (value, options = {}) => {
    if (link && link !== pcLink) { try { link.close(); } catch (error) {} }
    link = null;
    cancelScan = null;
    pairing = value;
    const pairReason = options.pairReason || '';
    if (!pairing) { closePcLink(); setState('unpaired', Object.assign({ demo: false, native: false, pc: '', code: '', reason: '', pairReason, viaPhone: false, pairedAt: 0 }, pcSnapshot())); return false; }
    const native = window.CapriNative;
    // A build without the relay link (the demo preview) can only run the demo.
    if (!pairing.demo && !pairing.native && !window.CapriRelay) { closePcLink(); setState('offline', Object.assign({ pc: options.previous ? options.previous.pc : pairing.pc, reason: 'network', pairReason }, pcSnapshot())); return false; }
    if (pairing.demo) { closePcLink(); keep(pairing); }
    if (!pairing.demo && !pairing.native) {
      info = Object.assign({}, info, { features: [], demo: false, native: false, pc: pairing.pc || '', pairedAt: pairing.pairedAt || Date.now(), code: '', reason: '', pairReason, viaPhone: !!options.viaPhone }, pcSnapshot());
      if (pcLink && !pairing.scan) {
        link = pcLink;
        if (pcState === 'offline' && pcMeta.reason === 'replaced') {
          setState('connecting', Object.assign({ pc: pcMeta.pc || pairing.pc || '', pairedAt: pcMeta.pairedAt || pairing.pairedAt || 0, features: [], reason: '' }, pcSnapshot()));
          pcLink.retry();
        } else {
          setState(pcState, Object.assign({ pc: pcMeta.pc || pairing.pc || '', pairedAt: pcMeta.pairedAt || pairing.pairedAt || 0, features: pcMeta.features || [], reason: pcMeta.reason || '' }, pcSnapshot()));
        }
        return false;
      }
      link = openPcLink(pairing, options);
      return !!(pairing.scan && pairing.scan.room && link);
    }
    info = Object.assign({}, info, { features: [], demo: !!pairing.demo, native: !!pairing.native, pc: pairing.pc || '', pairedAt: pairing.native ? pairing.pairedAt : pairing.pairedAt || Date.now(), code: '', reason: '', pairReason, viaPhone: !!options.viaPhone }, pcSnapshot());
    link = pairing.native ? native.link() : window.CapriDemo.link();
    const mine = link;
    try {
      link.open(pairing, {
        state: (next, extra) => { if (link === mine) setState(next, Object.assign({}, extra || {}, pcSnapshot())); },
        message: message => { if (link === mine) deliver(message); },
        forget: reason => { if (link === mine) forget(reason); },
        paired: () => {}
      });
    } catch (error) { if (link === mine) forget('network'); return false; }
    if (pairing.native && options.saved) ensurePassivePcLink(options.saved, generation);
    return false;
  };

  const connect = async (options = {}) => {
    const run = ++generation;
    if (pendingPair) { pendingPair.resolve(false); pendingPair = null; }
    let scanned = options.demo ? null : fromFragment(options.fragment);
    const bad = scanned && scanned.bad;
    if (bad) {
      scanned = null;
      if (link) { setState(state, { pairReason: 'bad-link' }); return false; }
    }
    let saved = read(), record = null;
    if (scanned || bad) {
      record = await storedDevice();
      if (run !== generation) return false;
      saved = savedPairing(record);
      // A link for another PC asks first. The demo isn't a PC worth keeping.
      if (scanned && saved && !saved.demo && (!record || record.room !== scanned.scan.room)) {
        if (link && link !== pcLink) { try { link.close(); } catch (error) {} link = null; }
        cancelScan = null;
        pairing = saved;
        const decision = new Promise(resolve => { pendingPair = { resolve }; });
        setState('confirming', Object.assign({ features: [], demo: !!saved.demo, native: false, pc: saved.pc || record && record.pc || '', pairedAt: saved.pairedAt || 0, code: '', reason: '', pairReason: '', viaPhone: false }, pcSnapshot()));
        const proceed = await decision;
        if (run !== generation) return false;
        if (!proceed) {
          const own = window.CapriNative && window.CapriNative.on() ? { native: true, pc: saved.pc || '', pairedAt: saved.pairedAt || 0 } : null;
          openPairing(own || saved, { saved });
          return false;
        }
      }
    }
    const native = window.CapriNative;
    if (native && (scanned || options.demo)) native.use('pc');
    const own = native && native.on() && !scanned && !options.demo ? { native: true, pc: saved && saved.allowed ? saved.pc : '', pairedAt: saved && saved.allowed ? saved.pairedAt : 0 } : null;
    const value = options.demo ? { demo: true, pc: 'Demo PC', pairedAt: Date.now(), allowed: !!options.instant } : scanned || own || saved;
    return openPairing(value, { previous: scanned ? saved : null, oldDevice: record, pairReason: bad ? 'bad-link' : '', viaPhone: !!(scanned && scanned.viaPhone && !(saved && !saved.demo)), saved });
  };

  // Unpairing tells the PC to forget this phone too (a revoke from the phone), then forgets it here.
  const unpair = () => {
    // On this phone's own brain, Unpair forgets the PC it was paired with and she stays here.
    if (pairing && pairing.native) {
      const was = read();
      if (pcLink && pcState === 'connected') { try { pcLink.send({ type: 'revoke' }); } catch (error) {} }
      closePcLink();
      write(null);
      if (window.CapriRelay && !(was && was.demo)) window.CapriRelay.clear();
      pairing.pc = '';
      pairing.pairedAt = 0;
      setState(state, Object.assign({ pc: '', pairedAt: 0 }, pcSnapshot()));
      return;
    }
    if (link && state === 'connected') { try { link.send({ type: 'revoke' }); } catch (error) {} }
    forget('');
  };

  window.CapriRemote = {
    connect,
    storedPairing: async () => { const record = await storedDevice(); const saved = read(); return record ? { room: record.room, pc: record.pc } : saved && !saved.demo ? saved : null; },
    confirmPairing: yes => { if (pendingPair) { const next = pendingPair; pendingPair = null; next.resolve(yes === true); } },
    cancelPairing: () => { if (cancelScan) cancelScan(); else unpair(); },
    unpair,
    send: (type, body) => state === 'connected' && link ? link.send(Object.assign({}, body, { type })) !== false : false,
    sendPc: (type, body) => pcLink && pcState === 'connected' ? pcLink.send(Object.assign({}, body, { type })) !== false : false,
    retry: () => { if (link && link.retry) link.retry(); else connect(); },
    // 'phone' runs her on this phone with its own key (native.js), 'pc' goes back to the PC this phone was paired with.
    use: mode => { if (window.CapriNative) window.CapriNative.use(mode); connect(); },
    onMessage: fn => { hooks.message.add(fn); return () => hooks.message.delete(fn); },
    onState: fn => { hooks.state.add(fn); fn(state, info); return () => hooks.state.delete(fn); },
    // Demo only: step the stand-in through each link state, so every screen can be seen without a PC, and tap its Allow.
    simulate: name => { if (link && link.simulate) link.simulate(name); },
    allow: () => { if (link && link.allow) link.allow(); },
    device: deviceName,
    get state() { return state; },
    get info() { return info; }
  };
})();
