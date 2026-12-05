// The story of the GIF as a function of time: render(t) puts every element where it belongs at t seconds.
// ?lang=de|en picks the recorded windows and the few texts that change.
// Story: download from GitHub, the setup wizard (Next, Next, Install, Finish opens the app), the click on the switch, and the pump slows down.
(function () {
  const LANG = new URLSearchParams(location.search).get('lang') === 'de' ? 'de' : 'en';
  const TXT = {
    en: { dl: 'Downloads', done: '321 KB • Done', busy: 'KB of 321 KB', unit: 'RPM' },
    de: { dl: 'Downloads', done: '321 KB • Fertig', busy: 'KB von 321 KB', unit: 'U/min' }
  }[LANG];
  const SCALE = 0.8;                       // window size in the GIF
  const $ = id => document.getElementById(id);
  const screen = $('screen');
  window.RPM_UNIT = TXT.unit; $('dlTitle').textContent = TXT.dl;

  // ---- window images (prep.py), top-aligned in a box that follows the window height ----
  const WIN = window.WIN[LANG], W_SETUP = WIN.setupW, W_APP = WIN.appW;
  function addImg(box, w, f) {
    const im = new Image(); im.src = f; im.style.width = w * SCALE + 'px';
    $(box).appendChild(im); return im;
  }
  const welcomeImg = { im: addImg('setup', W_SETUP, WIN.welcome.f), h: WIN.welcome.h };
  const checkImgs = WIN.check.map(r => ({ im: addImg('setup', W_SETUP, r.f), h: r.h, d: r.d }));
  const runImgs = WIN.run.map(r => ({ im: addImg('setup', W_SETUP, r.f), h: r.h, d: r.d }));
  const chooseImg = { im: addImg('setup', W_SETUP, WIN.choose.f), h: WIN.choose.h };
  const doneImg = { im: addImg('setup', W_SETUP, WIN.done.f), h: WIN.done.h };
  const offImg = { im: addImg('app', W_APP, WIN.appOff.f), h: WIN.appOff.h };
  const appImgs = WIN.app.map(r => ({ im: addImg('app', W_APP, r.f), h: r.h, d: r.d }));

  // ---- timing (seconds) ----
  const T = {
    toGh: [0.5, 1.9], dbl1: 2.0, browser: 2.35,
    toAsset: [3.0, 4.4], click2: 4.5, dl: [4.6, 5.6],
    toClose: [6.0, 6.9], click3: 7.0, closeB: 7.05, iconIn: 7.1,
    shrink: [7.45, 8.25],                  // full-screen desktop shrinks to the left, the PC slides in
    toSetup: [7.35, 8.75], dbl2: 8.85, setupIn: 9.1
  };
  // welcome page, "Next"; the check lines come in as recorded, "Next" again; the choose page, "Install"
  T.toNext1 = [T.setupIn + 0.6, T.setupIn + 1.9]; T.click4 = T.toNext1[1] + 0.1; T.checkAt = T.click4 + 0.15;
  const checkStart = []; let ca = T.checkAt;
  checkImgs.forEach(r => { checkStart.push(ca); ca += clamp(r.d, 0.15, 0.6); });
  T.checked = checkStart[checkStart.length - 1];
  T.toNext2 = [T.checked + 0.5, T.checked + 0.9]; T.click5 = T.toNext2[1] + 0.1; T.chooseAt = T.click5 + 0.15;
  T.toInstall = [T.chooseAt + 1.4, T.chooseAt + 2.0]; T.click6 = T.toInstall[1] + 0.1; T.runAt = T.click6 + 0.2;
  const runStart = []; let acc = T.runAt;
  runImgs.forEach(r => { runStart.push(acc); acc += clamp(r.d, 0.35, 1.0); });
  const DONE = acc;                                           // "Up and running."
  T.toFinish = [DONE + 1.3, DONE + 1.9]; T.click7 = T.toFinish[1] + 0.1; T.closeS = T.click7 + 0.05; T.appIn = T.click7 + 0.3;
  T.toToggle = [T.appIn + 0.5, T.appIn + 1.6]; T.click8 = T.toToggle[1] + 0.1;
  const appStart = []; acc = T.click8 + 0.1;
  appImgs.forEach((r, i) => { appStart.push(acc); acc += i === appImgs.length - 1 ? 0 : Math.min(i === 0 ? 0.9 : 1.6, Math.max(0.25, r.d)); });
  const ON = appStart[appStart.length - 1];                   // the switch is on, iCUE runs with 60 %
  T.slow = [ON - 0.4, ON + 1.6];                              // the pump runs down
  T.toX = [ON + 3.0, ON + 3.9]; T.click9 = T.toX[1] + 0.1; T.closeA = T.click9 + 0.05;
  T.grow = [T.closeA + 0.3, T.closeA + 1.1]; T.home = [T.closeA + 0.3, T.closeA + 1.5];
  const END = T.closeA + 1.9;
  window.DURATION = END;

  // speed curve of the pump; 2250 again before the loop starts over (the PC is off screen then)
  const RPM_FAST = 2250, RPM_SLOW = 2000;
  window.RPM_AT = t => t < T.slow[0] || t > T.grow[1] + 0.2 ? RPM_FAST : RPM_FAST - (RPM_FAST - RPM_SLOW) * ease(prog(t, T.slow[0], T.slow[1]));

  // ---- helpers ----
  function clamp(x, a, b) { return Math.max(a, Math.min(b, x)); }
  function ease(u) { return u < 0.5 ? 4 * u * u * u : 1 - Math.pow(-2 * u + 2, 3) / 2; }
  function prog(t, a, b) { return clamp((t - a) / (b - a), 0, 1); }
  function layout(k) {
    const st = screen.style;
    st.left = st.top = (16 * k) + 'px'; st.width = (1280 - 528 * k) + 'px'; st.height = (720 - 32 * k) + 'px'; st.borderRadius = (10 * k) + 'px';
    $('pc').style.transform = 'translateX(' + ((1 - k) * 512) + 'px)';
    const ws = $('wall').style; ws.backgroundSize = 'auto ' + (160 - 48 * k) + '%'; ws.backgroundPosition = (32 + 13 * k) + '% ' + (53 - 3 * k) + '%';
  }
  function center(el, dx, dy) {
    const r = el.getBoundingClientRect(), s = screen.getBoundingClientRect();
    return [r.left - s.left + (dx === undefined ? r.width / 2 : dx), r.top - s.top + (dy === undefined ? r.height / 2 : dy)];
  }
  // A hand-made path: a curved Bézier with a gentle wobble that fades out near the target.
  function path(a, b, u, bend, seed) {
    const e = ease(u), dx = b[0] - a[0], dy = b[1] - a[1], len = Math.hypot(dx, dy) || 1;
    const nx = -dy / len, ny = dx / len, k = bend * len;
    const c1 = [a[0] + dx * 0.3 + nx * k, a[1] + dy * 0.3 + ny * k], c2 = [a[0] + dx * 0.75 + nx * k * 0.5, a[1] + dy * 0.75 + ny * k * 0.5];
    const m = 1 - e;
    let x = m * m * m * a[0] + 3 * m * m * e * c1[0] + 3 * m * e * e * c2[0] + e * e * e * b[0];
    let y = m * m * m * a[1] + 3 * m * m * e * c1[1] + 3 * m * e * e * c2[1] + e * e * e * b[1];
    const w = Math.sin(e * Math.PI) * 4.5;
    x += nx * w * Math.sin(e * Math.PI * 3 + seed); y += ny * w * Math.sin(e * Math.PI * 3 + seed);
    return [x, y];
  }
  function show(el, o, sc) { el.style.opacity = o; el.style.transform = sc === undefined ? '' : 'scale(' + sc + ')'; }
  // Shows one image of a window; the box height eases from the previous image's height (the real window resizes too).
  function frame(box, list, cur, since, prev, left, top, w) {
    list.forEach(x => { x.im.style.display = x === cur ? 'block' : 'none'; });
    const h = prev ? prev.h + (cur.h - prev.h) * ease(prog(since, 0, 0.18)) : cur.h;
    Object.assign($(box).style, { left: left + 'px', top: top + 'px', width: w * SCALE + 'px', height: h * SCALE + 'px' });
  }

  // Fixed targets, measured once in the full-screen layout with the browser shown.
  layout(0); $('browser').style.display = 'block'; $('browser').style.transform = '';
  const GH = center($('gh').querySelector('svg')), ASSET = center($('dlbadge')), CLOSE = center($('browser').querySelector('.close'));
  const SICON = center($('setupIcon').querySelector('img'));
  const START = [700, 230];
  const sLeft = Math.round((752 - W_SETUP * SCALE) / 2 + 40), sTop = 10;
  const aLeft = Math.round((752 - W_APP * SCALE) / 2 + 40), aTop = 70;
  const at = (l, tp, p) => [l + p[0] * SCALE, tp + p[1] * SCALE];
  const NEXT1 = at(sLeft, sTop, WIN.next1), NEXT2 = at(sLeft, sTop, WIN.next2), INSTALL = at(sLeft, sTop, WIN.install), FINISH = at(sLeft, sTop, WIN.finish);
  const TOGGLE = at(aLeft, aTop, WIN.toggle), XBTN = at(aLeft, aTop, [W_APP - 22, 12]);
  const setupAll = [welcomeImg].concat(checkImgs, [chooseImg], runImgs, [doneImg]), appAll = [offImg].concat(appImgs);

  window.render = function (t) {
    const k = t < T.grow[0] ? ease(prog(t, T.shrink[0], T.shrink[1])) : 1 - ease(prog(t, T.grow[0], T.grow[1]));
    layout(k);
    const sw = 1280 - 528 * k, sh = 720 - 32 * k;

    // browser and desktop icons
    const bOpen = prog(t, T.browser, T.browser + 0.3), bClose = prog(t, T.closeB, T.closeB + 0.22);
    const bVis = t < T.browser ? 0 : t < T.closeB ? ease(bOpen) : 1 - ease(bClose);
    show($('browser'), bVis, 0.9 + 0.1 * (t < T.closeB ? ease(bOpen) : 1 - ease(bClose)));
    $('browser').style.display = bVis > 0 ? '' : 'none';
    $('setupIcon').style.opacity = t < T.grow[0] ? ease(prog(t, T.iconIn, T.iconIn + 0.3)) : 1 - ease(prog(t, T.grow[0], T.grow[0] + 0.5));
    $('gh').querySelector('.sel').style.opacity = (t > T.dbl1 - 0.05 && t < T.browser + 0.3) ? 1 : 0;
    $('setupIcon').querySelector('.sel').style.opacity = (t > T.dbl2 - 0.05 && t < T.setupIn + 0.3) ? 1 : 0;

    // download
    const dp = prog(t, T.dl[0], T.dl[1]);
    $('dlpop').style.opacity = t < T.dl[0] ? 0 : t < T.toClose[0] ? ease(prog(t, T.dl[0], T.dl[0] + 0.2)) : 1 - ease(prog(t, T.toClose[0], T.toClose[0] + 0.3));
    $('dlbar').style.width = (dp * 100) + '%';
    $('dlst').textContent = dp < 1 ? Math.round(dp * 321) + ' ' + TXT.busy : TXT.done;
    $('dlbadge').classList.toggle('hot', t > T.toAsset[1] - 0.1 && t < T.dl[1]);
    $('browser').querySelector('.close').classList.toggle('hot', t > T.toClose[1] - 0.1 && t < T.closeB);

    // setup window: welcome, check page (ticking), choose, the run, "Up and running.", closed by "Finish"
    const su = $('setup');
    if (t >= T.setupIn && t < T.closeS + 0.25) {
      let cur = welcomeImg, prev = null, since = 1;
      checkStart.forEach((st, j) => { if (t >= st) cur = checkImgs[j]; });
      if (t >= T.chooseAt) cur = chooseImg;
      if (t >= T.runAt) {
        let i = 0; runStart.forEach((st, j) => { if (t >= st) i = j; });
        cur = runImgs[i]; prev = i ? runImgs[i - 1] : chooseImg; since = t - runStart[i];
      }
      if (t >= DONE) { cur = doneImg; prev = runImgs[runImgs.length - 1]; since = t - DONE; }
      frame('setup', setupAll, cur, since, prev, sLeft, sTop, W_SETUP);
      const inn = ease(prog(t, T.setupIn, T.setupIn + 0.25)), out = ease(prog(t, T.closeS, T.closeS + 0.2));
      show(su, inn * (1 - out), 0.94 + 0.06 * inn - 0.04 * out);
    } else su.style.opacity = 0;

    // app window: switched off, the click on the switch, iCUE restarts, on with 60 %
    const ap = $('app');
    if (t >= T.appIn && t < T.closeA + 0.25) {
      let cur = offImg, prev = null, since = 1;
      appStart.forEach((st, j) => { if (t >= st) { cur = appImgs[j]; prev = j ? appImgs[j - 1] : offImg; since = t - st; } });
      frame('app', appAll, cur, since, prev, aLeft, aTop, W_APP);
      const inn = ease(prog(t, T.appIn, T.appIn + 0.25)), out = ease(prog(t, T.closeA, T.closeA + 0.2));
      show(ap, inn * (1 - out), 0.94 + 0.06 * inn - 0.04 * out);
    } else ap.style.opacity = 0;

    // cursor
    const legs = [
      [T.toGh, START, GH, 0.22, 0.4], [T.toAsset, GH, ASSET, -0.16, 1.7], [T.toClose, ASSET, CLOSE, 0.12, 2.6],
      [T.toSetup, CLOSE, SICON, -0.12, 0.9], [T.toNext1, SICON, NEXT1, 0.18, 2.1], [T.toNext2, NEXT1, NEXT2, 0.1, 1.4],
      [T.toInstall, NEXT2, INSTALL, -0.1, 0.5], [T.toFinish, INSTALL, FINISH, -0.2, 1.2], [T.toToggle, FINISH, TOGGLE, 0.16, 0.7], [T.toX, TOGGLE, XBTN, -0.14, 2.2], [T.home, XBTN, START, 0.15, 2.8]
    ];
    let pos = START;
    for (const [span, a, b, bend, seed] of legs) {
      if (t >= span[1]) pos = b;
      else if (t >= span[0]) { pos = path(a, b, (t - span[0]) / (span[1] - span[0]), bend, seed); break; }
      else break;
    }
    pos = [Math.min(pos[0], sw - 20), Math.min(pos[1], sh - 28)];
    const c = $('cursor'); c.style.left = (pos[0] - 2) + 'px'; c.style.top = (pos[1] - 2) + 'px';

    // click ripple
    const clicks = [T.dbl1, T.dbl1 + 0.18, T.click2, T.click3, T.dbl2, T.dbl2 + 0.18, T.click4, T.click5, T.click6, T.click7, T.click8, T.click9];
    let r = 0; clicks.forEach(ct => { const u = (t - ct) / 0.35; if (u >= 0 && u < 1) r = Math.max(r, 1 - u); });
    const rp = $('ripple'); rp.style.left = pos[0] + 'px'; rp.style.top = pos[1] + 'px'; rp.style.opacity = r; rp.style.transform = 'scale(' + (1.4 - r * 0.8) + ')';
    c.style.transform = r > 0.75 ? 'scale(0.9)' : '';

    window.pump(t);
  };
})();
