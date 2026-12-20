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
  * { box-sizing: border-box; -webkit-tap-highlight-color: transparent; user-select: none; -webkit-user-select: none; }
  html, body {
    margin: 0; padding: 0; width: 100%; height: 100%; overflow: hidden;
    background: #0f172a; font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif;
    touch-action: none;
  }
  #stage {
    position: fixed; inset: 0; top: 58px; bottom: 0;
    background: #1e293b; overflow: hidden; touch-action: none;
  }
  canvas {
    position: absolute; inset: 0; width: 100%; height: 100%; touch-action: none;
  }
  #topbar {
    position: fixed; top: 0; left: 0; right: 0; height: 58px;
    background: rgba(255,255,255,0.97); border-bottom: 1px solid #cbd5e1;
    display: flex; align-items: center; gap: 6px; padding: 0 10px;
    overflow-x: auto; white-space: nowrap; z-index: 20;
    box-shadow: 0 2px 10px rgba(0,0,0,0.12);
  }
  .btn {
    border: 1px solid #cbd5e1; background: #fff; color: #0f172a;
    border-radius: 10px; padding: 7px 11px; font-size: 13px; font-weight: 600;
    display: inline-flex; align-items: center; gap: 4px; cursor: pointer; flex-shrink: 0;
  }
  .btn.active { background: #1d4ed8; color: #fff; border-color: #1d4ed8; }
  .dot {
    width: 28px; height: 28px; border-radius: 50%; border: 2px solid #cbd5e1;
    cursor: pointer; flex-shrink: 0;
  }
  .dot.active { border-color: #0f172a; box-shadow: 0 0 0 2px #38bdf8; transform: scale(1.1); }
  .sep { width: 1px; height: 26px; background: #e2e8f0; flex-shrink: 0; margin: 0 2px; }
  #status {
    font-size: 12px; font-weight: 700; padding: 4px 8px; border-radius: 999px;
    background: #fef3c7; color: #b45309; flex-shrink: 0;
  }
  #status.ok { background: #dcfce7; color: #15803d; }
  #pageLabel { font-size: 12.5px; font-weight: 700; color: #334155; min-width: 44px; text-align: center; flex-shrink: 0; }
  input[type=range] { width: 72px; accent-color: #1d4ed8; flex-shrink: 0; }
  #hint {
    position: fixed; bottom: 12px; right: 12px; z-index: 15;
    background: rgba(15,23,42,0.72); color: #f8fafc; font-size: 11.5px;
    padding: 5px 10px; border-radius: 999px; pointer-events: none;
  }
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
  <button class="btn" id="btnPalm" title="Chống chạm lòng bàn tay">👆 Bút &amp; Tay</button>
  <div class="sep"></div>
  <button class="btn" id="btnUndo" title="Hoàn tác">↩</button>
  <button class="btn" id="btnRedo" title="Làm lại">↪</button>
  <div class="sep"></div>
  <button class="btn" id="btnPrev">◀</button>
  <span id="pageLabel">1/1</span>
  <button class="btn" id="btnNext">▶</button>
  <button class="btn" id="btnAddPage">+</button>
  <button class="btn" id="btnSync" title="Đồng bộ lại màn hình">🔄</button>
</div>
<div id="stage">
  <canvas id="bgCanvas"></canvas>
  <canvas id="inkCanvas"></canvas>
</div>
<div id="hint">Mẹo: Chạm bút để viết • Bật "Chỉ bút" để tì tay thoải mái</div>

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
  const IS_WIRED = new URLSearchParams(location.search).get('wired') === '1' || location.hostname === '127.0.0.1';

  let ws = null;
  let penType = 'Regular';
  let color = '#FF111827';
  let thickness = 3.5;
  let opacity = 1.0;
  let isEraser = false;
  let stylusOnly = false;
  let autoSwitchedStylus = false;

  // World rectangle represented by the current Windows snapshot
  let world = { x: 0, y: 0, w: 1280, h: 720 };
  let view = { ox: 0, oy: 0, scale: 1 };
  let snapshotImg = new Image();
  let hasSnapshot = false;
  let localStrokes = []; // uncommitted strokes while waiting for next snapshot sync
  let activeStroke = null;
  let pendingPts = [];
  let flushTimer = null;
  let activePointerId = null;
  let lastEraseSend = 0;

  function resize() {
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    const w = stage.clientWidth;
    const h = stage.clientHeight;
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
    const cw = stage.clientWidth;
    const ch = stage.clientHeight;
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
    bgCtx.fillStyle = '#1e293b';
    bgCtx.fillRect(0, 0, cw, ch);
    if (hasSnapshot) {
      bgCtx.drawImage(snapshotImg, view.ox, view.oy, world.w * view.scale, world.h * view.scale);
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
    if (!flushTimer) flushTimer = setTimeout(flushPoints, 8);
  }

  function loadSnapshot(seq) {
    const img = new Image();
    img.onload = () => {
      snapshotImg = img;
      hasSnapshot = true;
      computeFit();
      drawBg();
      if (!activeStroke) { localStrokes = []; drawLocalInk(); }
    };
    img.src = `/snapshot?pin=${encodeURIComponent(PIN)}&seq=${seq || Date.now()}`;
  }

  function connectWs() {
    const proto = location.protocol === 'https:' ? 'wss:' : 'ws:';
    ws = new WebSocket(`${proto}//${location.host}/ws?pin=${encodeURIComponent(PIN)}`);
    ws.onopen = () => {
      statusEl.textContent = IS_WIRED ? '⚡ USB Cực nhạy' : '● Đã kết nối';
      statusEl.classList.add('ok');
      sendJson({ type: 'request_sync' });
    };
    ws.onclose = () => {
      statusEl.textContent = '● Mất kết nối';
      statusEl.classList.remove('ok');
      setTimeout(connectWs, 2000);
    };
    ws.onmessage = (ev) => {
      try {
        const msg = JSON.parse(ev.data);
        if (msg.type === 'sync') {
          world = { x: msg.worldX, y: msg.worldY, w: msg.worldW, h: msg.worldH };
          pageLabel.textContent = `${msg.pageIndex + 1}/${msg.pageCount}`;
          loadSnapshot(msg.seq);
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

  inkCanvas.addEventListener('pointerdown', (ev) => {
    if (ev.pointerType === 'pen' && !autoSwitchedStylus) {
      autoSwitchedStylus = true;
      stylusOnly = true;
      btnPalm.textContent = '🖊 Chỉ bút';
      btnPalm.classList.add('active');
    }
    if (stylusOnly && ev.pointerType === 'touch') return;
    if (activePointerId !== null) return;
    ev.preventDefault();
    activePointerId = ev.pointerId;
    inkCanvas.setPointerCapture(ev.pointerId);

    const [wx, wy] = clientToWorld(ev);
    if (isEraser) {
      sendJson({ type: 'erase_at', x: wx, y: wy, radius: Math.max(16, thickness * 3.0) / Math.max(0.25, view.scale) });
      return;
    }

    const p = ev.pointerType === 'pen' ? Math.max(0.08, Math.min(1, ev.pressure || 0.5)) : 0.55;
    const tx = ev.tiltX || 0, ty = ev.tiltY || 0, t = Date.now();
    activeStroke = { id: uuid(), penType, color, thickness, opacity, pts: [[wx, wy, p, tx, ty, t]] };
    pendingPts = [];
    sendJson({ type: 'stroke_begin', id: activeStroke.id, penType, color, thickness, opacity, x: wx, y: wy, p, tx, ty, t });
    drawLocalInk();
  }, { passive: false });

  inkCanvas.addEventListener('pointermove', (ev) => {
    if (ev.pointerId !== activePointerId) return;
    ev.preventDefault();

    const events = ev.getCoalescedEvents ? ev.getCoalescedEvents() : [ev];
    if (isEraser) {
      const now = Date.now();
      if (now - lastEraseSend >= 28) {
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
    if (ev.pointerId !== activePointerId) return;
    ev.preventDefault();
    activePointerId = null;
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
    stylusOnly = !stylusOnly;
    btnPalm.textContent = stylusOnly ? '🖊 Chỉ bút' : '👆 Bút & Tay';
    btnPalm.classList.toggle('active', stylusOnly);
  };
  document.getElementById('btnUndo').onclick = () => { localStrokes = []; sendJson({ type: 'undo' }); };
  document.getElementById('btnRedo').onclick = () => { localStrokes = []; sendJson({ type: 'redo' }); };
  document.getElementById('btnPrev').onclick = () => { localStrokes = []; sendJson({ type: 'page_prev' }); };
  document.getElementById('btnNext').onclick = () => { localStrokes = []; sendJson({ type: 'page_next' }); };
  document.getElementById('btnAddPage').onclick = () => { localStrokes = []; sendJson({ type: 'page_add' }); };
  document.getElementById('btnSync').onclick = () => { localStrokes = []; sendJson({ type: 'request_sync' }); };

  window.addEventListener('resize', resize);
  resize();
  connectWs();
})();
</script>
</body>
</html>
""";
}
