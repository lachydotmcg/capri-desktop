// Blueprints, the shared core: a graph's format, its runner and the node catalog, for every page that
// runs graphs. Pages are states (by priority, the last the normal one) and functions, with typed variables and
// events. The host gives its own nodes through addNode, its senses and hooks, and its older forms through addUpgrade.

export const TYPES = ['number', 'true/false', 'text', 'place', 'creature', 'item', 'list'];
// A run's most nodes a frame with no Wait before it counts as looping, and the most runs one brain keeps going.
export const RUN_STEPS = 400, RUN_MOST = 32;
export const CAPTURE_SECONDS = 300;
const BLANK = { number: 0, 'true/false': false, text: '', place: null, creature: null, item: '', list: [] };
export const blankOf = t => (t === 'list' ? [] : BLANK[t] != null ? BLANK[t] : null);
export const X = ['', 'exec'];

// Settings rows: num (a number, its unit, a clamp pair when asked), text, yes (yes or no), pick (one of a list, or of
// what the graph or world offers: states, variables, functions, events, clips, joints, blocks), parts (added by +).
export const num = (key, def, unit, more) => Object.assign({ key, type: 'number', def, unit }, more || {});
export const text = (key, def) => ({ key, type: 'text', def });
export const yes = (key, def) => ({ key, type: 'true/false', def });
export const pick = (key, from, def) => ({ key, type: 'pick', from, def });

// Lengths (818): mc a mini cube and c a cube, 16mc to 1c, as g to kg. Shown in mc under 1c when whole mc, else in c;
// typed with either unit, or bare in the field's own unit. lenRead gives NaN for what is not a length.
export const MC_PER_C = 16;
export function lenText(v, unit) {
  const c = unit === 'mc' ? v / MC_PER_C : v, mc = Math.round(c * MC_PER_C * 1000) / 1000;
  return Math.abs(c) < 1 && Number.isInteger(mc) ? mc + 'mc' : Math.round(c * 100) / 100 + 'c';
}
export function lenRead(t, unit) {
  const m = /^\s*(-?\d+(?:\.\d+)?|-?\.\d+)\s*(mc|c)?\s*$/i.exec(String(t)); if (!m) return NaN;
  const u = (m[2] || unit).toLowerCase(), c = parseFloat(m[1]) / (u === 'mc' ? MC_PER_C : 1);
  return unit === 'mc' ? c * MC_PER_C : c;
}
const isLen = s => s && (s.unit === 'c' || s.unit === 'mc');
export { isLen };

// ---- what places and creatures read as ----
export const isPlace = v => Array.isArray(v) && v.length === 3 && v.every(Number.isFinite);
export const placeOf = (c, v) => (isPlace(v) ? v : v != null && v !== '' ? c.host.pos(v) : null);
export const dist = (a, b) => (a && b ? Math.hypot(a[0] - b[0], a[1] - b[1], a[2] - b[2]) : Infinity);
export const flat = (a, b) => (a && b ? Math.hypot(a[0] - b[0], a[2] - b[2]) : Infinity);
export const shown = v => (v == null ? 'none' : isPlace(v) ? v.map(n => Math.round(n * 10) / 10).join(', ') : Array.isArray(v) ? v.length + (v.length === 1 ? ' item' : ' items')
  : typeof v === 'boolean' ? (v ? 'true' : 'false') : typeof v === 'number' ? String(Math.round(v * 100) / 100) : String(v));

// ---- the node definitions ----
export const NODES = {};
// A node added to the catalog, at the end or before the one named, so a host's nodes list among the built-in ones.
export function addNode(type, def, before) {
  const made = Object.assign({ type, ins: [], outs: [], input: [], set: [] }, def);
  if (!before || !NODES[before] || type === before) { NODES[type] = made; return made; }
  const all = Object.entries(NODES).filter(([t]) => t !== type);
  for (const t of Object.keys(NODES)) delete NODES[t];
  for (const [t, d] of all) { if (t === before) NODES[type] = made; NODES[t] = d; }
  return made;
}
const N = (type, def) => addNode(type, def);
// The order the catalog's groups list in.
export const GROUPS = ['Events', 'States', 'Flow', 'Actions', 'Body', 'Values', 'Variables', 'Lists', 'Functions'];

// Events: each starts a run at its out when its sense fires. A host's event may give sense (each tick, edge: fires
// once as a thing comes in, again only after it has gone) and takes (what an event sent gives its outs, none to skip).
N('start', { group: 'Events', title: 'On start', kind: 'event', outs: [X], event: 'start' });
N('tick', { group: 'Events', title: 'Every tick', kind: 'event', outs: [X, ['seconds', 'number']], event: 'tick', sub: 'every frame' });
N('timer', { group: 'Events', title: 'Timer', kind: 'event', outs: [X], set: [num('every', 2, 's', { min: 0.1 })], event: 'timer' });
N('custom', { group: 'Events', title: 'Custom event', kind: 'event', outs: [X, ['by', 'creature'], ['value', 'any']], input: ['by', 'value'], set: [pick('event', 'events', '')], event: 'custom',
  takes: (d, s) => (d.name !== s('event') ? null : { by: d.by, value: d.value }) });

// States: a state page starts at its State node, runs its loop while it holds, and goes back to the normal (last)
// state when its timer runs out or its flag clears.
N('state', { group: 'States', title: 'State', kind: 'state', outs: [X, ['time in', 'number']], input: ['time in'],
  set: [yes('loop', true), num('timer', 0, 's', { min: 0 }), pick('flag', 'vars', '')], fixed: true });
N('enter', { group: 'States', title: 'Enter state', kind: 'state', ins: [X], outs: [X, ['entered', 'true/false']], input: ['entered'],
  set: [pick('state', 'states', ''), num('timer', 0, 's', { min: 0 })],
  run(c) { const ok = c.brain.enter(c.set('state'), c.set('timer')); c.out({ entered: ok }); c.seen('entered', ok); return ''; } });

// Flow.
// Branch, by its kind: If goes out true or false; Selection takes one value and goes out the option whose match it
// equals (case aside); Conditions gives each option its own test (If one input, And all of its inputs, Or any) and
// goes out the first that holds. None: out Else. Options are added with +, up to 8.
export const BRANCH_KINDS = ['If', 'Selection', 'Conditions'], BRANCH_MOST = 8, JOINS = ['If', 'And', 'Or'];
const optsOf = n => Math.max(1, Math.min(BRANCH_MOST, Math.round(n.set.options || 2)));
const branchKind = pick('kind', BRANCH_KINDS, 'If');
const listed = n => n.set.kind === 'Selection' || n.set.kind === 'Conditions';
const joinOf = (n, i) => (JOINS.includes(n.set['opt' + i + ' joins']) ? n.set['opt' + i + ' joins'] : 'If');
const widthOf = (n, i) => (joinOf(n, i) === 'If' ? 1 : Math.max(2, Math.min(8, Math.round(n.set['opt' + i + ' inputs'] || 2))));
// One option's in pins: opt2 alone for an If, opt2 a, opt2 b and on for And and Or.
const testPins = (n, i) => (joinOf(n, i) === 'If' ? [['opt' + i, 'true/false']] : Array.from({ length: widthOf(n, i) }, (_, k) => ['opt' + i + ' ' + 'abcdefgh'[k], 'true/false']));
N('branch', { group: 'Flow', title: 'Branch', kind: 'flow', ins: [X, ['if', 'true/false']], outs: [['true', 'exec'], ['false', 'exec']], set: [branchKind],
  sets: n => [branchKind].concat(...Array.from({ length: listed(n) ? optsOf(n) : 0 }, (_, i) => (n.set.kind === 'Selection' ? [text('opt' + (i + 1), '')]
    : [pick('opt' + (i + 1) + ' joins', JOINS, 'If')].concat(joinOf(n, i + 1) === 'If' ? [] : [num('opt' + (i + 1) + ' inputs', 2, null, { min: 2, max: 8, whole: true })])))),
  pins: n => (!listed(n) ? {} : { ins: n.set.kind === 'Selection' ? [X, ['value', 'any']] : [X].concat(...Array.from({ length: optsOf(n) }, (_, i) => testPins(n, i + 1))),
    outs: Array.from({ length: optsOf(n) }, (_, i) => ['opt' + (i + 1), 'exec']).concat([['else', 'exec']]) }),
  more: n => (listed(n) && optsOf(n) < BRANCH_MOST ? '+ option' : ''), grow: n => { n.set.options = optsOf(n) + 1; },
  run(c) {
    const kind = c.set('kind');
    if (kind !== 'Selection' && kind !== 'Conditions') return c.in('if') ? 'true' : 'false';
    if (kind === 'Conditions') {
      for (let i = 1; i <= optsOf(c.node); i++) {
        const got = testPins(c.node, i).map(p => !!c.in(p[0])), join = joinOf(c.node, i);
        if (join === 'And' ? got.every(Boolean) : got.some(Boolean)) return 'opt' + i;
      }
      return 'else';
    }
    const v = String(c.in('value') == null ? '' : c.in('value')).trim().toLowerCase();
    for (let i = 1; i <= optsOf(c.node); i++) { const m = String(c.set('opt' + i) || '').trim().toLowerCase(); if (m && m === v) return 'opt' + i; }
    return 'else';
  } });
N('sequence', { group: 'Flow', title: 'Sequence', kind: 'flow', ins: [X], set: [num('steps', 2, null, { min: 1, max: 8, whole: true })],
  pins: n => ({ outs: Array.from({ length: Math.max(1, Math.min(8, Math.round(n.set.steps || 2))) }, (_, i) => ['then ' + (i + 1), 'exec']) }),
  run(c) { return { loop: { n: c.pins().outs.length, at: i => 'then ' + (i + 1) } }; } });
N('loop', { group: 'Flow', title: 'Loop', kind: 'flow', ins: [X, ['times', 'number']], outs: [['body', 'exec'], ['index', 'number'], ['done', 'exec']], input: ['times'],
  set: [num('times', 3, null, { min: 0, whole: true })], run(c) { const n = Math.max(0, Math.floor(c.in('times') || 0)); return { loop: { n, at: i => (c.out({ index: i }), 'body'), done: 'done' } }; } });
N('foreach', { group: 'Flow', title: 'For each', kind: 'flow', ins: [X, ['list', 'list']], outs: [['body', 'exec'], ['item', 'any'], ['index', 'number'], ['done', 'exec']], input: ['list'],
  run(c) { const l = (c.in('list') || []).slice(); return { loop: { n: l.length, at: i => (c.out({ item: l[i], index: i }), 'body'), done: 'done' } }; } });
N('random', { group: 'Flow', title: 'Random', kind: 'flow', ins: [X], set: [num('ways', 2, null, { min: 1, max: 8, whole: true })],
  pins: n => ({ outs: Array.from({ length: Math.max(1, Math.min(8, Math.round(n.set.ways || 2))) }, (_, i) => ['way ' + (i + 1), 'exec']) }),
  run(c) { const n = c.pins().outs.length, i = Math.floor(c.brain.rand() * n); c.seen('picked', 'way ' + (i + 1)); return 'way ' + (i + 1); }, input: ['picked'] });
N('wait', { group: 'Flow', title: 'Wait', kind: 'flow', ins: [X], outs: [X], input: ['left'], set: [num('for', 1, 's', { min: 0 })],
  run(c) { const until = c.brain.time + (c.set('for') || 0); return { until, wait: () => { c.seen('left', Math.max(0, until - c.brain.time)); return c.brain.time >= until ? '' : false; } }; } });

// Values.
N('maths', { group: 'Values', title: 'Maths', kind: 'value', ins: [['a', 'number'], ['b', 'number']], outs: [['', 'number']], input: ['a', 'b'],
  set: [pick('op', ['+', '-', 'x', '/', 'min', 'max'], '+'), num('a', 0), num('b', 0)],
  value(c) { const a = +c.in('a') || 0, b = +c.in('b') || 0; return { '+': a + b, '-': a - b, x: a * b, '/': b ? a / b : 0, min: Math.min(a, b), max: Math.max(a, b) }[c.set('op')] || 0; } });
N('compare', { group: 'Values', title: 'Compare', kind: 'value', ins: [['a', 'any'], ['b', 'any']], outs: [['', 'true/false']], input: ['a', 'b'],
  set: [pick('op', ['<', '>', '=', 'not =', '<=', '>='], '<'), num('b', 0)],
  value(c) { const a = c.in('a'), b = c.in('b'), op = c.set('op'); return op === '=' ? shown(a) === shown(b) : op === 'not =' ? shown(a) !== shown(b) : op === '<' ? a < b : op === '>' ? a > b : op === '<=' ? a <= b : a >= b; } });
N('and', { group: 'Values', title: 'and', kind: 'value', ins: [['a', 'true/false'], ['b', 'true/false']], outs: [['', 'true/false']], value: c => !!c.in('a') && !!c.in('b') });
N('or', { group: 'Values', title: 'or', kind: 'value', ins: [['a', 'true/false'], ['b', 'true/false']], outs: [['', 'true/false']], value: c => !!c.in('a') || !!c.in('b') });
N('not', { group: 'Values', title: 'not', kind: 'value', ins: [['a', 'true/false']], outs: [['', 'true/false']], value: c => !c.in('a') });
N('rand', { group: 'Values', title: 'Random in range', kind: 'value', ins: [['min', 'number'], ['max', 'number']], outs: [['', 'number']], input: ['got'],
  set: [num('min', 0), num('max', 1), yes('whole', false)],
  value(c) { const lo = +c.in('min') || 0, hi = +c.in('max') || 0, v = c.set('whole') ? Math.floor(lo + c.brain.rand() * (hi - lo + 1)) : lo + c.brain.rand() * (hi - lo); c.seen('got', v); return v; } });
N('textval', { group: 'Values', title: 'Text', kind: 'value', outs: [['', 'text']], set: [text('text', '')], value: c => c.set('text') });
N('numval', { group: 'Values', title: 'Number', kind: 'value', outs: [['', 'number']], set: [num('value', 0)], value: c => c.set('value') });

// Variables: get and set, typed by the variable picked.
const varType = (n, g) => { const v = (g.vars || []).find(x => x.name === n.set.var); return v ? v.type : 'any'; };
N('get', { group: 'Variables', title: 'Get', kind: 'var', set: [pick('var', 'vars', '')], pins: (n, g) => ({ outs: [['', varType(n, g)]] }), titleOf: n => n.set.var || 'Get',
  value: c => c.brain.vars.get(c.set('var')) });
N('set', { group: 'Variables', title: 'Set variable', kind: 'var', set: [pick('var', 'vars', '')], input: ['value'],
  pins: (n, g) => ({ ins: [X, ['value', varType(n, g)]], outs: [X, ['', varType(n, g)]] }),
  run(c) { const v = c.in('value'); c.brain.setVar(c.set('var'), v); c.out({ '': v }); c.seen('value', v); return ''; } });

// Lists.
N('listadd', { group: 'Lists', title: 'Add', kind: 'value', ins: [X, ['list', 'list'], ['item', 'any']], outs: [X, ['list', 'list']], input: ['list', 'item'],
  run(c) { const l = (c.in('list') || []).concat([c.in('item')]); c.out({ list: l }); return ''; } });
N('listremove', { group: 'Lists', title: 'Remove', kind: 'value', ins: [X, ['list', 'list'], ['item', 'any']], outs: [X, ['list', 'list']], input: ['list', 'item'],
  run(c) { const it = shown(c.in('item')), l = (c.in('list') || []).filter(v => shown(v) !== it); c.out({ list: l }); return ''; } });
N('count', { group: 'Lists', title: 'Count', kind: 'value', ins: [['list', 'list']], outs: [['', 'number']], value: c => (c.in('list') || []).length });
N('itemat', { group: 'Lists', title: 'Item at', kind: 'value', ins: [['list', 'list'], ['index', 'number']], outs: [['', 'any']], set: [num('index', 0, null, { whole: true })],
  value: c => (c.in('list') || [])[Math.floor(c.in('index') || 0)] });

// Functions: a page of its own with Inputs and Outputs; a Call runs it and comes back with its outputs.
N('fnin', { group: 'Functions', title: 'Inputs', kind: 'function', fixed: true, pins: (n, g, page) => ({ outs: [X].concat((page && page.ins) || []) }) });
N('fnout', { group: 'Functions', title: 'Outputs', kind: 'function', fixed: true, pins: (n, g, page) => ({ ins: [X].concat((page && page.outs) || []) }),
  run(c) { return { back: true }; } });
const fnPage = (n, g) => (g.pages || []).find(p => p.kind === 'function' && p.name === n.set.fn);
N('callfn', { group: 'Functions', title: 'Call', kind: 'function', set: [pick('fn', 'functions', '')], titleOf: n => n.set.fn || 'Call',
  pins: (n, g) => { const p = fnPage(n, g); return { ins: [X].concat((p && p.ins) || []), outs: [X].concat((p && p.outs) || []) }; },
  run(c) { return { call: c.set('fn') }; } });

// ---- running a graph on a creature ----
// host: pos(id), creatures() as { id, kind, at }, brainOf(id), kindOf(id), and what its own nodes call.
export function makeBrain(graph, host, self) {
  upgradeGraph(graph);
  const b = {
    graph, self, time: 0, vars: new Map(), state: null, stateAt: 0, stateTimer: 0, threads: [], seen: new Map(), lastOut: new Map(),
    paused: false, steps: 0, home: (host.pos(self) || [0, 0, 0]).slice(), edges: new Map(), timers: new Map(), started: false, said: null, seed: 1 + (self * 7919 || 1),
    running: new Set(), looped: new Set(), log: [],
  };
  for (const v of graph.vars || []) b.vars.set(v.name, v.value != null ? JSON.parse(JSON.stringify(v.value)) : blankOf(v.type));
  const pages = () => graph.pages || [];
  const states = () => pages().filter(p => p.kind === 'state');
  const nodeOf = (page, id) => page.nodes.find(n => n.id === id);
  const defOf = n => NODES[n.type];
  const byId = id => { for (const p of pages()) { const n = nodeOf(p, id); if (n) return n; } return null; };
  b.rand = () => { b.seed = (b.seed * 16807) % 2147483647; return (b.seed - 1) / 2147483646; };
  b.setVar = (name, v) => { if (b.vars.has(name)) b.vars.set(name, v); };
  b.pinsOf = (n, page) => pinsOf(n, graph, page);
  // What a node took in, shown live on its box. With the box's capture switch on and this creature picked for capture
  // (at most ten at once, kept by the host), each new value is also kept with its time, newest first, for the last five
  // minutes only; nothing is kept otherwise.
  b.logs = new Map(); b.captured = false;
  function see(n, k, v) {
    const m = b.seen.get(n.id) || {}; m[k] = v; b.seen.set(n.id, m);
    if (!n.capture || !b.captured) return;
    const log = b.logs.get(n.id) || [], s = shown(v);
    if (!log.some(e => e.k === k) || log.find(e => e.k === k).v !== s) log.unshift({ t: b.time, k, v: s });
    b.logs.set(n.id, trim(log));
  }
  const trim = log => { while (log.length && (b.time - log[log.length - 1].t > CAPTURE_SECONDS || log.length > 2000)) log.pop(); return log; };
  b.logOf = n => { if (!n.capture || !b.captured) { b.logs.delete(n.id); return []; } return trim(b.logs.get(n.id) || []); };

  // A context for one node in one run: its inputs (wired, or its setting of the same name), settings, outputs.
  function ctx(t, page, n, depth = 0) {
    const c = {
      brain: b, host, self, node: n, page,
      set: k => { const v = n.set[k]; if (v != null) return v; const s = setsOf(n).find(x => x.key === k); return s ? s.def : null; },
      seen: (k, v) => see(n, k, v),
      out: o => { const m = Object.assign({}, (t && t.out.get(n.id)) || {}, o); if (t) t.out.set(n.id, m); b.lastOut.set(n.id, m); },
      pins: () => b.pinsOf(n, page),
      in(k) {
        const w = page.wires.find(w => w.to[0] === n.id && w.to[1] === k);
        const v = w ? valueOf(t, page, w.from[0], w.from[1], depth + 1) : c.set(k);
        if (defOf(n).input.includes(k)) c.seen(k, v);
        return v;
      },
    };
    return c;
  }
  function valueOf(t, page, id, pin, depth) {
    if (depth > 64) return null;
    const n = nodeOf(page, id); if (!n) return null;
    const def = defOf(n);
    if (def.value) { try { return def.value(ctx(t, page, n, depth), pin); } catch (e) { return null; } }
    const o = (t && t.out.get(id)) || b.lastOut.get(id) || {};
    return o[pin];
  }
  const next = (page, id, pin) => { const w = page.wires.find(w => w.from[0] === id && w.from[1] === pin); return w ? w.to[0] : null; };

  // A run: where it is, the values its nodes gave, the loops it is inside, the calls it is in.
  // At most RUN_MOST runs alive at once; past that a new one is dropped and the log told.
  function start(page, id, pin, out, state) {
    const t = { page, at: next(page, id, pin), out: new Map(out || []), loops: [], calls: [], wait: null, state: state || null };
    if (t.at != null) { if (b.threads.filter(x => !x.done).length >= RUN_MOST) { t.done = true; logLine('dropped: ' + RUN_MOST + ' runs going'); } else b.threads.push(t); }
    return t;
  }
  function logLine(line) { if (b.log[b.log.length - 1] !== line) b.log.push(line); if (b.log.length > 50) b.log.splice(0, b.log.length - 50); }
  // One node of a run; false when the run has stopped (ended, or waiting).
  function stepRun(t) {
    if (t.wait) {
      const r = t.wait(); if (r === false) return false;
      t.wait = null; t.until = null; return follow(t, r);
    }
    if (t.at == null) return ended(t);
    const n = nodeOf(t.page, t.at); if (!n) { t.at = null; return ended(t); }
    const def = defOf(n);
    b.running.add(n.id);
    let r = '';
    try { r = def.run ? def.run(ctx(t, t.page, n)) : ''; } catch (e) { b.log.push(def.title + ': ' + e.message); r = null; }
    if (r && typeof r === 'object') {
      if (r.spawn) for (const p of r.spawn) { const s = start(t.page, n.id, p, t.out, t.state); s.calls = t.calls.slice(); }
      if (r.wait) { t.cur = n.id; t.wait = r.wait; t.until = r.until; return false; }
      if (r.loop) { t.loops.push({ id: n.id, i: 0, page: t.page, l: r.loop }); return loopOn(t); }
      if (r.call) return callIn(t, n, r.call);
      if (r.back) return callBack(t, n);
    }
    t.cur = n.id;
    return follow(t, r);
  }
  function follow(t, pin) {
    if (pin == null) { t.at = null; return ended(t); }
    t.at = next(t.page, t.cur, pin);
    return t.at == null ? ended(t) : true;
  }
  // The end of a chain: back into the loop it is inside, or the run is over.
  function ended(t) {
    const top = t.loops[t.loops.length - 1];
    if (top && top.page === t.page) { top.i++; return loopOn(t); }
    t.done = true; return false;
  }
  function loopOn(t) {
    const top = t.loops[t.loops.length - 1];
    t.cur = top.id;
    if (top.i < top.l.n) { const pin = top.l.at(top.i); t.at = next(t.page, top.id, pin); return t.at == null ? ended(t) : true; }
    t.loops.pop();
    return top.l.done ? follow(t, top.l.done) : ended(t);
  }
  function callIn(t, n, name) {
    const page = pages().find(p => p.kind === 'function' && p.name === name);
    const fin = page && page.nodes.find(x => x.type === 'fnin');
    if (!fin) { t.cur = n.id; return follow(t, ''); }
    const c = ctx(t, t.page, n), vals = {};
    for (const [k] of page.ins || []) vals[k] = c.in(k);
    t.calls.push({ page: t.page, id: n.id, out: t.out, loops: t.loops });
    t.page = page; t.out = new Map([[fin.id, vals]]); t.loops = []; t.cur = fin.id;
    b.lastOut.set(fin.id, vals);
    return follow(t, '');
  }
  function callBack(t, n) {
    const c = ctx(t, t.page, n), vals = {};
    for (const [k] of t.page.outs || []) vals[k] = c.in(k);
    const back = t.calls.pop();
    if (!back) { t.done = true; return false; }
    t.page = back.page; t.out = back.out; t.loops = back.loops;
    t.out.set(back.id, vals); b.lastOut.set(back.id, vals); t.cur = back.id;
    return follow(t, '');
  }

  // States: a higher one (earlier in the list) or the same takes over; back to the normal (last) one when its timer
  // runs out or its flag clears.
  b.enter = (name, timer) => {
    const list = states(), i = list.findIndex(p => p.name === name), cur = list.findIndex(p => p.name === b.state);
    if (i < 0 || (cur >= 0 && i > cur)) return false;
    switchTo(list[i], timer);
    return true;
  };
  function switchTo(page, timer) {
    for (const t of b.threads) if (t.state) t.done = true;
    b.threads = b.threads.filter(t => !t.state);
    b.state = page ? page.name : null; b.stateAt = b.time;
    const head = page && page.nodes.find(n => n.type === 'state');
    b.stateTimer = timer > 0 ? timer : head ? +head.set.timer || 0 : 0;
    if (head) { const t = start(page, head.id, '', [[head.id, { 'time in': 0 }]], page.name); t.cur = head.id; }
    b.restarted = b.time;
  }
  function stateTick() {
    const list = states(); if (!list.length) return;
    const page = list.find(p => p.name === b.state), normal = list[list.length - 1];
    if (!page) { switchTo(normal); return; }
    const head = page.nodes.find(n => n.type === 'state');
    if (head) { b.lastOut.set(head.id, { 'time in': b.time - b.stateAt }); see(head, 'time in', b.time - b.stateAt); }
    if (page !== normal) {
      const flag = head && head.set.flag;
      if ((b.stateTimer > 0 && b.time - b.stateAt >= b.stateTimer) || (flag && !truthy(b.vars.get(flag)))) { switchTo(normal); return; }
    }
    // A loop starts again once its run has ended, at most once a tick.
    if (!b.threads.some(t => t.state === page.name) && head && head.set.loop !== false && b.restarted !== b.time) {
      const t = start(page, head.id, '', [], page.name); t.cur = head.id; b.restarted = b.time;
    }
  }
  const truthy = v => !(v == null || v === false || v === 0 || v === '' || (Array.isArray(v) && !v.length));

  // Events: every event node whose sense fires starts a run with what it sensed.
  function fire(page, n, out) { if (b.woke) b.woke(); b.lastOut.set(n.id, out); for (const k of Object.keys(out)) see(n, k, out[k]); const t = start(page, n.id, '', [[n.id, out]]); t.cur = n.id; return t; }
  const eventNodes = kind => { const out = []; for (const p of pages()) for (const n of p.nodes) if (defOf(n) && defOf(n).event === kind) out.push([p, n]); return out; };
  const sensing = () => Object.values(NODES).filter(d => d.sense);
  const setOf = n => k => { const v = n.set[k]; if (v != null) return v; const s = setsOf(n).find(x => x.key === k); return s ? s.def : null; };
  b.event = (kind, data) => {
    for (const [p, n] of eventNodes(kind)) {
      const d = data || {}, take = defOf(n).takes, out = take ? take(d, setOf(n), { brain: b, host, self }) : d;
      if (out) fire(p, n, out);
    }
  };
  // Sent from this creature: to itself, to the ones in range (allies: the same kind), or to the one wired.
  b.callOut = (name, to, range, one, value) => {
    if (!name) return 0;
    const me = host.pos(self); let n = 0;
    const send = id => { const o = host.brainOf(id); if (!o) return; o.event('call', { name, by: self }); o.event('custom', { name, by: self, value }); n++; };
    if (to === 'self') { b.event('custom', { name, by: self, value }); return 1; }
    if (to === 'the one wired') { if (one != null) send(one); return n; }
    for (const o of host.creatures()) if (o.id !== self && dist(o.at, me) <= range && (to === 'all in range' || o.kind === host.kindOf(self))) send(o.id);
    return n;
  };
  function senses() {
    const me = host.pos(self); if (!me) return;
    const edge = (n, key, on, out) => {
      const was = b.edges.get(n.id) || new Set(), now = new Set(was);
      if (on && !was.has(key)) { now.add(key); fire(...out); } else if (!on) now.delete(key);
      b.edges.set(n.id, now);
    };
    const ask = { brain: b, host, self, me };
    for (const def of sensing()) for (const [p, n] of eventNodes(def.event)) def.sense(Object.assign({ s: setOf(n), edge: (key, on, out) => edge(n, key, on, [p, n, out]) }, ask));
    for (const [p, n] of eventNodes('timer')) { const every = Math.max(0.1, setOf(n)('every')), at = b.timers.get(n.id) || 0; if (b.time - at >= every) { b.timers.set(n.id, b.time); fire(p, n, {}); } }
  }

  // A tick: senses, the state, then every run until it waits (at most a few hundred nodes a run, so a loop with no wait
  // cannot hang the game); paused, nothing moves until Step.
  b.tick = dt => {
    if (b.paused) return;
    b.time += dt; b.running.clear();
    for (const [id, log] of b.logs) if (!b.captured || !(byId(id) || {}).capture || !trim(log).length) b.logs.delete(id);
    if (!b.started) { b.started = true; for (const [p, n] of eventNodes('start')) fire(p, n, {}); }
    for (const [p, n] of eventNodes('tick')) fire(p, n, { seconds: dt });
    senses(); stateTick();
    // A run that went 400 nodes with no Wait is looping: it is stopped, its node marked and the log told.
    for (const t of b.threads.slice()) {
      let k = 0; while (!t.done && k++ < RUN_STEPS && stepRun(t));
      if (t.wait && t.cur != null) b.running.add(t.cur);
      else if (!t.done && k > RUN_STEPS) { t.done = true; const at = t.at != null ? t.at : t.cur; b.looped.add(at); logLine('stopped: looping at ' + ((byId(at) && defOf(byId(at)).title) || at)); }
    }
    b.threads = b.threads.filter(t => !t.done);
  };
  // One node on the first run that can go, the clock moved a sixtieth of a second when every run is waiting.
  b.step = () => {
    b.running.clear();
    if (!b.started) { b.started = true; for (const [p, n] of eventNodes('start')) fire(p, n, {}); }
    if (!b.state) stateTick();
    const t = b.threads.find(t => !t.done && !t.wait) || b.threads.find(t => !t.done);
    if (!t) { b.time += 1 / 60; senses(); stateTick(); return null; }
    if (t.wait) b.time += 1 / 60;
    stepRun(t); if (t.cur != null) b.running.add(t.cur);
    b.threads = b.threads.filter(t => !t.done);
    return t.cur;
  };
  // How long it can go untouched, by its own clock: none while a run goes, a tick or a sense listens, or a loop is to
  // start again; else until its next wait ends, timer is due or state runs out. An event wakes it sooner (woke).
  b.idleFor = () => {
    if (b.paused || !b.started || eventNodes('tick').length || sensing().some(d => eventNodes(d.event).length)) return 0;
    let soon = Infinity;
    for (const t of b.threads) { if (t.done) continue; if (!t.wait || t.until == null) return 0; soon = Math.min(soon, t.until - b.time); }
    const list = states();
    if (list.length) {
      const page = list.find(p => p.name === b.state), head = page && page.nodes.find(n => n.type === 'state');
      if (!page || head && head.set.loop !== false && !b.threads.some(t => t.state === page.name)) return 0;
      if (page !== list[list.length - 1] && b.stateTimer > 0) soon = Math.min(soon, b.stateAt + b.stateTimer - b.time);
    }
    for (const [, n] of eventNodes('timer')) soon = Math.min(soon, Math.max(0.1, setOf(n)('every')) - (b.time - (b.timers.get(n.id) || 0)));
    return Math.max(0, soon);
  };
  // A run from a card (or from one of its ways out), started as an event starts one; for an exposed value pressed.
  b.runAt = (id, pin) => {
    const page = pages().find(p => nodeOf(p, id)); if (!page) return false;
    const t = start(page, id, pin || ''); t.cur = id;
    if (pin == null && !t.done) { t.at = id; if (!b.threads.includes(t)) b.threads.push(t); }
    if (b.woke) b.woke(); return !t.done;
  };
  // What a run from a card would play or go to first, read without running it: Branch cards take the way their
  // inputs give now, any other card its plain way out. { clip } or { state }, or null.
  b.peek = (id, pin) => {
    const page = pages().find(p => nodeOf(p, id)); if (!page) return null;
    let at = pin != null ? next(page, id, pin) : id;
    for (let k = 0; at != null && k < 64; k++) {
      const n = nodeOf(page, at); if (!n) return null;
      if (n.type === 'play') return { clip: setOf(n)('clip') };
      if (n.type === 'gostate') return { state: setOf(n)('state') };
      let way = '';
      if (n.type === 'branch') { try { way = defOf(n).run(ctx(null, page, n)); } catch (e) { return null; } }
      at = next(page, at, way);
    }
    return null;
  };
  b.flags = () => Object.fromEntries([...b.vars].map(([k, v]) => [k, shown(v)]));
  b.nowNode = () => { for (const id of b.running) { const n = byId(id); if (n) return n; } return null; };
  return b;
}

// A node's pins: its own, or the ones its settings and graph give it (a variable's type, a function's inputs).
// A node's settings rows: its own for what it is set to (a Branch's options), else its kind's.
export const setsOf = n => { const def = NODES[n.type]; return def ? (def.sets ? def.sets(n) : def.set) : []; };
export function pinsOf(n, graph, page) {
  const def = NODES[n.type]; if (!def) return { ins: [], outs: [] };
  const more = def.pins ? def.pins(n, graph, page) : {};
  return { ins: more.ins || def.ins, outs: more.outs || def.outs };
}
// Whether a wire may join an out of one type to an in of another.
export const fits = (a, b) => (a === 'exec') === (b === 'exec') && (a === b || a === 'any' || b === 'any');

// A host's older forms brought up to date before the core's own; each gives true when it changed the graph.
const upgrades = [];
export const addUpgrade = f => { upgrades.push(f); };
// An old graph brought up to date: the host's upgrades, then yes / no read as true / false (variables, function pins, a
// Branch's ways out). True when anything changed.
export function upgradeGraph(g) {
  let changed = false;
  for (const f of upgrades) if (f(g)) changed = true;
  const tf = t => (t === 'yes/no' ? ((changed = true), 'true/false') : t);
  for (const v of (g && g.vars) || []) v.type = tf(v.type);
  for (const p of (g && g.pages) || []) {
    for (const k of ['ins', 'outs']) for (const io of p[k] || []) io[1] = tf(io[1]);
    const ways = new Set(p.nodes.filter(n => n.type === 'branch').map(n => n.id));
    for (const w of p.wires) if (ways.has(w.from[0]) && (w.from[1] === 'yes' || w.from[1] === 'no')) { w.from = [w.from[0], w.from[1] === 'yes' ? 'true' : 'false']; changed = true; }
  }
  return changed;
}
// A new graph: Patrol as its one state with its State node, ready for nodes.
let nextId = 1;
export const newId = g => { let m = 0; for (const p of g.pages || []) for (const n of p.nodes) m = Math.max(m, n.id); return Math.max(m + 1, nextId++); };
export function newGraph(name, kind) {
  return { name, kind: kind || '', vars: [], events: [], pages: [{ kind: 'state', name: 'Patrol', nodes: [{ id: 1, type: 'state', x: 40, y: 60, set: { loop: true, timer: 0, flag: '' } }], wires: [] }] };
}
export function newPage(g, kind, name) {
  const id = newId(g);
  const page = kind === 'state' ? { kind, name, nodes: [{ id, type: 'state', x: 40, y: 60, set: { loop: true, timer: 0, flag: '' } }], wires: [] }
    : { kind, name, ins: [], outs: [], nodes: [{ id, type: 'fnin', x: 40, y: 60, set: {} }, { id: id + 1, type: 'fnout', x: 520, y: 60, set: {} }], wires: [] };
  // A new state goes in above the normal (last) one.
  if (kind === 'state') { const i = g.pages.map(p => p.kind).lastIndexOf('state'); g.pages.splice(Math.max(0, i), 0, page); } else g.pages.push(page);
  return page;
}
