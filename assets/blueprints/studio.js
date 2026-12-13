(() => {
  'use strict';
  const el = id => document.getElementById(id);
  const utf8 = new TextEncoder();
  const from64 = text => new TextDecoder('utf-8', { fatal: true }).decode(Uint8Array.from(atob(text), c => c.charCodeAt(0)));
  function to64(bytes) {
    let raw = '';
    for (let p = 0; p < bytes.length; p += 16384) raw += String.fromCharCode(...bytes.subarray(p, p + 16384));
    return btoa(raw);
  }
  const template = from64('@@TEMPLATE@@');
  const css = el('skin').textContent, program = el('engine').textContent;
  const permission = document.querySelector('meta[http-equiv]').content;
  const canvas = el('stage'), pen = canvas.getContext('2d');
  const motion = matchMedia('(prefers-reduced-motion: reduce)');
  const events = ['start', 'tap'];
  const choices = new Map([['turn', 'Turn'], ['jump', 'Jump'], ['build', 'Assemble'], ['glow', 'Light up'], ['wait', 'Wait']]);
  const times = [.25, .5, .75, 1, 1.5, 2, 3, 4];
  const limit = 16, format = 'capri-blueprint-scene-v1';
  const colors = new Map(Object.entries({
    stone:[152,156,171], planks:[196,138,80], brick:[171,81,68], glass:[143,219,235],
    grass:[120,151,74], dirt:[134,93,65], sand:[214,186,129], snow:[229,239,243],
    water:[61,154,190], log:[122,83,50], leaves:[75,130,61]
  }));
  let scene, cells, occupied, phase = 'start', yaw, pitch, drag, visual, runner, frame = 0;
  let previous, highlighted, dirty = false, revision = 0, loading = 0;
  function message(text, bad = false) {
    el('notice').classList.toggle('bad', bad);
    el('notice').textContent = text;
  }
  function check(ok, message) { if (!ok) throw new Error(message || 'Choose a whole-block blueprint or an interactive project saved here.'); }
  function geometry(m) {
    check(m && m.version === 1 && Array.isArray(m.size) && m.size.length === 3);
    check(m.size.every(n => Number.isInteger(n) && n > 0 && n <= 64));
    const name = x => typeof x === 'string' && x.trim() && x.length <= 96 && !/[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]/u.test(x);
    check(name(m.name));
    check(Array.isArray(m.cells) && m.cells.length && m.cells.length <= 4096);
    for (const k of ['bits','zones','slots','joints']) check(m[k] == null || (Array.isArray(m[k]) && !m[k].length), 'Choose a whole-block build without joints or small parts.');
    const seen = new Set();
    const rows = m.cells.map(c => {
      check(Array.isArray(c) && c.length === 5 && [0,1,2].every(i => Number.isInteger(c[i]) && c[i] >= 0 && c[i] < m.size[i]));
      check(typeof c[3] === 'string' && /^[a-z0-9][a-z0-9_-]{0,71}$/.test(c[3]) && !['air','bp_floor'].includes(c[3]));
      check(Number.isInteger(c[4]) && c[4] >= 0 && c[4] < 24);
      const key = c.slice(0,3).join(',');
      check(!seen.has(key), 'Two blocks use the same position. Check the original blueprint.');
      seen.add(key);
      return c.slice();
    });
    return { version:1, size:m.size.slice(), cells:rows, bits:[], name:m.name.trim(), kind:name(m.kind) ? m.kind : 'Build', icon:rows[0][3] };
  }
  function project(data) {
    if (data && data.format === format) {
      const result = {format, model:geometry(data.model)};
      for (const event of events) {
        check(Array.isArray(data[event]) && data[event].length <= limit, 'Use up to 16 actions for each event.');
        result[event] = data[event].map(a => {
          check(a && choices.has(a.type) && times.includes(a.seconds), 'This project uses an unknown action or duration.');
          return {type:a.type, seconds:a.seconds};
        });
      }
      return result;
    }
    return {format, model:geometry(data), start:[{type:'build',seconds:1.5},{type:'turn',seconds:1.5}],
      tap:[{type:'jump',seconds:.75},{type:'glow',seconds:1}]};
  }
  function key(x,y,z) { return x + 64*y + 4096*z; }
  function prepare() {
    const m = scene.model;
    cells = m.cells.slice().sort((a,b) => a[1]-b[1] || a[2]-b[2] || a[0]-b[0]);
    occupied = new Map(cells.map((c,i) => [key(c[0],c[1],c[2]),i]));
    el('title').textContent = m.name;
    document.title = m.name + ' · Capri blueprint';
    el('blocks').textContent = cells.length + (cells.length === 1 ? ' block' : ' blocks');
    el('dims').textContent = m.size.join(' × ');
    yaw = .58; pitch = .45;
  }
  function draw() {
    if (!scene) return;
    const W = canvas.clientWidth, H = canvas.clientHeight;
    if (!W || !H) return;
    const ratio = Math.min(devicePixelRatio || 1, 2);
    if (canvas.width !== Math.round(W*ratio) || canvas.height !== Math.round(H*ratio)) {
      canvas.width = Math.round(W*ratio); canvas.height = Math.round(H*ratio);
    }
    pen.setTransform(ratio,0,0,ratio,0,0);
    pen.clearRect(0,0,W,H);
    const [sx,sy,sz] = scene.model.size;
    const radius = Math.hypot(sx,sz), cp = Math.cos(pitch), sp = Math.sin(pitch);
    const a = yaw + visual.spin, ca = Math.cos(a), sa = Math.sin(a);
    const scale = Math.max(.1, Math.min((W-52)/(radius*1.12), (H-112)/(radius*sp + sy*cp + .17*Math.max(sy,radius))));
    const ox = W*.5, oy = H*.51 + scale*cp*sy*.5;
    const up = visual.lift*scale*Math.max(sy,radius)*.16;
    function pt(x,y,z,h = up) {
      return [ox + (x*ca-z*sa)*scale, oy + ((x*sa+z*ca)*sp-y*cp)*scale - h];
    }
    const edge = Math.max(4, Math.ceil(radius*.86));
    const grid = Math.ceil(edge/14);
    pen.lineWidth = 1;
    for (let j=-edge;j<=edge;j+=grid) {
      const alpha = .22 * Math.max(0,1 - Math.abs(j)/edge);
      pen.strokeStyle = 'rgba(85,195,215,' + alpha + ')';
      pen.beginPath();
      pen.moveTo(...pt(-edge,0,j,0)); pen.lineTo(...pt(edge,0,j,0));
      pen.moveTo(...pt(j,0,-edge,0)); pen.lineTo(...pt(j,0,edge,0));
      pen.stroke();
    }
    const visible = Math.min(cells.length, Math.ceil(visual.built*cells.length));
    if (!visible) return;
    const dx = sa >= 0 ? 1 : -1, dz = ca >= 0 ? 1 : -1;
    const sorted = [];
    for (let i=0; i<visible; i++) {
      const [x,y,z,material] = cells[i];
      const hidden = (u,v,w) => u>=0 && u<sx && v>=0 && v<sy && w>=0 && w<sz && occupied.get(key(u,v,w)) < visible;
      const sideX = !hidden(x+dx,y,z), sideZ = !hidden(x,y,z+dz), top = !hidden(x,y+1,z);
      if (sideX || sideZ || top) sorted.push({x:x-sx/2,y,z:z-sz/2,material,sideX,sideZ,top,depth:(x*sa+z*ca)*cp+y*sp});
    }
    sorted.sort((l,r)=>l.depth-r.depth);
    const tint = visual.glow, shine = [95,246,255];
    pen.lineJoin='round';
    pen.lineWidth = Math.min(.95, scale*.045);
    for (const {x,y,z,material,sideX,sideZ,top} of sorted) {
      const c = colors.get(material) || colors.get('stone');
      function face(shade,p1,p2,p3,p4) {
        pen.fillStyle = 'rgb('+c.map((v,i)=>Math.round((v*(1-tint)+shine[i]*tint)*shade)).join(',')+')';
        pen.strokeStyle = 'rgba(6,11,22,.48)';
        pen.beginPath(); pen.moveTo(...p1); pen.lineTo(...p2); pen.lineTo(...p3); pen.lineTo(...p4);
        pen.closePath(); pen.fill(); pen.stroke();
      }
      const u = dx>0 ? x+1 : x, v = dz>0 ? z+1 : z;
      if(sideX) face(.71+.16*sa,pt(u,y,z),pt(u,y,z+1),pt(u,y+1,z+1),pt(u,y+1,z));
      if(sideZ) face(.72-.14*ca,pt(x,y,v),pt(x+1,y,v),pt(x+1,y+1,v),pt(x,y+1,v));
      if(top) face(1.05,pt(x,y+1,z),pt(x+1,y+1,z),pt(x+1,y+1,z+1),pt(x,y+1,z+1));
    }
  }
  function base() { return {spin:0, lift:0, glow:0, built:1}; }
  addNode('capri_tap', {kind:'event', group:'Events', title:'On tap', event:'tap', outs:[X]});
  for (const [type,title] of choices) {
    if (type === 'wait') continue;
    addNode('capri_'+type, {group:'Actions', title, ins:[X], outs:[X], set:[num('for',1,'s')],
      run(c) {
        const start = c.brain.time, duration = c.set('for'), initial = visual.spin;
        function wait() {
          const t = Math.min(1,(c.brain.time-start)/duration);
          if (type === 'turn') visual.spin = initial + (t*t*(3-2*t))*Math.PI*2;
          if (type === 'jump') visual.lift = 4*t*(1-t);
          if (type === 'glow') visual.glow = Math.sin(Math.PI*t);
          if (type === 'build') visual.built = t;
          return t < 1 ? false : '';
        }
        wait();
        return {wait, until:start+duration};
      }
    });
  }
  function createRun(event) {
    const g = newGraph(scene.model.name,'build'), p = g.pages[0];
    p.nodes[0].set.loop = false;
    let prev = 2;
    p.nodes.push({id:prev,type:event==='start'?'start':'capri_tap',x:0,y:0,set:{}});
    for (const a of scene[event]) {
      const id = prev+1;
      p.nodes.push({id,type:a.type==='wait'?'wait':'capri_'+a.type,x:id*180,y:120,set:{for:a.seconds}});
      p.wires.push({from:[prev,''],to:[id,'']}); prev = id;
    }
    const b = makeBrain(g,{pos:()=>[0,0,0],creatures:()=>[],brainOf:()=>null},1);
    if (event==='tap') b.event('tap',{});
    return b;
  }
  function mark(index) {
    if (highlighted === index) return;
    highlighted = index;
    Array.from(el('steps').children).forEach((row,i) => row.classList.toggle('active',index===i));
    if (index>=0 && scene[phase][index]) el('now').textContent = choices.get(scene[phase][index].type)+' · '+(index+1)+' / '+scene[phase].length;
  }
  function stop(text='Ready') {
    cancelAnimationFrame(frame); frame=0; runner=null;
    visual=base(); previous=0; mark(-1);
    el('play').textContent='Play'; el('stop').disabled=true; el('now').textContent=text;
    draw();
  }
  function advance(time) {
    if (!runner) return;
    const step = previous ? Math.max(0,Math.min(.1,(time-previous)/1000)) : 0;
    previous=time;
    runner.tick(step);
    if (!runner.threads.length) { stop('Finished'); return; }
    mark(runner.threads[0].cur - 3);
    draw(); frame=requestAnimationFrame(advance);
  }
  function play(event) {
    stop();
    if (phase !== event) { phase=event; render(); }
    if (!scene[phase].length) { message('Add an action to play this sequence.'); return; }
    runner=createRun(phase);
    el('stop').disabled=false; el('play').textContent='Restart';
    frame=requestAnimationFrame(advance);
  }
  function tag(name, text, cls) {
    const node = document.createElement(name);
    if (text) node.textContent=text;
    if (cls) node.className=cls;
    return node;
  }
  function change() {
    revision++; dirty=true; stop(); message('Save a copy to keep your changes.');
  }
  function edit(index, direction) {
    const list = scene[phase], next = index+direction;
    change();
    if (direction) [list[index],list[next]]=[list[next],list[index]];
    else list.splice(index,1);
    render();
    const row = el('steps').children[Math.min(list.length-1,next)];
    (row?.querySelector('select') || el('plus')).focus();
  }
  function render() {
    for (const k of events) el(k).setAttribute('aria-pressed',String(k===phase));
    const steps=el('steps'), list=scene[phase];
    steps.replaceChildren();
    el('plus').disabled=list.length>=limit;
    el('play').disabled=!list.length;
    if (!list.length) steps.append(tag('li','No actions yet. Add one below.','empty'));
    list.forEach((item,i) => {
      const row=tag('li'), head=tag('div',null,'move'), controls=tag('div',null,'controls');
      const name = choices.get(item.type), what = name+' (step '+(i+1)+')';
      head.append(tag('strong',name),controls);
      for (const [dir,sign,label] of [[-1,'↑','Move up'],[1,'↓','Move down'],[0,'×','Remove']]) {
        const b=tag('button',sign);
        b.disabled=i+dir<0 || i+dir>=list.length;
        b.title = label+' · '+what; b.setAttribute('aria-label',b.title);
        b.onclick=()=>edit(i,dir); controls.append(b);
      }
      const line=tag('label','Duration','value'), pick=tag('select');
      pick.setAttribute('aria-label',what+' duration');
      for (const v of times) pick.add(new Option(v+' s',v,false,v===item.seconds));
      pick.onchange=()=>{ change(); item.seconds=Number(pick.value); };
      line.append(pick); row.append(head,line); steps.append(row);
    });
  }
  function select(k) { if(k!==phase){stop(); phase=k; render();} }
  for (const k of events) el(k).onclick=()=>select(k);
  el('play').onclick=()=>play(phase);
  el('stop').onclick=()=>stop('Stopped');
  el('reset').onclick=()=>{stop(); yaw=.58; pitch=.45; draw();};
  el('plus').onclick=()=>{
    const list=scene[phase];
    if (list.length>=limit) return;
    change(); list.push({type:el('kind').value,seconds:1});
    if (list.length===limit) message('16 actions reached. Remove one to add another.');
    render(); el('steps').lastElementChild.querySelector('select').focus();
  };
  canvas.onpointerdown=e=>{
    if (!e.isPrimary || e.button!==0) return;
    drag={x:e.clientX,y:e.clientY,yaw,pitch,id:e.pointerId,moved:false};
    canvas.setPointerCapture(e.pointerId);
  };
  canvas.onpointermove=e=>{
    if(!drag || drag.id!==e.pointerId) return;
    const x=e.clientX-drag.x,y=e.clientY-drag.y;
    if (!drag.moved && Math.hypot(x,y)<5) return;
    drag.moved=true;
    yaw=drag.yaw+x*.009; pitch=Math.min(1.28,Math.max(.08,drag.pitch-y*.007)); draw();
  };
  canvas.onpointerup=e=>{
    if (!drag || drag.id!==e.pointerId) return;
    const tapped=!drag.moved; drag=null;
    if(tapped) play('tap');
  };
  canvas.onlostpointercapture=canvas.onpointercancel=()=>{drag=null;};
  canvas.onkeydown=e=>{
    if (e.key==='Enter' || e.key===' ') {e.preventDefault(); if(!e.repeat) play('tap');return;}
    if (!['ArrowLeft','ArrowRight','ArrowDown','ArrowUp'].includes(e.key)) return;
    e.preventDefault();
    if(e.key==='ArrowLeft') yaw-=Math.PI/12;
    if(e.key==='ArrowRight') yaw+=Math.PI/12;
    if(e.key==='ArrowUp') pitch=Math.min(1.28,pitch+.09);
    if(e.key==='ArrowDown') pitch=Math.max(.08,pitch-.09);
    draw();
  };
  document.addEventListener('keydown',e=>{ if(e.key==='Escape' && runner) stop('Stopped'); });
  document.addEventListener('visibilitychange',()=>{ if(document.hidden && runner) stop('Stopped'); });
  motion.addEventListener('change',()=>{if (motion.matches) stop();});
  function download(text,ext,mime) {
    const url=URL.createObjectURL(new Blob([text],{type:mime}));
    const link=tag('a'); link.href=url;
    link.download=(scene.model.name.replace(/[^a-z0-9_-]+/gi,'-').slice(0,55)||'Capri')+'-interactive.'+ext;
    document.body.append(link); link.click(); link.remove(); setTimeout(()=>URL.revokeObjectURL(url),30000);
    dirty=false;
  }
  el('save').onclick=()=>{
    download(JSON.stringify(scene),'json','application/json');
    message('JSON requested. Open it here to edit your actions again.');
  };
  async function hash(source) {
    const digest = to64(new Uint8Array(await crypto.subtle.digest('SHA-256',utf8.encode(source))));
    check(permission.includes("'sha256-"+digest+"'"),'This page has changed. Save your JSON and reopen the original page.');
    return digest;
  }
  el('copy').onclick=async()=>{
    try {
      const hashes=await Promise.all([hash(css),hash(program)]);
      const data=to64(utf8.encode(JSON.stringify(scene)));
      const values={CSSHASH:hashes[0],JSHASH:hashes[1],DATA:data,STYLE:css,CODE:program};
      const out=template.replace(/@@(CSSHASH|JSHASH|DATA|STYLE|CODE)@@/g,(_,k)=>values[k]);
      download(out,'html','text/html');
      message('Page requested. Open the downloaded HTML to play or edit it offline.');
    } catch(e) {
      message('Couldn’t save the page here. Save JSON to keep the build and actions.',true);
    }
  };
  function load(data,autoplay) {
    const next=project(data);
    if (dirty && !confirm('Replace this build and its unsaved actions?')) return;
    scene=next; phase='start'; dirty=false; revision++;
    prepare(); stop(); render();
    message('Stays in this file. Save a copy after editing.');
    if (autoplay && !motion.matches && scene.start.length) play('start');
  }
  el('open').onclick=()=>el('pick').click();
  el('pick').onchange=async e=>{
    const file=e.target.files[0]; e.target.value='';
    if(!file) return;
    const request=++loading, was=revision;
    try {
      check(file.size<=1048576,'Use a JSON file under 1 MB.');
      const next=JSON.parse(await file.text());
      if(request!==loading || was!==revision) return;
      load(next,false);
    } catch(e) {
      if(request===loading) message(e.name==='Error' ? e.message : 'Couldn’t read that file. Choose a valid blueprint JSON.',true);
    }
  };
  try {
    load(JSON.parse(from64(el('project').content)),true);
    new ResizeObserver(draw).observe(canvas);
  } catch(e) { message('Couldn’t open this build. Try another blueprint JSON.',true); }
})();
