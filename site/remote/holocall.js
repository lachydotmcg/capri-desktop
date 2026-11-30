// Her Holocall face on a phone call: the same art, poses, intro and opening sound as Holocall on the PC, on a canvas.

const FACES = ['idle', 'speaking', 'thinking', 'bored', 'angry', 'sad'];
const POSES = ['bored', 'hand', 'angry', 'sad'];
const ART_W = 1920, ART_H = 1080;
// Her visor's middle in the art: a tall screen is cut around it.
const FOCUS_X = 615;
// How much of the art a tall screen shows across, so her face fills it like Holocall on a portrait monitor.
const CLOSE_W = 640;
// hand.webp is cut from the full-size hand overlay at this box.
const HAND = { x: 1238, y: 648, w: 403, h: 431 };
// Where the hand goes when the screen is too narrow for it: smaller, beside her mouth, its arm fading out.
const NEAR = { scale: 0.62, top: 560, fade: 0.55 };
const POSE_MS = 2600, FADE = 0.3, WAIT_FOR_VOICE = 1.5;
// The intro is 6.3 seconds; one that stalls past this gives way to her face.
const INTRO_MOST = 12;
const OPEN_AT = 0.24, SHUT_AT = 0.14, FLAP_HOLD = 0.07;

const picture = src => new Promise((resolve, reject) => {
  const img = new Image();
  img.decoding = 'async';
  img.onload = () => (img.decode ? img.decode().catch(() => {}) : Promise.resolve()).then(() => resolve(img));
  img.onerror = () => reject(new Error('Holocall art did not load: ' + src));
  img.src = src;
});

export const load = dir => {
  const faces = {};
  const sound = fetch(dir + 'opening.mp3').then(answer => (answer.ok ? answer.arrayBuffer() : null)).catch(() => null);
  return Promise.all([...FACES, 'hand'].map(name => picture(dir + name + '.webp').then(img => { faces[name] = img; })))
    .then(() => ({ faces, intro: dir + 'intro.mp4', sound }));
};

// The PC's mouth beat while she talks, for when her voice can't be measured.
const beat = t => {
  const n = Math.floor(t * 7.5);
  return (n % 5 !== 3 && n % 2 === 0) || n % 7 === 1;
};

const seeded = seed => () => {
  seed = (seed * 1103515245 + 12345) & 0x7fffffff;
  return seed / 0x7fffffff;
};

export const stage = (canvas, art) => {
  const pen = canvas.getContext('2d');
  let width = 0, height = 0, unit = 1, lines = null, faded = null;
  let mouthOpen = false, flapAt = 0, was = '', glitchUntil = 0, glitchSeed = 0;
  let pose = null, poseUntil = 0, waiting = null, playing = false, introAt = 0;
  const stats = { face: '', pose: '', drawn: 0, speaking: 0, hand: 0, glitches: 0, intros: 0, intro: false, near: false, working: 0, blips: 0 };
  let blipAsked = false;

  const video = document.createElement('video');
  video.className = 'ft-intro';
  video.muted = true;
  video.defaultMuted = true;
  video.playsInline = true;
  video.setAttribute('playsinline', '');
  video.setAttribute('muted', '');
  video.setAttribute('aria-hidden', 'true');
  video.preload = 'auto';
  video.src = art.intro;
  if (canvas.parentNode) canvas.parentNode.append(video);
  // The intro plays once a show, so its video lets go of its memory as soon as it's done.
  const endIntro = () => {
    playing = false;
    stats.intro = false;
    try { video.pause(); } catch (error) {}
    video.removeAttribute('src');
    try { video.load(); } catch (error) {}
  };

  const fit = () => {
    const ratio = Math.min(window.devicePixelRatio || 1, 2.5);
    const w = Math.max(1, Math.round(canvas.clientWidth * ratio)), h = Math.max(1, Math.round(canvas.clientHeight * ratio));
    if (w === width && h === height) return;
    width = canvas.width = w;
    height = canvas.height = h;
    unit = Math.max(1, height / ART_H);
    lines = null;
  };

  // Wide screens see the whole art like Holocall's Full size; tall ones are cut around her face. Her hair runs off the
  // art's top, so it always starts at the top.
  const framing = () => {
    const s = Math.max(width / ART_W, Math.min(height / ART_H, width / CLOSE_W));
    const ox = Math.min(0, Math.max(width - ART_W * s, width / 2 - FOCUS_X * s));
    return { s, ox, oy: 0, left: -ox / s, right: (width - ox) / s };
  };

  const scanlines = () => {
    if (lines) return lines;
    lines = document.createElement('canvas');
    lines.width = width;
    lines.height = height;
    const ink = lines.getContext('2d');
    const step = Math.max(2, 3 * unit), thick = Math.max(1, Math.floor(unit));
    ink.fillStyle = 'rgb(255 255 255 / .086)';
    for (let y = 0; y < height; y += step) ink.fillRect(0, Math.round(y), width, thick);
    return lines;
  };

  // The hand with its arm fading out, for when it's moved in beside her face.
  const nearHand = () => {
    if (faded) return faded;
    const hand = art.faces.hand;
    faded = document.createElement('canvas');
    faded.width = HAND.w;
    faded.height = HAND.h;
    const ink = faded.getContext('2d');
    ink.drawImage(hand, 0, 0, HAND.w, HAND.h);
    ink.globalCompositeOperation = 'destination-in';
    const fade = ink.createLinearGradient(0, 0, 0, HAND.h);
    fade.addColorStop(0, '#000');
    fade.addColorStop(NEAR.fade, '#000');
    fade.addColorStop(1, 'rgb(0 0 0 / 0)');
    ink.fillStyle = fade;
    ink.fillRect(0, 0, HAND.w, HAND.h);
    return faded;
  };

  const drawHand = f => {
    stats.hand++;
    if (HAND.x + HAND.w <= f.right) {
      stats.near = false;
      pen.drawImage(art.faces.hand, f.ox + HAND.x * f.s, f.oy + HAND.y * f.s, HAND.w * f.s, HAND.h * f.s);
      return;
    }
    stats.near = true;
    const w = HAND.w * NEAR.scale, h = HAND.h * NEAR.scale;
    const x = f.right - w - (f.right - f.left) * 0.03;
    pen.save();
    pen.shadowColor = 'rgb(0 0 0 / .55)';
    pen.shadowBlur = 16 * unit;
    pen.drawImage(nearHand(), f.ox + x * f.s, f.oy + NEAR.top * f.s, w * f.s, h * f.s);
    pen.restore();
  };

  const glitch = (face, f, t) => {
    const rand = seeded(glitchSeed + Math.ceil((glitchUntil - t) * 30));
    for (let i = 0; i < 3; i++) {
      const y = rand() * height * 0.9, h = (3 + rand() * 12) * unit, shift = (rand() * 2 - 1) * 12 * unit;
      pen.save();
      pen.beginPath();
      pen.rect(0, y, width, h);
      pen.clip();
      pen.drawImage(face, f.ox + shift, f.oy, ART_W * f.s, ART_H * f.s);
      pen.restore();
    }
    pen.fillStyle = rand() < 0.5 ? 'rgb(5 248 103 / .59)' : 'rgb(248 14 64 / .59)';
    pen.fillRect(0, rand() * height, width, Math.max(1, unit));
  };

  // While she works on a job it runs three times as fast and a little brighter, carrying on from where it was.
  let swept = 0, sweptAt = -1;
  const sweep = (t, busy) => {
    const band = 30 * unit, travel = height + band * 2;
    if (sweptAt >= 0) swept = (swept + Math.max(0, Math.min(0.1, t - sweptAt)) * (busy ? 114 : 38) * unit) % travel;
    sweptAt = t;
    const y = -band + swept;
    const glow = pen.createLinearGradient(0, y - 1, 0, y + band + 1);
    glow.addColorStop(0, 'rgb(5 248 103 / 0)');
    glow.addColorStop(1, busy ? 'rgb(5 248 103 / .16)' : 'rgb(5 248 103 / .10)');
    pen.fillStyle = glow;
    pen.fillRect(0, Math.max(0, y), width, Math.min(height, y + band) - Math.max(0, y));
  };

  // On a tall screen her art ends above the call's keys, so its bottom edge fades out instead of cutting off.
  const fadeBottom = f => {
    const bottom = f.oy + ART_H * f.s;
    if (bottom >= height) return;
    const band = ART_H * f.s * 0.2;
    pen.save();
    pen.globalCompositeOperation = 'destination-out';
    const fade = pen.createLinearGradient(0, bottom - band, 0, bottom);
    fade.addColorStop(0, 'rgb(0 0 0 / 0)');
    fade.addColorStop(1, '#000');
    pen.fillStyle = fade;
    pen.fillRect(0, bottom - band, width, band + 1);
    pen.restore();
  };

  const flap = (input, t) => {
    if (!input.speaking) { mouthOpen = false; return false; }
    if (!input.metered) return beat(t);
    const want = mouthOpen ? input.open > SHUT_AT : input.open > OPEN_AT;
    if (want !== mouthOpen && t - flapAt >= FLAP_HOLD) { mouthOpen = want; flapAt = t; }
    return mouthOpen;
  };

  const draw = input => {
    fit();
    const t = input.t, motion = input.motion;
    if (input.working) stats.working++;
    // A pose waits for her voice to start, as on the PC, unless her voice is off or slow.
    if (waiting && (input.speaking || t - waiting.at > WAIT_FOR_VOICE)) {
      pose = waiting.name;
      poseUntil = t + waiting.ms / 1000;
      waiting = null;
    }
    if (pose && t >= poseUntil) pose = null;
    const open = flap(input, t);
    if (open) stats.speaking++;
    const now = pose || (input.speaking ? 'speaking' : input.thinking ? 'thinking' : 'idle');
    const inIntro = playing && !video.ended && video.readyState >= 2;
    // A new face, or a new step of her job, glitches in.
    if ((now !== was && was || blipAsked) && motion && !inIntro) {
      glitchUntil = t + 4 / 30;
      glitchSeed = (Math.random() * 0x7fffffff) | 0;
      stats.glitches++;
    }
    blipAsked = false;
    was = now;
    let name = now === 'speaking' ? (open ? 'speaking' : 'idle') : now;
    const hand = name === 'hand';
    if (hand) name = open ? 'speaking' : 'idle';
    const face = art.faces[name] || art.faces.idle;
    stats.face = name;
    stats.pose = pose || '';
    stats.drawn++;

    const f = framing();
    pen.clearRect(0, 0, width, height);
    let share = 0;
    if (playing) {
      const length = video.duration || 0;
      if (video.ended || (length && video.currentTime >= length - 0.02) || t - introAt > INTRO_MOST) endIntro();
      else if (inIntro) share = length ? Math.min(1, (length - video.currentTime) / FADE) : 1;
      else share = 1;
    }
    if (share < 1) {
      pen.globalAlpha = 1 - share;
      pen.drawImage(face, f.ox, f.oy, ART_W * f.s, ART_H * f.s);
      if (hand) drawHand(f);
      if (motion && t < glitchUntil && !share) glitch(face, f, t);
      pen.globalAlpha = 1;
      fadeBottom(f);
    }
    if (share > 0) {
      pen.globalAlpha = share;
      pen.fillStyle = '#000';
      pen.fillRect(0, 0, width, height);
      if (inIntro) pen.drawImage(video, f.ox, f.oy, ART_W * f.s, ART_H * f.s);
      pen.globalAlpha = 1;
    }
    pen.drawImage(scanlines(), 0, 0);
    if (motion) sweep(t, input.working);
  };

  // A pose from her answer: it shows once her voice starts and holds as long as the PC holds it.
  const showPose = (name, ms) => {
    if (name === null) { waiting = null; return; }
    if (!POSES.includes(name)) return;
    const hold = Number.isFinite(ms) ? Math.max(500, Math.min(6000, ms)) : POSE_MS;
    waiting = { name, ms: hold, at: performance.now() / 1000 };
  };

  // Her opening: the intro plays over a black screen, then fades into her face. onStart runs as it begins, for the sound.
  const playIntro = onStart => {
    if (playing) return;
    try { video.currentTime = 0; } catch (error) {}
    const begin = () => {
      playing = true;
      introAt = performance.now() / 1000;
      stats.intro = true;
      stats.intros++;
      if (onStart) onStart();
    };
    let go;
    try { go = video.play(); } catch (error) { return; }
    if (go && go.then) go.then(begin).catch(() => { playing = false; });
    else begin();
  };

  return {
    draw,
    pose: showPose,
    // A step of her job on the PC: her face glitches once on the next frame.
    blip: () => { stats.blips++; blipAsked = true; },
    intro: playIntro,
    get introPlaying() { return playing; },
    resize: () => { width = height = 0; },
    stats: () => Object.assign({}, stats),
    dispose: () => {
      playing = false;
      try { video.pause(); } catch (error) {}
      video.removeAttribute('src');
      try { video.load(); } catch (error) {}
      video.remove();
      pen.clearRect(0, 0, width, height);
    }
  };
};
