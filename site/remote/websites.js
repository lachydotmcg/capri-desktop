(() => {
  'use strict';

  const remote = () => window.CapriRemote;
  const intervals = [[1, 'Every hour'], [4, 'Every 4 hours'], [12, 'Every 12 hours'], [24, 'Every day'], [168, 'Every week']];
  const idOk = id => typeof id === 'string' && /^[A-Za-z0-9_-]{1,64}$/.test(id);
  const clip = (value, max) => typeof value === 'string' ? value.replace(/[\x00-\x1f\x7f\u200e\u200f\u202a-\u202e\u2066-\u2069]/g, ' ').slice(0, max) : '';
  const at = value => Number.isFinite(value) && value > 0 && value < 8640000000000000 ? new Date(value).toLocaleString([], { month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' }) : '';
  const make = (tag, css, text) => {
    const node = document.createElement(tag);
    if (css) node.className = css;
    if (text) node.textContent = text;
    return node;
  };
  const key = (text, fn, css = '') => {
    const node = make('button', ('nbtn ' + css).trim(), text);
    node.type = 'button';
    node.addEventListener('click', fn);
    return node;
  };
  const offered = () => remote()?.state === 'connected' && remote().info.features?.includes('website-checks');

  const room = make('dialog', 'web-checks');
  room.id = 'website-checks';
  room.setAttribute('aria-labelledby', 'website-checks-title');
  const top = make('header', 'web-checks-top');
  const title = make('h2', '', 'Website checks');
  title.id = 'website-checks-title';
  const closeKey = key('Close', () => room.close());
  top.append(title, closeKey);
  const body = make('div', 'web-checks-body');
  const intro = make('p', 'web-checks-intro', 'Add a page here or ask Capri on your computer to watch a topic. Checks run while Capri is open.');
  const shelf = make('div', 'web-checks-actions');
  const add = key('New check', () => edit(), 'cyan');
  const notify = key('Notification settings', () => {
    room.close();
    document.getElementById('menu-open')?.click();
    document.getElementById('d-push-on')?.focus();
  });
  shelf.append(add, notify);
  const note = make('p', 'web-checks-status');
  note.setAttribute('role', 'status');
  const records = make('ul', 'web-check-list');
  records.setAttribute('aria-label', 'Saved website checks');
  const form = make('form', 'web-check-editor');
  form.hidden = true;
  form.setAttribute('aria-labelledby', 'website-editor-title');
  const formTitle = make('h3');
  formTitle.id = 'website-editor-title';
  const field = (label, type, max, required = false) => {
    const box = make('label', 'web-check-field', label);
    const input = make('input');
    input.type = type;
    input.maxLength = max;
    input.required = required;
    input.autocomplete = 'off';
    box.append(input);
    return { box, input };
  };
  const name = field('Name (optional)', 'text', 66);
  const url = field('Public HTTPS address', 'url', 1500, true);
  url.input.placeholder = 'https://example.com/page';
  url.input.spellcheck = false;
  const focus = field('Focus text (optional)', 'text', 110);
  focus.input.placeholder = 'A heading or phrase near what matters';
  const cadence = make('label', 'web-check-field', 'Repeat');
  const interval = make('select');
  for (const [hours, label] of intervals) {
    const option = make('option', '', label);
    option.value = hours;
    interval.append(option);
  }
  cadence.append(interval);
  const editKeys = make('div', 'web-checks-actions');
  const save = make('button', 'nbtn cyan');
  save.type = 'submit';
  const preview = key('Preview', () => {
    if (!form.reportValidity()) return;
    submit('website.preview', { url: url.input.value, focus: focus.input.value }, 'Reading this page…');
  });
  const discard = key('Cancel', () => finishEditing());
  editKeys.append(save, preview, discard);
  const editorStatus = make('p', 'web-checks-status');
  editorStatus.setAttribute('role', 'status');
  const excerpt = make('pre', 'web-check-excerpt');
  excerpt.hidden = true;
  form.append(formTitle, url.box, name.box, focus.box, cadence, editKeys, editorStatus, excerpt);
  body.append(intro, shelf, note, form, records);
  room.append(top, body);

  const expanded = new Set();
  let watchId = '', snapshot = null, waiting = null, listing = null, dirtyList = false, pinned = '', removing = '', previous = null;
  let message = '', shownList = false;
  const clear = pending => { if (pending) clearTimeout(pending.timer); };
  const newId = () => crypto.randomUUID().replaceAll('-', '');

  const list = () => {
    if (!offered() || !room.open) return;
    if (listing) { dirtyList = true; return; }
    const id = newId();
    listing = { id, timer: setTimeout(() => {
      listing = null;
      message = 'Your PC did not answer. Close and reopen Website checks to try again.';
      render();
    }, 8000) };
    if (!remote().send('website.list', { id })) { clear(listing); listing = null; }
  };

  const submit = (type, data, loading) => {
    if (waiting || !offered() || (snapshot?.disabled && (type === 'website.preview' || type === 'website.run'))) return;
    const id = newId();
    waiting = { id, type, timer: setTimeout(() => {
      waiting = null;
      tell('Your PC did not answer. Check the connection and try again.');
      render();
    }, type === 'website.preview' || type === 'website.run' ? 22000 : 8000) };
    if (!remote().send(type, Object.assign({ id }, data))) { clear(waiting); waiting = null; tell('Could not reach your PC.'); }
    else tell(loading);
    render();
  };

  const tell = value => {
    if (form.hidden) message = value;
    else editorStatus.textContent = value;
  };

  const edit = (check = null) => {
    if (!offered() || !snapshot || waiting) return;
    watchId = check?.id || '';
    formTitle.textContent = check ? 'Edit check' : 'New check';
    name.input.value = check?.name || '';
    url.input.value = check?.url || '';
    focus.input.value = check?.focus || '';
    interval.value = check?.hours || 4;
    excerpt.textContent = editorStatus.textContent = '';
    excerpt.hidden = true;
    form.hidden = false;
    save.textContent = check ? 'Save changes' : 'Save & start';
    render();
    url.input.focus();
  };
  const finishEditing = (restore = true) => {
    form.hidden = true;
    watchId = '';
    excerpt.textContent = editorStatus.textContent = '';
    if (restore) add.focus();
  };
  form.addEventListener('submit', event => {
    event.preventDefault();
    const data = { name: name.input.value, url: url.input.value, focus: focus.input.value, hours: Number(interval.value) };
    if (watchId) data.check = watchId;
    submit('website.save', data, 'Saving on your PC…');
  });

  const read = check => {
    if (!check || !idOk(check.id)) return null;
    const agent = check.agent === true, stock = agent && check.stock === true;
    if (stock ? check.hours !== 0 : !intervals.some(([hours]) => hours === check.hours)) return null;
    return { id: check.id, agent, stock, source: clip(check.source, 1500), name: clip(check.name, 66), url: clip(check.url, 1500), focus: clip(check.focus, 110), hours: check.hours, paused: check.paused === true, next: at(check.next), checked: at(check.checked), changed: at(check.changed), result: clip(check.result, 150), before: clip(check.before, 180), after: clip(check.after, 180) };
  };

  const card = check => {
    const row = make('li', 'web-check');
    row.dataset.check = check.id;
    const head = make('div', 'web-check-head');
    const line = make('h3', '', check.name || 'Website');
    const state = snapshot.busy === check.id ? 'Checking…' : check.paused ? 'Paused' : snapshot.disabled ? 'Blocked' : 'Scheduled';
    head.append(line, make('span', 'web-check-state', state));
    const addressLine = make('p', 'web-check-address', check.url);
    const plan = check.stock ? 'Every 15 minutes' : intervals.find(([hours]) => hours === check.hours)[1];
    const timing = [plan, !check.paused && !snapshot.disabled && check.next ? ('Next ' + check.next) : '', check.checked ? ('Last checked ' + check.checked) : ''].filter(Boolean).join(' · ');
    row.append(head, addressLine, make('p', 'web-check-meta', timing));
    if (check.result) row.append(make('p', 'web-check-result', check.result));
    if (check.changed) {
      const change = make('details', 'web-check-change');
      change.open = expanded.has(check.id);
      change.addEventListener('toggle', () => {
        if (!change.isConnected) return;
        if (change.open) expanded.add(check.id);
        else expanded.delete(check.id);
      });
      change.append(make('summary', '', 'Last change · ' + check.changed));
      const sides = make('dl', 'web-check-comparison');
      sides.append(make('dt', '', 'Before'), make('dd', '', check.before), make('dt', '', 'After'), make('dd', '', check.after));
      if (check.source) sides.append(make('dt', '', 'Source'), make('dd', '', check.source));
      change.append(sides);
      row.append(change);
    }
    const actions = make('div', 'web-checks-actions');
    if (check.agent) {
      if (!check.paused) {
        const pause = key('Pause', () => submit('website.pause', { check: check.id, paused: true }, 'Pausing…'));
        pause.disabled = !!waiting;
        actions.append(pause);
      }
      actions.append(make('p', 'web-check-meta', check.paused ? 'Resume on your computer in Website checks.' : 'Manage this alert on your computer.'));
    } else if (removing === check.id) {
      const confirm = make('p', 'web-check-remove-note', 'Remove this check and its saved reading?');
      const yes = key('Remove check', () => submit('website.remove', { check: check.id }, 'Removing…'), 'hot');
      yes.disabled = !!waiting;
      actions.append(confirm, yes, key('Keep check', () => { removing = ''; render(); }));
    } else {
      const run = key('Run now', () => submit('website.run', { check: check.id }, 'Checking this page…'));
      const change = key('Edit', () => edit(check));
      const pause = key(check.paused ? 'Resume' : 'Pause', () => submit('website.pause', { check: check.id, paused: !check.paused }, check.paused ? 'Resuming…' : 'Pausing…'));
      const remove = key('Remove', () => { removing = check.id; render(); records.querySelector('[data-check="' + check.id + '"] .hot')?.focus(); });
      run.disabled = !!(waiting || snapshot.busy || snapshot.disabled);
      change.disabled = pause.disabled = remove.disabled = !!waiting;
      actions.append(run, change, pause, remove);
    }
    row.append(actions);
    return row;
  };

  const render = () => {
    const supported = offered();
    const connected = remote()?.state === 'connected';
    add.disabled = !supported || !snapshot || !!waiting || snapshot.list.length >= 8;
    notify.hidden = !connected || !remote().info.features?.includes('push');
    save.disabled = !supported || !!waiting;
    preview.disabled = !supported || !!waiting || !!snapshot?.disabled || !!snapshot?.busy;
    const line = document.activeElement?.closest('[data-check]');
    const label = line && document.activeElement.textContent;
    records.hidden = !snapshot || !supported;
    if (snapshot && supported) records.replaceChildren(...snapshot.list.map(card));
    if (line) {
      const updated = [...records.querySelectorAll('[data-check="' + line.dataset.check + '"] button')].find(button => button.textContent === label && !button.disabled);
      if (updated && !records.hidden) updated.focus({ preventScroll: true });
      else if (room.open && form.hidden) closeKey.focus({ preventScroll: true });
    }
    note.textContent = !connected ? 'Your PC is offline. Reconnect to manage your checks.' : !supported ? 'Update Capri on your PC to use Website checks.' : snapshot?.disabled || message || (!snapshot ? 'Getting your checks…' : snapshot.list.length === 0 ? 'No websites checked yet.' : '');
    note.dataset.blocked = String(!supported || !!snapshot?.disabled);
    note.hidden = !note.textContent;
  };

  let menu;
  const show = (check = '') => {
    if (idOk(check)) { pinned = check; expanded.add(check); }
    if (room.open) { render(); return true; }
    previous = document.activeElement;
    if (document.getElementById('menu-open')?.getAttribute('aria-expanded') === 'true') document.getElementById('menu-close')?.click();
    room.showModal();
    closeKey.focus();
    message = '';
    shownList = false;
    render();
    list();
    return true;
  };

  room.addEventListener('close', () => {
    finishEditing(false);
    snapshot = null;
    expanded.clear();
    pinned = removing = message = '';
    clear(waiting);
    clear(listing);
    waiting = listing = null;
    dirtyList = false;
    if (previous?.getClientRects().length) previous.focus();
  });

  const heard = packet => {
    if (!room.open || !offered()) return;
    if (packet.type === 'website.updated') {
      if (!waiting && form.hidden) message = '';
      list();
      return;
    }
    if (packet.type === 'website.state' && listing && packet.re === listing.id && Array.isArray(packet.list)) {
      clear(listing);
      listing = null;
      snapshot = { list: packet.list.slice(0, 8).map(read).filter(Boolean), disabled: clip(packet.disabled, 150), busy: clip(packet.busy, 64) };
      render();
      if (pinned && !shownList) records.querySelector('[data-check="' + pinned + '"]')?.scrollIntoView({ block: 'nearest' });
      shownList = true;
      if (dirtyList) { dirtyList = false; list(); }
      return;
    }
    if (packet.type !== 'website.result' || !waiting || packet.re !== waiting.id) return;
    const type = waiting.type;
    clear(waiting);
    waiting = null;
    if (packet.ok !== true) tell(clip(packet.error, 170) || 'Could not finish that action.');
    else if (type === 'website.preview') {
      excerpt.textContent = clip(packet.preview, 900);
      excerpt.hidden = false;
      tell('Preview only. Save to start checking this page.');
    } else {
      if (type === 'website.save') finishEditing();
      if (type === 'website.remove') removing = '';
      tell(type === 'website.save' ? 'Check saved on your PC.' : type === 'website.remove' ? 'Check removed.' : type === 'website.run' ? 'Check finished.' : 'Schedule updated.');
    }
    render();
    list();
  };

  const params = new URLSearchParams(location.search);
  let pending = idOk(params.get('website')) ? params.get('website') : '';
  if (pending) {
    params.delete('website');
    const rest = params.toString();
    try { history.replaceState(null, '', location.pathname + (rest ? '?' + rest : '') + location.hash); } catch {}
  }
  const notification = check => {
    if (!idOk(check)) return;
    if (offered()) show(check);
    else pending = check;
  };
  const mount = () => {
    const app = document.getElementById('app'), drawer = document.querySelector('#drawer .drawer-scroll');
    if (!app || !drawer || !remote()) return;
    app.append(room);
    const section = make('section', 'drawer-part');
    section.id = 'd-websites';
    menu = key('Website checks', () => { shownList = false; show(); }, 'wide');
    section.append(menu);
    const anchor = document.getElementById('d-phone-head')?.closest('.drawer-part');
    if (anchor) anchor.before(section);
    else drawer.prepend(section);
    remote().onMessage(heard);
    remote().onState(() => {
      section.hidden = !offered() && remote().state !== 'offline';
      if (!offered()) {
        snapshot = null;
        clear(waiting);
        clear(listing);
        waiting = listing = null;
        dirtyList = false;
      }
      if (pending && offered()) { shownList = false; show(pending); pending = ''; }
      if (room.open) { render(); list(); }
    });
    section.hidden = !offered() && remote().state !== 'offline';
  };
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', mount, { once: true });
  else mount();
  navigator.serviceWorker?.addEventListener('message', event => notification(event.data?.website));
  window.CapriWebsiteChecks = { show: notification };
})();
