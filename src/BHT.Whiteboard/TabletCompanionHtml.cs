namespace BHT.Whiteboard;

public static class TabletCompanionHtml
{
    public static string BuildPageHtml(string pin) => $$"""
<!DOCTYPE html>
<html lang="vi">
<head>
<meta charset="utf-8"/>
<meta name="viewport" content="width=device-width,initial-scale=1,maximum-scale=1,user-scalable=no,viewport-fit=cover"/>
<meta name="apple-mobile-web-app-capable" content="yes"/>
<meta name="apple-mobile-web-app-status-bar-style" content="black-translucent"/>
<title>BHT Digital Whiteboard — Bảng viết Máy tính bảng</title>
<style>
  * {
    box-sizing: border-box;
    -webkit-tap-highlight-color: transparent;
    user-select: none;
    -webkit-user-select: none;
    -webkit-touch-callout: none;
  }
  html, body {
    margin: 0; padding: 0; width: 100%; height: 100%; overflow: hidden;
    background: #0f172a;
    font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif;
    touch-action: none;
    overscroll-behavior: none;
    position: fixed; inset: 0;
  }
  #stage {
    position: fixed; inset: 0; top: 56px; bottom: 0;
    background: #0f172a; overflow: hidden;
    touch-action: none;
    -webkit-touch-callout: none;
  }
  body.immersive #stage { top: 0; }
  body.immersive #topbar { transform: translateY(-100%); pointer-events: none; }
  canvas {
    position: absolute; inset: 0; width: 100%; height: 100%;
    touch-action: none;
    -webkit-touch-callout: none;
  }
  #topbar {
    position: fixed; top: 0; left: 0; right: 0; height: 56px;
    background: rgba(255,255,255,0.97); border-bottom: 1px solid #cbd5e1;
    display: flex; align-items: center; gap: 6px; padding: 0 10px;
    overflow-x: auto; white-space: nowrap; z-index: 20;
    box-shadow: 0 2px 10px rgba(0,0,0,0.12);
    transition: transform 0.18s ease;
    touch-action: pan-x;
  }
  #fabShowBar {
    display: none;
    position: fixed; top: 10px; right: 10px; z-index: 30;
    border: 1px solid rgba(255,255,255,0.35);
    background: rgba(15,23,42,0.78); color: #f8fafc;
    border-radius: 999px; padding: 7px 12px; font-size: 13px; font-weight: 700;
    backdrop-filter: blur(6px);
  }
  body.immersive #fabShowBar { display: inline-flex; align-items: center; gap: 4px; }
  .btn {
    border: 1px solid #cbd5e1; background: #fff; color: #0f172a;
    border-radius: 10px; padding: 7px 10px; font-size: 13px; font-weight: 600;
    display: inline-flex; align-items: center; gap: 4px; cursor: pointer; flex-shrink: 0;
  }
  .btn.active { background: #1d4ed8; color: #fff; border-color: #1d4ed8; }
  .btn.palm-on { background: #15803d; color: #fff; border-color: #15803d; }
  .btn.palm-auto { background: #0369a1; color: #fff; border-color: #0369a1; }
  .dot {
    width: 26px; height: 26px; border-radius: 50%; border: 2px solid #cbd5e1;
    cursor: pointer; flex-shrink: 0;
  }
  .dot.active { border-color: #0f172a; box-shadow: 0 0 0 2px #38bdf8; transform: scale(1.1); }
  .sep { width: 1px; height: 24px; background: #e2e8f0; flex-shrink: 0; margin: 0 2px; }
  #status {
    font-size: 12px; font-weight: 700; padding: 4px 8px; border-radius: 999px;
    background: #fef3c7; color: #b45309; flex-shrink: 0;
  }
  #status.ok { background: #dcfce7; color: #15803d; }
  #pageLabel { font-size: 12.5px; font-weight: 700; color: #334155; min-width: 42px; text-align: center; flex-shrink: 0; }
  input[type=range] { width: 68px; accent-color: #1d4ed8; flex-shrink: 0; }
  #hint {
    position: fixed; bottom: 12px; left: 50%; transform: translateX(-50%); z-index: 15;
    background: rgba(15,23,42,0.78); color: #f8fafc; font-size: 12px; font-weight: 600;
    padding: 6px 12px; border-radius: 999px; pointer-events: none;
    transition: opacity 0.25s ease;
    white-space: nowrap; max-width: 94vw; overflow: hidden; text-overflow: ellipsis;
  }
  #hint.fade { opacity: 0; }
</style>
</head>
<body>
<div id="topbar">
  <span id="status">● Đang nối...</span>
  <div class="sep"></div>
  <button class="btn active" id="penReg" data-pen="Regular">🖊 Bút bi</button>
  <button class="btn" id="penFnt" data-pen="Fountain">🖋 Bút mực</button>
  <button class="btn" id="penHl" data-pen="Highlighter">🖍 Highlight</button>
  <button class="btn" id="toolErase">🧽 Tẩy</button>
  <div class="sep"></div>
  <div class="dot active" data-col="#FF111827" style="background:#111827" title="Đen"></div>
  <div class="dot" data-col="#FF1D4ED8" style="background:#1D4ED8" title="Xanh"></div>
  <div class="dot" data-col="#FFDC2626" style="background:#DC2626" title="Đỏ"></div>
  <div class="dot" data-col="#FF059669" style="background:#059669" title="Xanh lá"></div>
  <div class="dot" data-col="#FFFACC15" style="background:#FACC15" title="Vàng"></div>
  <div class="sep"></div>
  <input id="thickSlider" type="range" min="1.5" max="24" step="0.5" value="3.5" title="Độ dày nét"/>
  <button class="btn palm-on" id="btnPalm" title="Chế độ chống tì tay">🛡 Chỉ bút</button>
  <div class="sep"></div>
  <button class="btn" id="btnUndo" title="Hoàn tác">↩</button>
  <button class="btn" id="btnRedo" title="Làm lại">↪</button>
  <div class="sep"></div>
  <button class="btn" id="btnPrev">◀</button>
  <span id="pageLabel">1/1</span>
  <button class="btn" id="btnNext">▶</button>
  <button class="btn" id="btnAddPage">+</button>
  <button class="btn" id="btnSync" title="Đồng bộ lại màn hình">🔄</button>
  <button class="btn" id="btnFull" title="Ẩn/hiện thanh công cụ để xem toàn màn hình">⛶</button>
</div>
<button id="fabShowBar" title="Hiện thanh công cụ">☰ Thanh bút</button>
<div id="stage">
  <canvas id="bgCanvas"></canvas>
  <canvas id="inkCanvas"></canvas>
</div>
<div id="hint">🛡 Đang bật Chống tì tay (Chỉ bút) — Tì tay thoải mái, chỉ ngòi bút mới vẽ</div>

<script>
(() => {
  const PIN = {{System.Text.Json.JsonSerializer.Serialize(pin)}};
  const statusEl = document.getElementById('status');
  const pageLabel = document.getElementById('pageLabel');
  const stage = document.getElementById('stage');
  const bgCanvas = document.getElementById('bgCanvas');
  const inkCanvas = document.getElementById('inkCanvas');
  const bgCtx = bgCanvas.getContext('2d');
  const inkCtx = inkCanvas.getContext('2d', { desynchronized: true }) || inkCanvas.getContext('2d');
  const thickSlider = document.getElementById('thickSlider');
  const btnPalm = document.getElementById('btnPalm');
  const hintEl = document.getElementById('hint');
  const IS_WIRED = new URLSearchParams(location.search).get('wired') === '1' || location.hostname === '127.0.0.1';

  let ws = null;
  let penType = 'Regular';
  let color = '#FF111827';
  let thickness = 3.5;
  let opacity = 1.0;
  let isEraser = false;

  // Palm rejection modes:
  // 'pen'  (default) -> ONLY stylus/pen & mouse can draw. 100% immune to palm resting!
  // 'auto'           -> Rejects palms by contact size + pen hover/grace window + retroactive cancel
  // 'all'            -> Both finger touch and pen can draw
  let palmMode = 'pen';
  let lastPenTime = 0;
  let lastTouchTime = 0;
  let isPenDown = false;
  const PALM_GRACE_MS = 850;
  const PALM_SIZE_PX = 24;
  const RETRO_CANCEL_MS = 180;

  let world = { x: 0, y: 0, w: 1280, h: 720 };
  let view = { ox: 0, oy: 0, scale: 1 };
  let snapshotDrawable = null;
  let snapshotObjectUrl = null;
  let hasSnapshot = false;
  let lastBinaryFrameAt = 0;
  let fallbackSnapTimer = null;
  let decodeChain = Promise.resolve();
  let latestFrameSeq = -1;

  let localStrokes = []; // uncommitted strokes waiting for PC frame ACK
  let activeStroke = null;
  let activePointerId = null;
  let activePointerType = null;
  let activeStrokeStartAt = 0;
  let pendingPts = [];
  let flushTimer = null;
  let lastEraseSend = 0;
  let hintTimer = null;

  function showHint(text, autoFadeMs = 3600) {
    hintEl.textContent = text;
    hintEl.classList.remove('fade');
    if (hintTimer) clearTimeout(hintTimer);
    if (autoFadeMs > 0) {
      hintTimer = setTimeout(() => hintEl.classList.add('fade'), autoFadeMs);
    }
  }

  function updatePalmButton() {
    btnPalm.classList.remove('palm-on', 'palm-auto', 'active');
    if (palmMode === 'pen') {
      btnPalm.textContent = '🛡 Chỉ bút';
      btnPalm.classList.add('palm-on');
      btnPalm.title = 'Chống tì tay tuyệt đối — Chỉ nhận ngòi bút cảm ứng';
    } else if (palmMode === 'auto') {
      btnPalm.textContent = '✋ Tự động';
      btnPalm.classList.add('palm-auto');
      btnPalm.title = 'Cho phép ngón tay nhưng tự loại bỏ lòng bàn tay & khi có bút';
    } else {
      btnPalm.textContent = '👆 Bút & Tay';
      btnPalm.title = 'Cho phép vẽ bằng cả tay lẫn bút (không chống tì tay)';
    }
  }

  function resize() {
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    const w = Math.max(1, stage.clientWidth);
    const h = Math.max(1, stage.clientHeight);
    bgCanvas.width = Math.max(1, Math.round(w * dpr));
    bgCanvas.height = Math.max(1, Math.round(h * dpr));
    inkCanvas.width = bgCanvas.width;
    inkCanvas.height = bgCanvas.height;
    bgCtx.setTransform(dpr, 0, 0, dpr, 0, 0);
    inkCtx.setTransform(dpr, 0, 0, dpr, 0, 0);
    computeFit();
    drawBg();
    drawLocalInk();
  }

  function computeFit() {
    const cw = Math.max(1, stage.clientWidth);
    const ch = Math.max(1, stage.clientHeight);
    const sx = cw / Math.max(1, world.w);
    const sy = ch / Math.max(1, world.h);
    const s = Math.min(sx, sy);
    view.scale = s;
    view.ox = (cw - world.w * s) * 0.5;
    view.oy = (ch - world.h * s) * 0.5;
  }

  function cssColor(argb, op) {
    let hex = argb.startsWith('#') ? argb.slice(1) : argb;
    if (hex.length === 8) hex = hex.slice(2);
    const r = parseInt(hex.slice(0,2), 16) || 0;
    const g = parseInt(hex.slice(2,4), 16) || 0;
    const b = parseInt(hex.slice(4,6), 16) || 0;
    return `rgba(${r},${g},${b},${op})`;
  }

  function drawBg() {
    const cw = stage.clientWidth;
    const ch = stage.clientHeight;
    bgCtx.fillStyle = '#0f172a';
    bgCtx.fillRect(0, 0, cw, ch);
    if (hasSnapshot && snapshotDrawable) {
      bgCtx.drawImage(snapshotDrawable, view.ox, view.oy, world.w * view.scale, world.h * view.scale);
      bgCtx.strokeStyle = 'rgba(148,163,184,0.35)';
      bgCtx.lineWidth = 1;
      bgCtx.strokeRect(view.ox, view.oy, world.w * view.scale, world.h * view.scale);
    } else {
      bgCtx.fillStyle = '#ffffff';
      bgCtx.fillRect(view.ox, view.oy, world.w * view.scale, world.h * view.scale);
    }
  }

  function drawStrokePath(ctx, st) {
    const pts = st.pts;
    if (!pts || pts.length === 0) return;
    ctx.save();
    ctx.lineCap = 'round';
    ctx.lineJoin = 'round';
    ctx.strokeStyle = cssColor(st.color, st.opacity);
    if (pts.length === 1) {
      const px = view.ox + (pts[0][0] - world.x) * view.scale;
      const py = view.oy + (pts[0][1] - world.y) * view.scale;
      const rad = Math.max(0.8, st.thickness * view.scale * 0.5 * (st.penType === 'Fountain' ? (0.65 + pts[0][2] * 0.9) : 1));
      ctx.fillStyle = cssColor(st.color, st.opacity);
      ctx.beginPath(); ctx.arc(px, py, rad, 0, Math.PI * 2); ctx.fill();
      ctx.restore();
      return;
    }
    for (let i = 1; i < pts.length; i++) {
      const a = pts[i - 1], b = pts[i];
      const ax = view.ox + (a[0] - world.x) * view.scale;
      const ay = view.oy + (a[1] - world.y) * view.scale;
      const bx = view.ox + (b[0] - world.x) * view.scale;
      const by = view.oy + (b[1] - world.y) * view.scale;
      const pFactor = st.penType === 'Fountain' ? (0.45 + ((a[2] + b[2]) * 0.5) * 1.15) : 1.0;
      ctx.lineWidth = Math.max(0.9, st.thickness * view.scale * pFactor);
      ctx.beginPath();
      ctx.moveTo(ax, ay);
      ctx.lineTo(bx, by);
      ctx.stroke();
    }
    ctx.restore();
  }

  function drawLocalInk() {
    inkCtx.clearRect(0, 0, stage.clientWidth, stage.clientHeight);
    for (const st of localStrokes) drawStrokePath(inkCtx, st);
    if (activeStroke) drawStrokePath(inkCtx, activeStroke);
  }

  function clientToWorld(ev) {
    const rect = stage.getBoundingClientRect();
    const cx = ev.clientX - rect.left;
    const cy = ev.clientY - rect.top;
    return [
      world.x + (cx - view.ox) / Math.max(0.01, view.scale),
      world.y + (cy - view.oy) / Math.max(0.01, view.scale)
    ];
  }

  function sendJson(obj) {
    if (ws && ws.readyState === 1) ws.send(JSON.stringify(obj));
  }

  function flushPoints() {
    if (flushTimer) { clearTimeout(flushTimer); flushTimer = null; }
    if (activeStroke && pendingPts.length > 0) {
      sendJson({ type: 'stroke_points', id: activeStroke.id, pts: pendingPts });
      pendingPts = [];
    }
  }

  function scheduleFlush() {
    if (IS_WIRED) { flushPoints(); return; }
    if (!flushTimer) flushTimer = setTimeout(flushPoints, 6);
  }

  function pruneAckedStrokes(acked) {
    if (!acked || !Array.isArray(acked) || acked.length === 0) return;
    const ackSet = new Set(acked);
    localStrokes = localStrokes.filter(s => !ackSet.has(s.id));
  }

  function applyMirrorFrame(drawable, meta, oldUrlToRevoke) {
    if (typeof meta.seq === 'number' && meta.seq < latestFrameSeq) {
      if (drawable && typeof drawable.close === 'function') { try { drawable.close(); } catch {} }
      if (oldUrlToRevoke) URL.revokeObjectURL(oldUrlToRevoke);
      return;
    }
    if (typeof meta.seq === 'number') latestFrameSeq = meta.seq;

    const prev = snapshotDrawable;
    const prevUrl = snapshotObjectUrl;
    snapshotDrawable = drawable;
    snapshotObjectUrl = oldUrlToRevoke || null;
    hasSnapshot = true;

    world = { x: meta.worldX, y: meta.worldY, w: Math.max(1, meta.worldW), h: Math.max(1, meta.worldH) };
    if (typeof meta.pageIndex === 'number' && typeof meta.pageCount === 'number') {
      pageLabel.textContent = `${meta.pageIndex + 1}/${meta.pageCount}`;
    }

    if (meta.acked && meta.acked.length > 0) {
      pruneAckedStrokes(meta.acked);
    } else if (!activeStroke && localStrokes.length > 0 && meta.clearUnacked) {
      localStrokes = [];
    }

    computeFit();
    drawBg();
    drawLocalInk();

    if (prev && typeof prev.close === 'function') { try { prev.close(); } catch {} }
    if (prevUrl) URL.revokeObjectURL(prevUrl);
  }

  function handleBinaryFrame(arrayBuffer) {
    if (!arrayBuffer || arrayBuffer.byteLength < 8) return;
    const dv = new DataView(arrayBuffer);
    const headerLen = dv.getUint32(0, false);
    if (headerLen <= 0 || 4 + headerLen >= arrayBuffer.byteLength) return;

    const headerBytes = new Uint8Array(arrayBuffer, 4, headerLen);
    const meta = JSON.parse(new TextDecoder('utf-8').decode(headerBytes));
    const jpgSlice = arrayBuffer.slice(4 + headerLen);
    lastBinaryFrameAt = Date.now();
    if (fallbackSnapTimer) { clearTimeout(fallbackSnapTimer); fallbackSnapTimer = null; }

    decodeChain = decodeChain.then(async () => {
      const blob = new Blob([jpgSlice], { type: 'image/jpeg' });
      if (window.createImageBitmap) {
        try {
          const bmp = await createImageBitmap(blob);
          applyMirrorFrame(bmp, meta, null);
          return;
        } catch {}
      }
      await new Promise((resolve) => {
        const url = URL.createObjectURL(blob);
        const img = new Image();
        img.onload = () => { applyMirrorFrame(img, meta, url); resolve(); };
        img.onerror = () => { URL.revokeObjectURL(url); resolve(); };
        img.src = url;
      });
    }).catch(() => {});
  }

  function loadSnapshotFallback(meta) {
    const img = new Image();
    img.onload = () => {
      applyMirrorFrame(img, Object.assign({}, meta, { clearUnacked: !meta.acked }), null);
    };
    img.src = `/snapshot?pin=${encodeURIComponent(PIN)}&seq=${meta.seq || Date.now()}`;
  }

  function connectWs() {
    const proto = location.protocol === 'https:' ? 'wss:' : 'ws:';
    ws = new WebSocket(`${proto}//${location.host}/ws?pin=${encodeURIComponent(PIN)}`);
    ws.binaryType = 'arraybuffer';
    ws.onopen = () => {
      statusEl.textContent = IS_WIRED ? '⚡ USB Cực nhạy' : '● Đồng bộ trực tiếp';
      statusEl.classList.add('ok');
      latestFrameSeq = -1;
      sendJson({ type: 'request_sync' });
    };
    ws.onclose = () => {
      statusEl.textContent = '● Mất kết nối';
      statusEl.classList.remove('ok');
      setTimeout(connectWs, 1500);
    };
    ws.onmessage = (ev) => {
      try {
        if (ev.data instanceof ArrayBuffer) {
          handleBinaryFrame(ev.data);
          return;
        }
        const msg = JSON.parse(ev.data);
        if (msg.type === 'sync') {
          world = { x: msg.worldX, y: msg.worldY, w: Math.max(1, msg.worldW), h: Math.max(1, msg.worldH) };
          pageLabel.textContent = `${msg.pageIndex + 1}/${msg.pageCount}`;
          if (msg.acked) pruneAckedStrokes(msg.acked);
          computeFit();
          drawBg();
          if (fallbackSnapTimer) clearTimeout(fallbackSnapTimer);
          const syncAt = Date.now();
          fallbackSnapTimer = setTimeout(() => {
            if (lastBinaryFrameAt < syncAt) loadSnapshotFallback(msg);
          }, 350);
        }
      } catch {}
    };
  }

  function uuid() {
    if (crypto && crypto.randomUUID) return crypto.randomUUID();
    return 'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'.replace(/[xy]/g, c => {
      const r = Math.random() * 16 | 0;
      return (c === 'x' ? r : (r & 0x3 | 0x8)).toString(16);
    });
  }

  function isPalmTouch(ev) {
    const now = Date.now();
    if (ev.pointerType === 'pen') return false;
    if (ev.pointerType === 'mouse') {
      // Suppress synthetic mouse events synthesized by mobile browsers after a touch
      return (now - lastTouchTime) < 600;
    }
    if (ev.pointerType === 'touch') {
      lastTouchTime = now;
      if (palmMode === 'pen') return true;
      if (palmMode === 'auto') {
        if (isPenDown || (now - lastPenTime) < PALM_GRACE_MS) return true;
        const w = ev.width || 0;
        const h = ev.height || 0;
        if (w > PALM_SIZE_PX || h > PALM_SIZE_PX) return true;
      }
    }
    return false;
  }

  function cancelActiveStrokeForPalm() {
    if (activeStroke) {
      sendJson({ type: 'stroke_cancel', id: activeStroke.id });
      activeStroke = null;
      pendingPts = [];
      if (flushTimer) { clearTimeout(flushTimer); flushTimer = null; }
      drawLocalInk();
    }
    activePointerId = null;
    activePointerType = null;
  }

  // Track pen hovering above screen (Apple Pencil Hover / S Pen Air View)
  function trackPenProximity(ev) {
    if (ev.pointerType === 'pen') {
      lastPenTime = Date.now();
    }
  }
  stage.addEventListener('pointerover', trackPenProximity, { passive: true });
  stage.addEventListener('pointerenter', trackPenProximity, { passive: true });

  // Prevent iOS Safari / Android Chrome zoom, scroll, callout, pull-to-refresh, context menu inside stage
  ['touchstart','touchmove','touchend','touchcancel','gesturestart','gesturechange','gestureend','contextmenu','selectstart','dblclick'].forEach(evt => {
    stage.addEventListener(evt, (e) => { e.preventDefault(); }, { passive: false });
  });

  inkCanvas.addEventListener('pointerdown', (ev) => {
    ev.preventDefault();
    const now = Date.now();

    if (ev.pointerType === 'pen') {
      lastPenTime = now;
      isPenDown = true;
      // Retroactively cancel accidental palm touch that started right before stylus touched down
      if (activePointerId !== null && activePointerType === 'touch' && (now - activeStrokeStartAt) <= RETRO_CANCEL_MS) {
        cancelActiveStrokeForPalm();
      }
    }

    if (isPalmTouch(ev)) {
      if (palmMode === 'pen' && ev.pointerType === 'touch') {
        showHint('🛡 Đã chặn chạm tay (Chế độ Chỉ bút — đổi ở nút 🛡 nếu muốn vẽ bằng tay)', 2400);
      }
      return;
    }

    if (activePointerId !== null) return;
    activePointerId = ev.pointerId;
    activePointerType = ev.pointerType;
    activeStrokeStartAt = now;
    try { inkCanvas.setPointerCapture(ev.pointerId); } catch {}

    const [wx, wy] = clientToWorld(ev);
    if (isEraser) {
      sendJson({ type: 'erase_at', x: wx, y: wy, radius: Math.max(16, thickness * 3.0) / Math.max(0.25, view.scale) });
      return;
    }

    const p = ev.pointerType === 'pen' ? Math.max(0.08, Math.min(1, ev.pressure || 0.5)) : 0.55;
    const tx = ev.tiltX || 0, ty = ev.tiltY || 0, t = now;
    activeStroke = { id: uuid(), penType, color, thickness, opacity, pts: [[wx, wy, p, tx, ty, t]] };
    pendingPts = [];
    sendJson({ type: 'stroke_begin', id: activeStroke.id, penType, color, thickness, opacity, x: wx, y: wy, p, tx, ty, t });
    drawLocalInk();
  }, { passive: false });

  inkCanvas.addEventListener('pointermove', (ev) => {
    if (ev.pointerType === 'pen') lastPenTime = Date.now();
    if (ev.pointerId !== activePointerId) {
      if (ev.pointerType === 'touch') ev.preventDefault();
      return;
    }
    ev.preventDefault();

    // If in Auto mode and contact widened into a palm mid-stroke right at start, drop it
    if (palmMode === 'auto' && ev.pointerType === 'touch' && ((ev.width || 0) > PALM_SIZE_PX + 8 || (ev.height || 0) > PALM_SIZE_PX + 8) && (Date.now() - activeStrokeStartAt) <= RETRO_CANCEL_MS) {
      cancelActiveStrokeForPalm();
      return;
    }

    const events = ev.getCoalescedEvents ? ev.getCoalescedEvents() : [ev];
    if (isEraser) {
      const now = Date.now();
      if (now - lastEraseSend >= 26) {
        lastEraseSend = now;
        const [wx, wy] = clientToWorld(ev);
        sendJson({ type: 'erase_at', x: wx, y: wy, radius: Math.max(16, thickness * 3.0) / Math.max(0.25, view.scale) });
      }
      return;
    }

    if (!activeStroke) return;
    for (const ce of events) {
      const [wx, wy] = clientToWorld(ce);
      const p = ce.pointerType === 'pen' ? Math.max(0.08, Math.min(1, ce.pressure || 0.5)) : 0.55;
      const pt = [wx, wy, p, ce.tiltX || 0, ce.tiltY || 0, Date.now()];
      activeStroke.pts.push(pt);
      pendingPts.push(pt);
    }
    scheduleFlush();
    drawLocalInk();
  }, { passive: false });

  function finishPointer(ev) {
    if (ev.pointerType === 'pen') {
      isPenDown = false;
      lastPenTime = Date.now();
    }
    if (ev.pointerId !== activePointerId) return;
    ev.preventDefault();
    activePointerId = null;
    activePointerType = null;
    if (isEraser) { sendJson({ type: 'request_sync' }); return; }
    if (!activeStroke) return;
    flushPoints();
    sendJson({ type: 'stroke_end', id: activeStroke.id });
    localStrokes.push(activeStroke);
    activeStroke = null;
    drawLocalInk();
  }
  inkCanvas.addEventListener('pointerup', finishPointer, { passive: false });
  inkCanvas.addEventListener('pointercancel', finishPointer, { passive: false });

  // Toolbar controls
  function selectToolBtn(id) {
    ['penReg','penFnt','penHl','toolErase'].forEach(k => document.getElementById(k).classList.toggle('active', k === id));
  }
  document.getElementById('penReg').onclick = () => { isEraser = false; penType = 'Regular'; opacity = 1.0; if (thickness > 12) { thickness = 3.5; thickSlider.value = 3.5; } selectToolBtn('penReg'); };
  document.getElementById('penFnt').onclick = () => { isEraser = false; penType = 'Fountain'; opacity = 1.0; if (thickness > 12) { thickness = 3.8; thickSlider.value = 3.8; } selectToolBtn('penFnt'); };
  document.getElementById('penHl').onclick = () => { isEraser = false; penType = 'Highlighter'; opacity = 0.42; if (thickness < 12) { thickness = 18; thickSlider.value = 18; } selectToolBtn('penHl'); };
  document.getElementById('toolErase').onclick = () => { isEraser = true; selectToolBtn('toolErase'); };

  document.querySelectorAll('.dot').forEach(d => {
    d.onclick = () => {
      color = d.dataset.col;
      isEraser = false;
      document.querySelectorAll('.dot').forEach(x => x.classList.toggle('active', x === d));
      if (penType === 'Highlighter') selectToolBtn('penHl');
      else if (penType === 'Fountain') selectToolBtn('penFnt');
      else selectToolBtn('penReg');
    };
  });

  thickSlider.oninput = () => { thickness = parseFloat(thickSlider.value) || 3.5; };
  btnPalm.onclick = () => {
    if (palmMode === 'pen') {
      palmMode = 'auto';
      showHint('✋ Tự động: Tự bỏ qua lòng bàn tay & tạm khóa tay khi dùng bút');
    } else if (palmMode === 'auto') {
      palmMode = 'all';
      showHint('👆 Bút & Tay: Cho phép vẽ bằng cả ngón tay lẫn bút cảm ứng');
    } else {
      palmMode = 'pen';
      showHint('🛡 Chỉ bút (Chống tì tay tuyệt đối): Tì tay thoải mái, chỉ ngòi bút mới vẽ');
    }
    updatePalmButton();
  };

  function toggleImmersive() {
    document.body.classList.toggle('immersive');
    setTimeout(resize, 60);
  }
  document.getElementById('btnFull').onclick = toggleImmersive;
  document.getElementById('fabShowBar').onclick = toggleImmersive;

  document.getElementById('btnUndo').onclick = () => { localStrokes = []; sendJson({ type: 'undo' }); };
  document.getElementById('btnRedo').onclick = () => { localStrokes = []; sendJson({ type: 'redo' }); };
  document.getElementById('btnPrev').onclick = () => { localStrokes = []; sendJson({ type: 'page_prev' }); };
  document.getElementById('btnNext').onclick = () => { localStrokes = []; sendJson({ type: 'page_next' }); };
  document.getElementById('btnAddPage').onclick = () => { localStrokes = []; sendJson({ type: 'page_add' }); };
  document.getElementById('btnSync').onclick = () => { localStrokes = []; sendJson({ type: 'request_sync' }); };

  window.addEventListener('resize', resize);
  updatePalmButton();
  resize();
  connectWs();
  showHint('🛡 Đang bật Chống tì tay (Chỉ bút) — Màn hình đồng bộ y hệt máy tính', 4200);
})();
</script>
</body>
</html>
""";
}
