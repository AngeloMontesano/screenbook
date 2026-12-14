// Screenshot editor: annotations are kept as objects (doc.objects) on top of the untouched original,
// so they stay editable after saving. Saving renders a flat PNG that replaces the screenshot file.

const COLORS = ['#E24B4A', '#EF9F27', '#639922', '#378ADD', '#7F77DD', '#2C2C2A', '#FFFFFF'];
const HL_COLORS = ['#FFE45C', '#9BE38B', '#FF9EC7', '#8FD3FF'];

const ICONS = {
  select: '<path d="M5 3l11 6.5-5 1.3-2.4 4.7z"/>',
  arrow: '<path d="M4 16L15 5M8.5 5H15v6.5"/>',
  rect: '<rect x="3.5" y="5" width="13" height="10" rx="1.5"/>',
  ellipse: '<ellipse cx="10" cy="10" rx="7" ry="5.5"/>',
  line: '<path d="M4 16L16 4"/>',
  text: '<path d="M5 5h10M10 5v11"/>',
  step: '<circle cx="10" cy="10" r="7"/><path d="M8.8 7.6l1.6-1.1v7"/>',
  highlight: '<path d="M4 17h12M6.5 13l6-7.5 3 2.6-6.6 6.9H6.5z"/>',
  blur: '<rect x="3.5" y="3.5" width="13" height="13" rx="1.5"/><path d="M3.5 8h13M3.5 12h13M8 3.5v13M12 3.5v13"/>',
  crop: '<path d="M6 2v12h12M2 6h12v12"/>',
  redact: '<path d="M10 2.5l6 2.4v4.6c0 3.8-2.6 6.6-6 8-3.4-1.4-6-4.2-6-8V4.9z"/><path d="M7 9.5h6"/>',
  ocr: '<path d="M3 7V4.5A1.5 1.5 0 014.5 3H7M13 3h2.5A1.5 1.5 0 0117 4.5V7M17 13v2.5a1.5 1.5 0 01-1.5 1.5H13M7 17H4.5A1.5 1.5 0 013 15.5V13"/><path d="M7 7.5h6M10 7.5v5.5"/>',
  magnify: '<circle cx="6" cy="13" r="2.5"/><circle cx="13" cy="7" r="4.5"/><path d="M8 11.4l1.9-1.6"/>',
  pick: '<path d="M13.5 3.5l3 3-2 2-3-3zM11.5 5.5l3 3-7 7H4.5v-3z"/>',
  frame: '<rect x="3" y="3" width="12" height="12" rx="2.5"/><path d="M17.5 6v9.5a2 2 0 01-2 2H6"/>',
  undo: '<path d="M8 5L4 9l4 4M4 9h8a4 4 0 010 8h-2"/>',
  redo: '<path d="M12 5l4 4-4 4M16 9H8a4 4 0 000 8h2"/>',
  back: '<path d="M12.5 4l-6 6 6 6"/>',
  minus: '<path d="M5 10h10"/>',
  plus: '<path d="M5 10h10M10 5v10"/>',
  trash: '<path d="M4 6h12M8 6V4h4v2M6 6l1 10h6l1-10"/>',
};
const icon = (name, size = 18) =>
  `<svg viewBox="0 0 20 20" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round">${ICONS[name]}</svg>`;

const TOOLS = [
  ['select', 'v', 'Auswählen und verschieben'],
  ['arrow', 'a', 'Pfeil'],
  ['rect', 'r', 'Rechteck'],
  ['ellipse', 'e', 'Ellipse'],
  ['line', 'l', 'Linie'],
  ['text', 't', 'Text'],
  ['step', 'n', 'Nummer / Schritt'],
  ['highlight', 'h', 'Textmarker'],
  ['magnify', 'z', 'Lupe'],
  ['blur', 'x', 'Verpixeln / Weichzeichnen'],
  ['crop', 'c', 'Zuschneiden'],
  ['redact', 'd', 'Sensible Daten schwärzen'],
  ['ocr', 'o', 'Text erkennen und kopieren'],
  ['pick', 'i', 'Farbpipette'],
];

// What auto-redact looks for in the recognized text of the original image.
const REDACT_RULES = {
  email: { label: 'E-Mail-Adressen', re: /[A-Z0-9._%+-]+@[A-Z0-9.-]+\.[A-Z]{2,}/gi },
  ip: { label: 'IP-Adressen', re: /\b(?:\d{1,3}\.){3}\d{1,3}\b/g },
  iban: { label: 'IBAN', re: /\b[A-Z]{2}\d{2}(?:\s?[A-Z0-9]{4}){3,7}(?:\s?[A-Z0-9]{1,4})?\b/g },
  phone: { label: 'Telefonnummern', re: /(?:\+|\b00)?\d[\d \/().-]{6,}\d/g },
};
const TOOL_KEYS = Object.fromEntries(TOOLS.map(([id, key]) => [key, id]));
const BOX_TYPES = ['rect', 'ellipse', 'highlight', 'blur'];
const SHADOW_TYPES = ['rect', 'ellipse', 'line', 'arrow', 'step', 'text', 'magnify'];
const SEGMENT_TYPES = ['line', 'arrow'];

let api = null;
let root, scroller, stage, canvas, overlay, propsEl, trayEl, titleEl, badgeEl, restoreBtn, zoomLabel, toastEl, textInput;

let entry = null;
let img = null;
let doc = null;
let savedJson = '';
let undoStack = [];
let redoStack = [];
let tool = 'arrow';
let selected = null;
let zoom = 1;
let unit = 1;
let drag = null;
let cropDraft = null;
let editingText = null;
let lastUndoKey = '';
let loadSeq = 0;
let saving = false;
// Chromium refuses canvases above these limits; such images cannot be edited.
const MAX_CANVAS_SIDE = 32767;
const MAX_CANVAS_AREA = 268435456;
let lastUndoTime = 0;
// Text capture tool: the dragged area, the OCR words inside it and their joined text.
let ocrDraft = null;
let ocrWords = [];
let ocrText = '';
let ocrBusy = false;
let ocrCache = { id: null, lines: [] };
// Pipette: colour under the pointer and the last picked colours.
let pickHover = null;
let pickHistory = [];
const blurCache = new Map();
const measureCanvas = document.createElement('canvas');

const DEFAULTS = {
  color: '#E24B4A', hlColor: '#FFE45C', width: 4, textSize: 22, stepSize: 16,
  fill: false, textBg: true, curved: false, shadow: true, blurMode: 'pixelate', blurStrength: 6, lens: 2,
  redact: { email: true, ip: true, iban: true, phone: true },
};
let defaults = { ...DEFAULTS };
try { Object.assign(defaults, JSON.parse(localStorage.getItem('editor-defaults') || '{}')); } catch {}
const saveDefaults = () => { try { localStorage.setItem('editor-defaults', JSON.stringify(defaults)); } catch {} };

// --- Public API ------------------------------------------------------------

export function initEditor(context) {
  api = context;
  root = document.getElementById('editor');
  root.innerHTML = `
    <div class="ed-top">
      <button class="ed-icon" id="edBack" title="Zurück zur Bibliothek (Esc)">${icon('back')}</button>
      <div class="ed-title"><span id="edTitle"></span><span class="ed-badge" id="edBadge" hidden>bearbeitet</span></div>
      <button class="detail-btn small" id="edRestore" hidden>Original wiederherstellen</button>
      <div class="ed-spacer"></div>
      <button class="ed-icon" id="edUndo" title="Rückgängig (Strg+Z)">${icon('undo')}</button>
      <button class="ed-icon" id="edRedo" title="Wiederholen (Strg+Y)">${icon('redo')}</button>
      <div class="ed-sep"></div>
      <button class="ed-icon" id="edZoomOut" title="Verkleinern (Strg+-)">${icon('minus')}</button>
      <button class="ed-zoom" id="edZoom" title="Einpassen (Strg+0)">100 %</button>
      <button class="ed-icon" id="edZoomIn" title="Vergrößern (Strg++)">${icon('plus')}</button>
      <div class="ed-sep"></div>
      <button class="detail-btn" id="edFrame" title="Schatten, Rand, runde Ecken, abgerissene Kante">${icon('frame', 15)} Effekte</button>
      <button class="detail-btn" id="edCopy" title="In die Zwischenablage (Strg+C)">Kopieren</button>
      <button class="detail-btn primary-btn" id="edSave" title="Speichern (Strg+S)">Speichern</button>
    </div>
    <div class="ed-main">
      <div class="ed-tools" id="edTools">
        ${TOOLS.map(([id, key, label]) => `<button class="ed-tool" data-tool="${id}" title="${label} (${key.toUpperCase()})">${icon(id, 20)}<span class="ed-tool-label">${label}</span><kbd>${key.toUpperCase()}</kbd></button>`).join('')}
        <div class="ed-tools-spacer"></div>
        <button class="ed-tools-toggle" id="edToolsToggle"></button>
      </div>
      <div class="ed-scroller" id="edScroller">
        <div class="ed-stage" id="edStage">
          <canvas id="edCanvas"></canvas>
          <svg class="ed-overlay" id="edOverlay"></svg>
          <textarea class="ed-text-input" id="edTextInput" hidden spellcheck="false"></textarea>
        </div>
      </div>
      <div class="ed-props" id="edProps"></div>
    </div>
    <div class="ed-tray" id="edTray"></div>
    <div class="ed-toast" id="edToast" hidden></div>`;

  scroller = $('edScroller');
  stage = $('edStage');
  canvas = $('edCanvas');
  overlay = $('edOverlay');
  propsEl = $('edProps');
  trayEl = $('edTray');
  titleEl = $('edTitle');
  badgeEl = $('edBadge');
  restoreBtn = $('edRestore');
  zoomLabel = $('edZoom');
  toastEl = $('edToast');
  textInput = $('edTextInput');

  $('edBack').onclick = () => closeEditor();
  $('edUndo').onclick = undo;
  $('edRedo').onclick = redo;
  $('edZoomIn').onclick = () => setZoom(zoom * 1.25);
  $('edZoomOut').onclick = () => setZoom(zoom / 1.25);
  zoomLabel.onclick = fit;
  $('edCopy').onclick = copyImage;
  $('edFrame').onclick = () => { selected = null; setTool('select'); };
  $('edSave').onclick = save;
  restoreBtn.onclick = restoreOriginal;
  $('edTools').addEventListener('click', (ev) => {
    const btn = ev.target.closest('[data-tool]');
    if (btn) setTool(btn.dataset.tool);
  });
  propsEl.addEventListener('click', onPropsClick);
  propsEl.addEventListener('input', onPropsInput);
  trayEl.addEventListener('click', (ev) => {
    const el = ev.target.closest('[data-id]');
    if (el && el.dataset.id !== entry?.id) openEditor(el.dataset.id);
  });

  stage.addEventListener('pointerdown', onPointerDown);
  window.addEventListener('pointermove', onPointerMove);
  window.addEventListener('pointerup', onPointerUp);
  stage.addEventListener('dblclick', onDoubleClick);
  stage.addEventListener('mousemove', updateCursor);
  scroller.addEventListener('wheel', (ev) => {
    if (!ev.ctrlKey) return;
    ev.preventDefault();
    setZoom(zoom * (ev.deltaY < 0 ? 1.15 : 1 / 1.15));
  }, { passive: false });
  new ResizeObserver(() => { if (isEditorOpen() && autoFit && !drag) fit(); }).observe(scroller);

  const applyToolsWide = (wide) => {
    root.querySelector('.ed-main').classList.toggle('tools-wide', wide);
    $('edToolsToggle').title = wide ? 'Beschriftung ausblenden' : 'Beschriftung einblenden';
    $('edToolsToggle').innerHTML = wide ? '&#x00AB;' : '&#x00BB;';
  };
  let toolsWide = false;
  try { toolsWide = localStorage.getItem('editor-tools-wide') === '1'; } catch {}
  applyToolsWide(toolsWide);
  $('edToolsToggle').onclick = () => {
    toolsWide = !toolsWide;
    try { localStorage.setItem('editor-tools-wide', toolsWide ? '1' : '0'); } catch {}
    applyToolsWide(toolsWide);
  };
  document.addEventListener('keydown', onKeyDown, true);

  textInput.addEventListener('input', () => {
    if (!editingText) return;
    editingText.text = textInput.value;
    sizeTextInput();
    render();
  });
  // The click that creates a text box ends with a mouse-up that steals the focus; take it back.
  textInput.addEventListener('blur', () => {
    if (editingText && Date.now() - textEditStarted < 500) { setTimeout(() => textInput.focus(), 0); return; }
    finishTextEdit();
  });
}

export function isEditorOpen() {
  return !!root && !root.hidden;
}

export async function openEditor(id) {
  if (isEditorOpen() && entry?.id === id) return;
  if (isEditorOpen() && isDirty() && !confirm('Ungespeicherte Änderungen verwerfen?')) return;
  const target = api.findEntry(id);
  if (!target) return;
  if (/\.gif$/i.test(target.filePath || '')) {
    api.flash('GIF-Videos lassen sich nicht im Editor bearbeiten');
    if (!isEditorOpen()) api.onClosed(id);
    return;
  }

  // Rapid clicks start several loads; only the newest may replace the open document.
  const seq = ++loadSeq;
  let res;
  try { res = await api.invoke('edit_load', { id }); }
  catch (err) { if (seq === loadSeq) api.flash(`Bearbeiten nicht möglich: ${err.message}`); return; }
  // Never edited: start with the default copy effects from the settings.
  const frameDefault = res.doc ? null : await loadFrameDefaults();

  let image;
  try { image = await loadImage(`/original/${encodeURIComponent(id)}?t=${encodeURIComponent(api.token)}&v=${Date.now()}`); }
  catch { if (seq === loadSeq) api.flash('Bild konnte nicht geladen werden'); return; }
  if (seq !== loadSeq) return;
  if (image.naturalWidth > MAX_CANVAS_SIDE || image.naturalHeight > MAX_CANVAS_SIDE ||
      image.naturalWidth * image.naturalHeight > MAX_CANVAS_AREA) {
    api.flash('Das Bild ist zu groß für den Editor (max. 32.000 Pixel Kantenlänge)');
    if (!isEditorOpen()) api.onClosed(id);
    return;
  }

  entry = target;
  img = image;
  doc = parseDoc(res.doc);
  // Set before savedJson, so merely opening the image does not count as a change.
  if (frameDefault) doc.frame = frameDefault;
  savedJson = JSON.stringify(doc);
  undoStack = [];
  redoStack = [];
  selected = null;
  cropDraft = null;
  editingText = null;
  ocrDraft = null;
  ocrWords = [];
  ocrText = '';
  blurCache.clear();
  unit = Math.max(1, Math.round(Math.min(img.naturalWidth, img.naturalHeight) / 900));

  root.hidden = false;
  titleEl.textContent = entry.title || entry.id;
  titleEl.title = entry.filePath || '';
  updateEditedState(res.edited);
  autoFit = true;
  if (tool === 'crop') tool = 'arrow';
  setTool(tool);
  updateButtons();
  renderTray();
  requestAnimationFrame(fit);
}

// --- Document & history ----------------------------------------------------

// Version 2: the frame effects are no longer in the saved file; the app adds them when copying.
// A version 1 document whose frame was on has them baked into its file (the app copies that one as it is).
function parseDoc(json) {
  try {
    const d = JSON.parse(json || 'null');
    if (d && Array.isArray(d.objects)) return { version: 2, crop: d.crop || null, frame: d.frame || null, objects: d.objects };
  } catch {}
  return { version: 2, crop: null, frame: null, objects: [] };
}

const snapshot = () => JSON.stringify(doc);
const isDirty = () => !!doc && snapshot() !== savedJson;

// Coalesces rapid changes of the same kind (slider drags) into one undo step.
function remember(before, key = '') {
  const now = Date.now();
  if (key && key === lastUndoKey && now - lastUndoTime < 800) { lastUndoTime = now; return; }
  if (before === snapshot()) return;
  undoStack.push(before);
  if (undoStack.length > 150) undoStack.shift();
  redoStack = [];
  lastUndoKey = key;
  lastUndoTime = now;
  updateButtons();
}

function change(fn, key) {
  const before = snapshot();
  fn();
  remember(before, key);
  render();
}

function restoreSnapshot(json) {
  const selId = selected?.id;
  doc = JSON.parse(json);
  selected = doc.objects.find(o => o.id === selId) || null;
  lastUndoKey = '';
  blurCache.clear();
  render();
  renderProps();
  updateButtons();
}

function undo() {
  if (drag) return; // undoing mid-drag would leave the drag pointing at a removed object
  finishTextEdit();
  if (!undoStack.length) return;
  redoStack.push(snapshot());
  restoreSnapshot(undoStack.pop());
}

function redo() {
  if (drag || !redoStack.length) return;
  undoStack.push(snapshot());
  restoreSnapshot(redoStack.pop());
}

function updateButtons() {
  $('edUndo').disabled = !undoStack.length;
  $('edRedo').disabled = !redoStack.length;
}

// --- Geometry ----------------------------------------------------------------

const fullRect = () => ({ x: 0, y: 0, w: img.naturalWidth, h: img.naturalHeight });
const viewRect = () => (tool === 'crop' ? fullRect() : (doc.crop || fullRect()));

function norm(r) {
  return {
    x: Math.min(r.x, r.x + r.w), y: Math.min(r.y, r.y + r.h),
    w: Math.abs(r.w), h: Math.abs(r.h),
  };
}

function toImage(ev) {
  const rect = canvas.getBoundingClientRect();
  const v = viewRect();
  return { x: v.x + (ev.clientX - rect.left) / zoom, y: v.y + (ev.clientY - rect.top) / zoom };
}

function curveControl(o) {
  if (o.cx != null) return { x: o.cx, y: o.cy };
  const mx = (o.x1 + o.x2) / 2, my = (o.y1 + o.y2) / 2;
  const dx = o.x2 - o.x1, dy = o.y2 - o.y1;
  return { x: mx - dy * 0.2, y: my + dx * 0.2 };
}

function textLayout(o) {
  const g = measureCanvas.getContext('2d');
  g.font = `600 ${o.size}px "Segoe UI", system-ui, sans-serif`;
  const lines = String(o.text || ' ').split('\n');
  const lineH = o.size * 1.3;
  const pad = o.bg ? o.size * 0.45 : o.size * 0.1;
  const width = Math.max(o.size * 0.6, ...lines.map(l => g.measureText(l || ' ').width));
  return { lines, lineH, pad, w: width + pad * 2, h: lines.length * lineH + pad * 2 };
}

function bbox(o) {
  if (BOX_TYPES.includes(o.type)) return norm(o);
  if (o.type === 'magnify') {
    const x1 = Math.min(o.sx - o.sr, o.x - o.r), y1 = Math.min(o.sy - o.sr, o.y - o.r);
    const x2 = Math.max(o.sx + o.sr, o.x + o.r), y2 = Math.max(o.sy + o.sr, o.y + o.r);
    return { x: x1, y: y1, w: x2 - x1, h: y2 - y1 };
  }
  if (SEGMENT_TYPES.includes(o.type)) {
    const pts = [[o.x1, o.y1], [o.x2, o.y2]];
    if (o.type === 'arrow' && o.curved) { const c = curveControl(o); pts.push([c.x, c.y]); }
    const xs = pts.map(p => p[0]), ys = pts.map(p => p[1]);
    return { x: Math.min(...xs), y: Math.min(...ys), w: Math.max(...xs) - Math.min(...xs), h: Math.max(...ys) - Math.min(...ys) };
  }
  if (o.type === 'text') { const t = textLayout(o); return { x: o.x, y: o.y, w: t.w, h: t.h }; }
  if (o.type === 'step') return { x: o.x - o.r, y: o.y - o.r, w: o.r * 2, h: o.r * 2 };
  return { x: 0, y: 0, w: 0, h: 0 };
}

function distToSegment(p, a, b) {
  const dx = b.x - a.x, dy = b.y - a.y;
  const len = dx * dx + dy * dy;
  const t = len ? Math.max(0, Math.min(1, ((p.x - a.x) * dx + (p.y - a.y) * dy) / len)) : 0;
  return Math.hypot(p.x - (a.x + t * dx), p.y - (a.y + t * dy));
}

function hits(o, p) {
  const tol = Math.max(8 / zoom, (o.lw || 0));
  if (o.type === 'magnify') {
    return Math.hypot(p.x - o.x, p.y - o.y) <= o.r + tol || Math.hypot(p.x - o.sx, p.y - o.sy) <= o.sr + tol;
  }
  if (o.type === 'line' || (o.type === 'arrow' && !o.curved)) {
    return distToSegment(p, { x: o.x1, y: o.y1 }, { x: o.x2, y: o.y2 }) <= tol;
  }
  if (o.type === 'arrow') {
    const c = curveControl(o);
    let prev = { x: o.x1, y: o.y1 };
    for (let i = 1; i <= 24; i++) {
      const t = i / 24, u = 1 - t;
      const pt = { x: u * u * o.x1 + 2 * u * t * c.x + t * t * o.x2, y: u * u * o.y1 + 2 * u * t * c.y + t * t * o.y2 };
      if (distToSegment(p, prev, pt) <= tol) return true;
      prev = pt;
    }
    return false;
  }
  const b = bbox(o);
  return p.x >= b.x - tol && p.x <= b.x + b.w + tol && p.y >= b.y - tol && p.y <= b.y + b.h + tol;
}

function objectAt(p) {
  for (let i = doc.objects.length - 1; i >= 0; i--) if (hits(doc.objects[i], p)) return doc.objects[i];
  return null;
}

function handlesOf(o) {
  if (!o) return [];
  if (BOX_TYPES.includes(o.type) || o.type === 'cropDraft') {
    const r = norm(o);
    const xs = [r.x, r.x + r.w / 2, r.x + r.w], ys = [r.y, r.y + r.h / 2, r.y + r.h];
    const names = [['nw', 'n', 'ne'], ['w', null, 'e'], ['sw', 's', 'se']];
    const list = [];
    for (let j = 0; j < 3; j++) for (let i = 0; i < 3; i++) if (names[j][i]) list.push({ name: names[j][i], x: xs[i], y: ys[j] });
    return list;
  }
  if (o.type === 'magnify') {
    return [
      { name: 'src', x: o.sx, y: o.sy }, { name: 'srcR', x: o.sx + o.sr, y: o.sy },
      { name: 'dst', x: o.x, y: o.y }, { name: 'dstR', x: o.x + o.r * Math.SQRT1_2, y: o.y + o.r * Math.SQRT1_2 },
    ];
  }
  if (SEGMENT_TYPES.includes(o.type)) {
    const list = [{ name: 'p1', x: o.x1, y: o.y1 }, { name: 'p2', x: o.x2, y: o.y2 }];
    if (o.type === 'arrow' && o.curved) { const c = curveControl(o); list.push({ name: 'ctrl', x: c.x, y: c.y }); }
    return list;
  }
  return [];
}

function handleAt(o, p) {
  const r = 9 / zoom;
  return handlesOf(o).find(h => Math.abs(h.x - p.x) <= r && Math.abs(h.y - p.y) <= r) || null;
}

function moveObject(o, from, dx, dy) {
  for (const k of ['x', 'y', 'x1', 'y1', 'x2', 'y2', 'cx', 'cy', 'sx', 'sy']) {
    if (from[k] == null) continue;
    o[k] = from[k] + (k.includes('y') ? dy : dx);
  }
}

function resizeBox(o, from, handle, p) {
  let l = Math.min(from.x, from.x + from.w), t = Math.min(from.y, from.y + from.h);
  let r = Math.max(from.x, from.x + from.w), b = Math.max(from.y, from.y + from.h);
  if (handle.includes('w')) l = p.x;
  if (handle.includes('e')) r = p.x;
  if (handle.includes('n')) t = p.y;
  if (handle.includes('s')) b = p.y;
  o.x = l; o.y = t; o.w = r - l; o.h = b - t;
}

// --- Rendering ---------------------------------------------------------------

function render() {
  if (!img) return;
  const v = viewRect();
  if (canvas.width !== v.w || canvas.height !== v.h) {
    canvas.width = v.w;
    canvas.height = v.h;
  }
  const cssW = Math.max(1, Math.round(v.w * zoom)), cssH = Math.max(1, Math.round(v.h * zoom));
  canvas.style.width = cssW + 'px';
  canvas.style.height = cssH + 'px';
  stage.style.width = cssW + 'px';
  stage.style.height = cssH + 'px';
  const f = tool !== 'crop' && hasFrame() ? doc.frame : null;
  canvas.style.clipPath = f && (f.rounded || f.torn) ? `path('${framePathD(v.w, v.h, f, zoom)}')` : '';
  stage.style.filter = !f || !f.shadow ? ''
    : f.shadowStyle === 'all' ? 'drop-shadow(0 4px 14px rgba(0,0,0,0.38))' : 'drop-shadow(5px 5px 6px rgba(0,0,0,0.38))';
  stage.classList.toggle('fx', !!f);
  drawScene(canvas.getContext('2d'), v, editingText);
  renderOverlay(v, cssW, cssH);
  zoomLabel.textContent = Math.round(zoom * 100) + ' %';
}

function drawScene(g, v, skip) {
  g.setTransform(1, 0, 0, 1, -v.x, -v.y);
  g.clearRect(v.x, v.y, v.w, v.h);
  g.drawImage(img, 0, 0);
  for (const o of doc.objects) {
    if (o === skip) continue;
    g.save();
    drawObject(g, o);
    g.restore();
  }
  g.setTransform(1, 0, 0, 1, 0, 0);
}

function applyShadow(g, o) {
  if (!o.shadow) return;
  g.shadowColor = 'rgba(0, 0, 0, 0.35)';
  g.shadowBlur = 6 * unit;
  g.shadowOffsetY = 2 * unit;
}

function luminance(hex) {
  const n = parseInt(hex.slice(1), 16);
  return (0.299 * ((n >> 16) & 255) + 0.587 * ((n >> 8) & 255) + 0.114 * (n & 255)) / 255;
}
const contrastOn = (hex) => (luminance(hex) > 0.62 ? '#1a1a1a' : '#ffffff');

function withAlpha(hex, a) {
  const n = parseInt(hex.slice(1), 16);
  return `rgba(${(n >> 16) & 255}, ${(n >> 8) & 255}, ${n & 255}, ${a})`;
}

function drawObject(g, o) {
  g.lineCap = 'round';
  g.lineJoin = 'round';
  switch (o.type) {
    case 'rect':
    case 'ellipse': {
      const r = norm(o);
      g.beginPath();
      if (o.type === 'rect') roundRect(g, r.x, r.y, r.w, r.h, Math.min(o.lw * 1.2, r.w / 2, r.h / 2));
      else g.ellipse(r.x + r.w / 2, r.y + r.h / 2, r.w / 2, r.h / 2, 0, 0, Math.PI * 2);
      applyShadow(g, o);
      if (o.fill) { g.fillStyle = withAlpha(o.color, 0.18); g.fill(); }
      g.strokeStyle = o.color;
      g.lineWidth = o.lw;
      g.stroke();
      break;
    }
    case 'line': {
      applyShadow(g, o);
      g.strokeStyle = o.color;
      g.lineWidth = o.lw;
      g.beginPath();
      g.moveTo(o.x1, o.y1);
      g.lineTo(o.x2, o.y2);
      g.stroke();
      break;
    }
    case 'arrow':
      drawArrow(g, o);
      break;
    case 'text':
      drawText(g, o);
      break;
    case 'step': {
      applyShadow(g, o);
      g.fillStyle = o.color;
      g.beginPath();
      g.arc(o.x, o.y, o.r, 0, Math.PI * 2);
      g.fill();
      g.shadowColor = 'transparent';
      g.lineWidth = Math.max(1.5, o.r * 0.14);
      g.strokeStyle = '#ffffff';
      g.stroke();
      g.fillStyle = contrastOn(o.color);
      g.font = `700 ${o.r * 1.15}px "Segoe UI", system-ui, sans-serif`;
      g.textAlign = 'center';
      g.textBaseline = 'middle';
      g.fillText(String(o.n), o.x, o.y + o.r * 0.05);
      break;
    }
    case 'highlight': {
      const r = norm(o);
      g.globalCompositeOperation = 'multiply';
      g.fillStyle = o.color;
      g.fillRect(r.x, r.y, r.w, r.h);
      break;
    }
    case 'blur':
      drawBlur(g, o);
      break;
    case 'magnify':
      drawMagnify(g, o);
      break;
  }
}

// The lens shows the original pixels of the source circle, scaled up into the target circle.
function drawMagnify(g, o) {
  if (o.sr < 1 || o.r < 1) return;
  const thin = Math.max(1, o.lw * 0.6);
  const d = Math.hypot(o.x - o.sx, o.y - o.sy);
  g.strokeStyle = o.color;
  if (d > o.r + o.sr) {
    const ux = (o.x - o.sx) / d, uy = (o.y - o.sy) / d;
    g.lineWidth = thin;
    g.beginPath();
    g.moveTo(o.sx + ux * o.sr, o.sy + uy * o.sr);
    g.lineTo(o.x - ux * o.r, o.y - uy * o.r);
    g.stroke();
  }
  g.lineWidth = thin;
  g.beginPath();
  g.arc(o.sx, o.sy, o.sr, 0, Math.PI * 2);
  g.stroke();

  g.save();
  applyShadow(g, o);
  g.fillStyle = '#ffffff';
  g.beginPath();
  g.arc(o.x, o.y, o.r, 0, Math.PI * 2);
  g.fill();
  g.restore();

  g.save();
  g.beginPath();
  g.arc(o.x, o.y, o.r, 0, Math.PI * 2);
  g.clip();
  g.imageSmoothingQuality = 'high';
  g.drawImage(img, o.sx - o.sr, o.sy - o.sr, o.sr * 2, o.sr * 2, o.x - o.r, o.y - o.r, o.r * 2, o.r * 2);
  g.restore();

  g.lineWidth = o.lw;
  g.beginPath();
  g.arc(o.x, o.y, o.r, 0, Math.PI * 2);
  g.stroke();
}

// --- Frame & effects (applied on export, previewed with CSS) ------------------------

const hasFrame = () => !!(doc && doc.frame && (doc.frame.shadow || doc.frame.rounded || doc.frame.border || doc.frame.torn));

function framePathD(w, h, f, s = 1) {
  const r = f.rounded ? Math.min(12 * unit, w / 4, h / 4) : 0;
  const P = (x, y) => `${(x * s).toFixed(1)} ${(y * s).toFixed(1)}`;
  const A = (x, y) => (r ? `A${(r * s).toFixed(1)} ${(r * s).toFixed(1)} 0 0 1 ${P(x, y)}` : `L${P(x, y)}`);
  let d = `M${P(r, 0)} L${P(w - r, 0)} ${A(w, r)}`;
  if (f.torn) {
    // Deterministic jagged bottom edge so preview and export match.
    let seed = 7;
    const rand = () => { seed = (seed * 16807) % 2147483647; return seed / 2147483647; };
    const amp = 7 * unit, step = 11 * unit;
    d += ` L${P(w, h - amp * 0.5)}`;
    for (let x = w - step; x > 0; x -= step) d += ` L${P(x, h - amp * (0.15 + rand() * 0.85))}`;
    d += ` L${P(0, h - amp * 0.5)}`;
  } else {
    d += ` L${P(w, h - r)} ${A(w - r, h)} L${P(r, h)} ${A(0, h - r)}`;
  }
  d += ` L${P(0, r)} ${A(r, 0)} Z`;
  return d;
}

function applyFrame(src) {
  if (!hasFrame()) return src;
  const f = doc.frame;
  // "br" (default): shadow only to the bottom right, the image stays flush at the top and left.
  const all = f.shadowStyle === 'all';
  const m = !f.shadow ? 0 : Math.round((all ? 22 : 14) * unit);
  const lead = all ? m : 0;
  const out = document.createElement('canvas');
  out.width = src.width + m + lead;
  out.height = src.height + m + lead;
  const g = out.getContext('2d');
  g.translate(lead, lead);
  const path = new Path2D(framePathD(src.width, src.height, f));
  if (f.shadow) {
    g.save();
    g.shadowColor = 'rgba(0, 0, 0, 0.35)';
    g.shadowBlur = (all ? 16 : 10) * unit;
    g.shadowOffsetX = all ? 0 : 6 * unit;
    g.shadowOffsetY = (all ? 4 : 6) * unit;
    g.fillStyle = '#ffffff';
    g.fill(path);
    g.restore();
  }
  g.save();
  g.clip(path);
  g.drawImage(src, 0, 0);
  g.restore();
  if (f.border) {
    g.lineWidth = 2 * unit;
    g.strokeStyle = 'rgba(0, 0, 0, 0.3)';
    g.stroke(path);
  }
  return out;
}

// Default effects for copying (settings.json "Effects"), shared with the app.
async function loadFrameDefaults() {
  try {
    const fx = (await api.invoke('settings_get'))?.settings?.Effects;
    if (!fx || !(fx.Shadow || fx.Rounded || fx.Border || fx.Torn)) return null;
    return { shadow: !!fx.Shadow, shadowStyle: fx.ShadowStyle === 'all' ? 'all' : 'br', rounded: !!fx.Rounded, border: !!fx.Border, torn: !!fx.Torn };
  } catch { return null; }
}

async function saveFrameDefault() {
  const f = doc?.frame || {};
  try {
    await api.invoke('effects_set', { shadow: !!f.shadow, shadowStyle: f.shadowStyle === 'all' ? 'all' : 'br', rounded: !!f.rounded, border: !!f.border, torn: !!f.torn });
    toast('Als Standard gespeichert');
  } catch (err) {
    toast(`Speichern fehlgeschlagen: ${err.message}`);
  }
}

function roundRect(g, x, y, w, h, r) {
  r = Math.max(0, r);
  g.moveTo(x + r, y);
  g.arcTo(x + w, y, x + w, y + h, r);
  g.arcTo(x + w, y + h, x, y + h, r);
  g.arcTo(x, y + h, x, y, r);
  g.arcTo(x, y, x + w, y, r);
  g.closePath();
}

function drawArrow(g, o) {
  const head = Math.max(o.lw * 3.4, 9 * unit);
  let angle;
  let c = null;
  if (o.curved) {
    c = curveControl(o);
    angle = Math.atan2(o.y2 - c.y, o.x2 - c.x);
  } else {
    angle = Math.atan2(o.y2 - o.y1, o.x2 - o.x1);
  }
  const length = Math.hypot(o.x2 - o.x1, o.y2 - o.y1);
  const back = Math.min(head * 0.7, length * 0.5);
  const ex = o.x2 - Math.cos(angle) * back, ey = o.y2 - Math.sin(angle) * back;

  applyShadow(g, o);
  g.strokeStyle = o.color;
  g.fillStyle = o.color;
  g.lineWidth = o.lw;
  g.beginPath();
  g.moveTo(o.x1, o.y1);
  if (c) g.quadraticCurveTo(c.x, c.y, ex, ey);
  else g.lineTo(ex, ey);
  g.stroke();

  g.beginPath();
  g.moveTo(o.x2, o.y2);
  g.lineTo(o.x2 - Math.cos(angle - 0.42) * head, o.y2 - Math.sin(angle - 0.42) * head);
  g.lineTo(o.x2 - Math.cos(angle + 0.42) * head, o.y2 - Math.sin(angle + 0.42) * head);
  g.closePath();
  g.fill();
}

function drawText(g, o) {
  const t = textLayout(o);
  g.font = `600 ${o.size}px "Segoe UI", system-ui, sans-serif`;
  g.textBaseline = 'top';
  if (o.bg) {
    applyShadow(g, o);
    g.fillStyle = o.color;
    g.beginPath();
    roundRect(g, o.x, o.y, t.w, t.h, o.size * 0.3);
    g.fill();
    g.shadowColor = 'transparent';
    g.fillStyle = contrastOn(o.color);
    t.lines.forEach((line, i) => g.fillText(line, o.x + t.pad, o.y + t.pad + i * t.lineH + o.size * 0.12));
  } else {
    g.lineWidth = Math.max(2, o.size * 0.18);
    g.strokeStyle = contrastOn(o.color) === '#ffffff' ? '#ffffff' : '#1a1a1a';
    g.fillStyle = o.color;
    t.lines.forEach((line, i) => {
      const y = o.y + t.pad + i * t.lineH + o.size * 0.12;
      g.strokeText(line, o.x + t.pad, y);
      g.fillText(line, o.x + t.pad, y);
    });
  }
}

// Pixelate/blur always sample the original image, never other annotations.
function drawBlur(g, o) {
  const r = norm(o);
  const x = Math.round(r.x), y = Math.round(r.y), w = Math.round(r.w), h = Math.round(r.h);
  if (w < 2 || h < 2) return;
  const key = [x, y, w, h, o.mode, o.strength].join(',');
  let tile = blurCache.get(key);
  if (!tile) {
    tile = document.createElement('canvas');
    tile.width = w;
    tile.height = h;
    const tg = tile.getContext('2d');
    if (o.mode === 'blur') {
      const pad = o.strength * 3;
      tg.filter = `blur(${o.strength}px)`;
      tg.drawImage(img, x - pad, y - pad, w + pad * 2, h + pad * 2, -pad, -pad, w + pad * 2, h + pad * 2);
    } else {
      const block = Math.max(3, o.strength * 1.6);
      const sw = Math.max(1, Math.ceil(w / block)), sh = Math.max(1, Math.ceil(h / block));
      const small = document.createElement('canvas');
      small.width = sw;
      small.height = sh;
      small.getContext('2d').drawImage(img, x, y, w, h, 0, 0, sw, sh);
      tg.imageSmoothingEnabled = false;
      tg.drawImage(small, 0, 0, sw, sh, 0, 0, w, h);
    }
    if (blurCache.size > 60) blurCache.clear();
    blurCache.set(key, tile);
  }
  g.drawImage(tile, x, y);
}

function renderOverlay(v, cssW, cssH) {
  overlay.setAttribute('width', cssW);
  overlay.setAttribute('height', cssH);
  overlay.setAttribute('viewBox', `0 0 ${cssW} ${cssH}`);
  const sx = (x) => (x - v.x) * zoom, sy = (y) => (y - v.y) * zoom;
  let html = '';

  if (tool === 'crop') {
    const d = cropDraft ? norm(cropDraft) : null;
    if (d) {
      html += `<path fill="rgba(0,0,0,0.5)" fill-rule="evenodd" d="M0 0H${cssW}V${cssH}H0Z M${sx(d.x)} ${sy(d.y)}h${d.w * zoom}v${d.h * zoom}h${-d.w * zoom}Z"/>`;
      html += `<rect x="${sx(d.x)}" y="${sy(d.y)}" width="${d.w * zoom}" height="${d.h * zoom}" fill="none" stroke="#fff" stroke-width="1.5" stroke-dasharray="6 4"/>`;
      html += handlesOf({ ...cropDraft, type: 'cropDraft' }).map(h => handleSvg(sx(h.x), sy(h.y))).join('');
      html += `<text x="${sx(d.x) + 6}" y="${sy(d.y) - 8}" class="ed-dim">${Math.round(d.w)} × ${Math.round(d.h)}</text>`;
    } else {
      html += `<rect x="0" y="0" width="${cssW}" height="${cssH}" fill="rgba(0,0,0,0.25)"/>`;
    }
  } else if (tool === 'ocr') {
    for (const w of ocrWords) {
      html += `<rect x="${sx(w.x) - 1}" y="${sy(w.y) - 1}" width="${w.w * zoom + 2}" height="${w.h * zoom + 2}" rx="2" fill="rgba(55,138,221,0.28)"/>`;
    }
    if (ocrDraft) {
      const d = norm(ocrDraft);
      html += `<rect x="${sx(d.x)}" y="${sy(d.y)}" width="${d.w * zoom}" height="${d.h * zoom}" fill="rgba(55,138,221,0.06)" stroke="#378ADD" stroke-width="1.5" stroke-dasharray="6 4"/>`;
    }
  } else if (selected && !editingText) {
    const b = bbox(selected);
    const pad = 4;
    html += `<rect x="${sx(b.x) - pad}" y="${sy(b.y) - pad}" width="${b.w * zoom + pad * 2}" height="${b.h * zoom + pad * 2}" fill="none" stroke="#378ADD" stroke-width="1" stroke-dasharray="4 3"/>`;
    html += handlesOf(selected).map(h => handleSvg(sx(h.x), sy(h.y), h.name === 'ctrl' || h.name === 'srcR' || h.name === 'dstR')).join('');
  }
  if (tool !== 'crop' && hasFrame() && doc.frame.border) {
    html += `<path d="${framePathD(v.w, v.h, doc.frame, zoom)}" fill="none" stroke="rgba(0,0,0,0.3)" stroke-width="${Math.max(1, 2 * unit * zoom)}"/>`;
  }
  if (tool === 'pick' && pickHover) {
    html += `<rect x="${sx(pickHover.x) + 14}" y="${sy(pickHover.y) + 14}" width="18" height="18" rx="4" fill="${pickHover.hex}" stroke="#fff" stroke-width="2"/>`;
    html += overlayLabel(sx(pickHover.x) + 38, sy(pickHover.y) + 14, pickHover.hex, cssW, cssH);
  }
  overlay.innerHTML = html;
}

// Small dark label in screen pixels, kept inside the visible stage.
function overlayLabel(x, y, text, cssW, cssH) {
  const w = text.length * 7.2 + 14, h = 22;
  x = Math.min(x, cssW - w - 4);
  y = Math.min(y, cssH - h - 4);
  return `<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="5" fill="rgba(20,20,20,0.85)"/>` +
    `<text x="${x + 7}" y="${y + 15}" fill="#fff" font-size="12" font-family="Consolas, monospace">${escAttr(text)}</text>`;
}

const handleSvg = (x, y, round) => round
  ? `<circle cx="${x}" cy="${y}" r="6" fill="#fff" stroke="#378ADD" stroke-width="2"/>`
  : `<rect x="${x - 5}" y="${y - 5}" width="10" height="10" rx="2" fill="#fff" stroke="#378ADD" stroke-width="1.5"/>`;

// --- Tools & pointer ---------------------------------------------------------

function setTool(next) {
  finishTextEdit();
  if (tool === 'crop' && next !== 'crop') cropDraft = null;
  if (tool === 'ocr' && next !== 'ocr') { ocrDraft = null; ocrWords = []; }
  pickHover = null;
  tool = next;
  if (tool === 'ocr' || tool === 'pick') selected = null;
  if (tool === 'crop') {
    selected = null;
    cropDraft = doc.crop ? { ...doc.crop } : null;
  }
  for (const b of root.querySelectorAll('.ed-tool')) b.classList.toggle('active', b.dataset.tool === tool);
  render();
  renderProps();
}

function newObject(type, p) {
  const id = Math.random().toString(36).slice(2, 10);
  switch (type) {
    case 'arrow':
    case 'line':
      return { id, type, x1: p.x, y1: p.y, x2: p.x, y2: p.y, color: defaults.color, lw: defaults.width * unit,
        shadow: defaults.shadow, curved: type === 'arrow' && defaults.curved };
    case 'rect':
    case 'ellipse':
      return { id, type, x: p.x, y: p.y, w: 0, h: 0, color: defaults.color, lw: defaults.width * unit, fill: defaults.fill, shadow: defaults.shadow };
    case 'highlight':
      return { id, type, x: p.x, y: p.y, w: 0, h: 0, color: defaults.hlColor };
    case 'blur':
      return { id, type, x: p.x, y: p.y, w: 0, h: 0, mode: defaults.blurMode, strength: defaults.blurStrength * unit };
    case 'text':
      return { id, type, x: p.x, y: p.y, text: '', color: defaults.color, size: defaults.textSize * unit, bg: defaults.textBg, shadow: defaults.shadow };
    case 'magnify':
      return { id, type, sx: p.x, sy: p.y, sr: 0, x: p.x, y: p.y, r: 0, color: defaults.color, lw: Math.max(2, defaults.width * 0.75) * unit, shadow: defaults.shadow };
    case 'step': {
      const n = 1 + Math.max(0, ...doc.objects.filter(o => o.type === 'step').map(o => o.n));
      return { id, type, x: p.x, y: p.y, n, color: defaults.color, r: defaults.stepSize * unit, shadow: defaults.shadow };
    }
  }
  return null;
}

function onPointerDown(ev) {
  if (ev.button !== 0 || !img) return;
  if (editingText && ev.target === textInput) return;
  finishTextEdit();
  ev.preventDefault();
  const p = toImage(ev);
  const before = snapshot();

  if (tool === 'crop') {
    const h = cropDraft && handleAt({ ...cropDraft, type: 'cropDraft' }, p);
    if (h) drag = { mode: 'crop-resize', handle: h.name, from: { ...norm(cropDraft) } };
    else if (cropDraft && hits({ ...norm(cropDraft), type: 'rect', lw: 0 }, p)) drag = { mode: 'crop-move', start: p, from: { ...cropDraft } };
    else { cropDraft = { x: p.x, y: p.y, w: 0, h: 0 }; drag = { mode: 'crop-new' }; }
    return;
  }

  if (tool === 'ocr') {
    if (ocrBusy) return;
    ocrDraft = { x: p.x, y: p.y, w: 0, h: 0 };
    ocrWords = [];
    drag = { mode: 'ocr-new' };
    render();
    return;
  }

  if (tool === 'pick') {
    pickColor(p);
    return;
  }

  // Handles of the selected object can be dragged with any tool.
  const handle = selected && handleAt(selected, p);
  if (handle) {
    drag = { mode: 'handle', handle: handle.name, from: { ...selected }, before };
    return;
  }


  if (tool === 'select' || tool === 'redact') {
    const hit = objectAt(p);
    selected = hit;
    renderProps();
    if (hit) drag = { mode: 'move', start: p, from: { ...hit }, before };
    render();
    return;
  }

  const o = newObject(tool, p);
  if (!o) return;
  doc.objects.push(o);
  selected = o;
  if (tool === 'step') {
    remember(before);
    render();
    renderProps();
    return;
  }
  if (tool === 'text') {
    render();
    renderProps();
    startTextEdit(o, before);
    return;
  }
  drag = { mode: 'create', start: p, before };
  render();
  renderProps();
}

function onPointerMove(ev) {
  if (!drag || !img) return;
  const p = toImage(ev);

  switch (drag.mode) {
    case 'create': {
      const o = selected;
      if (o.type === 'line' || o.type === 'arrow') {
        o.x2 = p.x;
        o.y2 = p.y;
        if (ev.shiftKey) snapAngle(o);
      } else if (o.type === 'magnify') {
        o.sr = Math.hypot(p.x - o.sx, p.y - o.sy);
        o.r = o.sr * (defaults.lens || 2);
        placeLens(o);
      } else {
        o.w = p.x - drag.start.x;
        o.h = p.y - drag.start.y;
        if (ev.shiftKey && (o.type === 'rect' || o.type === 'ellipse')) {
          const s = Math.max(Math.abs(o.w), Math.abs(o.h));
          o.w = Math.sign(o.w || 1) * s;
          o.h = Math.sign(o.h || 1) * s;
        }
      }
      break;
    }
    case 'move':
      moveObject(selected, drag.from, p.x - drag.start.x, p.y - drag.start.y);
      break;
    case 'handle': {
      const o = selected;
      if (drag.handle === 'p1') { o.x1 = p.x; o.y1 = p.y; }
      else if (drag.handle === 'p2') { o.x2 = p.x; o.y2 = p.y; }
      else if (drag.handle === 'ctrl') { o.cx = p.x; o.cy = p.y; }
      else if (drag.handle === 'src') { o.sx = p.x; o.sy = p.y; }
      else if (drag.handle === 'srcR') { o.sr = Math.max(2, Math.hypot(p.x - o.sx, p.y - o.sy)); }
      else if (drag.handle === 'dst') { o.x = p.x; o.y = p.y; }
      else if (drag.handle === 'dstR') { o.r = Math.max(4, Math.hypot(p.x - o.x, p.y - o.y)); }
      else resizeBox(o, drag.from, drag.handle, p);
      break;
    }
    case 'crop-new':
      cropDraft.w = p.x - cropDraft.x;
      cropDraft.h = p.y - cropDraft.y;
      break;
    case 'crop-move':
      cropDraft.x = drag.from.x + p.x - drag.start.x;
      cropDraft.y = drag.from.y + p.y - drag.start.y;
      break;
    case 'crop-resize':
      resizeBox(cropDraft, drag.from, drag.handle, p);
      break;
    case 'ocr-new':
      ocrDraft.w = p.x - ocrDraft.x;
      ocrDraft.h = p.y - ocrDraft.y;
      break;
  }
  render();
}

// Puts the lens next to its source circle, on the side with room, inside the visible area.
function placeLens(o) {
  const v = viewRect();
  const gap = o.r * 0.5;
  o.x = o.sx + o.sr + gap + o.r;
  if (o.x + o.r > v.x + v.w) o.x = o.sx - o.sr - gap - o.r;
  o.x = Math.max(v.x + o.r, Math.min(v.x + v.w - o.r, o.x));
  o.y = Math.max(v.y + o.r, Math.min(v.y + v.h - o.r, o.sy - o.r * 0.6));
}

function refreshOverlay() {
  if (!img) return;
  renderOverlay(viewRect(), parseFloat(canvas.style.width) || 1, parseFloat(canvas.style.height) || 1);
}

function colorAt(p) {
  const v = viewRect();
  const x = Math.floor(p.x - v.x), y = Math.floor(p.y - v.y);
  if (x < 0 || y < 0 || x >= canvas.width || y >= canvas.height) return null;
  const d = canvas.getContext('2d').getImageData(x, y, 1, 1).data;
  const hex = '#' + [d[0], d[1], d[2]].map(n => n.toString(16).padStart(2, '0')).join('').toUpperCase();
  return { x: p.x, y: p.y, hex, rgb: `${d[0]}, ${d[1]}, ${d[2]}` };
}

function pickColor(p) {
  const c = colorAt(p);
  if (!c) return;
  pickHistory = [c, ...pickHistory.filter(h => h.hex !== c.hex)].slice(0, 10);
  copyText(c.hex, `${c.hex} kopiert`);
  renderProps();
}

function snapAngle(o) {
  const dx = o.x2 - o.x1, dy = o.y2 - o.y1;
  const len = Math.hypot(dx, dy);
  const a = Math.round(Math.atan2(dy, dx) / (Math.PI / 4)) * (Math.PI / 4);
  o.x2 = o.x1 + Math.cos(a) * len;
  o.y2 = o.y1 + Math.sin(a) * len;
}

function onPointerUp() {
  if (!drag) return;
  const d = drag;
  drag = null;
  if (d.mode === 'ocr-new') {
    const n = norm(ocrDraft);
    ocrDraft = n.w < 4 || n.h < 4 ? null : n;
    render();
    if (ocrDraft) recognizeArea(ocrDraft);
    return;
  }
  if (d.mode.startsWith('crop')) {
    if (cropDraft) {
      const n = norm(cropDraft);
      cropDraft = n.w < 4 || n.h < 4 ? null : n;
    }
    render();
    renderProps();
    return;
  }

  const o = selected;
  if (d.mode === 'create' && o) {
    const tooSmall = (o.type === 'line' || o.type === 'arrow')
      ? Math.hypot(o.x2 - o.x1, o.y2 - o.y1) < 4 / zoom
      : o.type === 'magnify' ? o.sr < 3
      : Math.abs(o.w) < 3 || Math.abs(o.h) < 3;
    if (tooSmall) {
      doc.objects = doc.objects.filter(x => x !== o);
      selected = null;
      render();
      renderProps();
      return;
    }
  }
  if (o && BOX_TYPES.includes(o.type)) Object.assign(o, norm(o));
  remember(d.before);
  render();
  renderProps();
}

function onDoubleClick(ev) {
  const p = toImage(ev);
  const hit = objectAt(p);
  if (hit && hit.type === 'text') {
    selected = hit;
    startTextEdit(hit, snapshot());
  }
}

function updateCursor(ev) {
  if (!img || drag) return;
  const p = toImage(ev);
  if (tool === 'pick') {
    stage.style.cursor = 'crosshair';
    pickHover = colorAt(p);
    refreshOverlay();
    return;
  }
  let cursor = tool === 'select' ? 'default' : 'crosshair';
  if (tool === 'crop') cursor = 'crosshair';
  else if (selected && handleAt(selected, p)) cursor = 'pointer';
  else if (tool === 'select' && objectAt(p)) cursor = 'move';
  stage.style.cursor = cursor;
}

// --- Text editing --------------------------------------------------------------

let textEditBefore = '';
let textEditStarted = 0;

function startTextEdit(o, before) {
  editingText = o;
  textEditBefore = before;
  textEditStarted = Date.now();
  textInput.hidden = false;
  textInput.value = o.text;
  textInput.style.color = o.bg ? contrastOn(o.color) : o.color;
  textInput.style.background = o.bg ? o.color : 'rgba(255,255,255,0.85)';
  sizeTextInput();
  render();
  textInput.focus();
  setTimeout(() => { if (editingText) textInput.focus(); }, 30);
}

function sizeTextInput() {
  const o = editingText;
  if (!o) return;
  const v = viewRect();
  const t = textLayout(o);
  textInput.style.left = (o.x - v.x) * zoom + 'px';
  textInput.style.top = (o.y - v.y) * zoom + 'px';
  textInput.style.font = `600 ${o.size * zoom}px "Segoe UI", system-ui, sans-serif`;
  textInput.style.lineHeight = t.lineH * zoom + 'px';
  textInput.style.padding = `${t.pad * zoom}px`;
  textInput.style.width = Math.max(120, (t.w + o.size) * zoom) + 'px';
  textInput.style.height = (t.h + 4) * zoom + 'px';
}

function finishTextEdit() {
  const o = editingText;
  if (!o) return;
  editingText = null;
  textInput.hidden = true;
  const before = textEditBefore;
  if (!o.text.trim()) {
    doc.objects = doc.objects.filter(x => x !== o);
    if (selected === o) selected = null;
  }
  remember(before);
  render();
  renderProps();
}

// --- Properties panel ----------------------------------------------------------

function currentType() {
  if (tool === 'crop') return 'crop';
  if (tool === 'ocr') return 'ocr';
  if (tool === 'pick') return 'pick';
  if (selected) return selected.type;
  return tool === 'select' ? null : tool;
}

function val(prop, fallback) {
  return selected && selected[prop] != null ? selected[prop] : fallback;
}

function renderProps() {
  const type = currentType();
  const toolLabel = TOOLS.find(t => t[0] === (selected ? selected.type : tool))?.[2] || '';
  let html = `<div class="ed-prop-title">${selected ? toolLabel + ' (ausgewählt)' : toolLabel}</div>`;

  if (type === 'redact') {
    const cats = { ...DEFAULTS.redact, ...(defaults.redact || {}) };
    html += `<p class="ed-hint">Erkennt den Text im Bild und verpixelt die gewählten Daten automatisch. Danach lässt sich jede Stelle einzeln anpassen oder mit Strg+Z zurücknehmen.</p>
      ${Object.entries(REDACT_RULES).map(([k, r]) => toggle(r.label, 'redact-' + k, cats[k])).join('')}
      <button class="detail-btn primary-btn ed-wide" data-act="redact-run">Finden und verpixeln</button>
      <p class="ed-hint" id="edRedactInfo" style="margin-top:10px"></p>`;
    propsEl.innerHTML = html;
    return;
  }
  if (type === 'pick') {
    const c = pickHistory[0];
    html += `<p class="ed-hint">Ins Bild klicken: Der Farbwert wird als HEX kopiert.</p>`;
    if (c) {
      html += `<div class="ed-pick"><span class="ed-pick-swatch" style="background:${c.hex}"></span>
        <div><b>${c.hex}</b><br><span class="ed-hint">RGB ${c.rgb}</span></div></div>
        <div class="ed-row"><button class="detail-btn small" data-act="pick-hex">HEX kopieren</button>
        <button class="detail-btn small" data-act="pick-rgb">RGB kopieren</button></div>
        <button class="detail-btn small ed-wide" data-act="pick-use" style="margin-top:6px">Als Zeichenfarbe verwenden</button>`;
      if (pickHistory.length > 1) {
        html += section('Zuletzt', `<div class="ed-swatches">${pickHistory.map((h, i) =>
          `<button class="ed-swatch" data-pick="${i}" style="background:${h.hex}" title="${h.hex}"></button>`).join('')}</div>`);
      }
    }
    propsEl.innerHTML = html;
    return;
  }
  if (type === 'ocr') {
    html = `<div class="ed-prop-title">Text erkennen und kopieren</div>
      <p class="ed-hint">Rahmen um den Text ziehen. Der erkannte Text landet sofort in der Zwischenablage und lässt sich hier noch korrigieren.</p>
      <textarea class="note-input ed-ocr-text" id="edOcrText" rows="9" spellcheck="false" placeholder="${ocrBusy ? 'Text wird erkannt...' : 'Noch kein Bereich gewählt'}">${escAttr(ocrText)}</textarea>
      <div class="ed-row"><button class="detail-btn primary-btn" data-act="ocr-copy" ${ocrText && !ocrBusy ? '' : 'disabled'}>Kopieren</button>
      <button class="detail-btn" data-act="ocr-all" ${ocrBusy ? 'disabled' : ''}>Ganzes Bild</button></div>`;
    propsEl.innerHTML = html;
    return;
  }
  if (type === 'crop') {
    html += `<p class="ed-hint">Bereich aufziehen, an den Ecken anpassen und mit Enter übernehmen.</p>
      <div class="ed-row"><button class="detail-btn primary-btn" data-act="crop-apply" ${cropDraft ? '' : 'disabled'}>Zuschneiden</button>
      <button class="detail-btn" data-act="crop-cancel">Abbrechen</button></div>
      ${doc.crop ? '<button class="detail-btn ed-wide" data-act="crop-clear">Zuschnitt entfernen</button>' : ''}`;
    propsEl.innerHTML = html;
    return;
  }
  if (!type) {
    const f = doc.frame || {};
    html += `<p class="ed-hint">Objekt anklicken, um es zu verschieben, in der Größe zu ändern oder zu löschen. Text per Doppelklick bearbeiten.</p>
      <div class="ed-prop-title" style="margin-top:14px">Rahmen und Effekte</div>
      <p class="ed-hint">Gilt beim Kopieren. Die gespeicherte Datei bleibt ohne Effekte.</p>
      ${toggle('Schatten', 'fx-shadow', f.shadow)}
      ${f.shadow ? `<div class="ed-seg"><button data-shadow="br" class="${f.shadowStyle !== 'all' ? 'on' : ''}">Unten rechts</button><button data-shadow="all" class="${f.shadowStyle === 'all' ? 'on' : ''}">Rundum</button></div>` : ''}
      ${toggle('Abgerundete Ecken', 'fx-rounded', f.rounded)}
      ${toggle('Rand', 'fx-border', f.border)}
      ${toggle('Abgerissene Kante unten', 'fx-torn', f.torn)}
      <button class="detail-btn small ed-wide" data-act="fx-default" style="margin-top:8px">Als Standard für alle Kopien</button>
      <p class="ed-hint" style="margin-top:14px">Tasten: A Pfeil, R Rechteck, E Ellipse, L Linie, T Text, N Nummer, H Marker, Z Lupe, X Verpixeln, C Zuschneiden, O Text kopieren, I Pipette.</p>`;
    propsEl.innerHTML = html;
    return;
  }

  if (type === 'highlight') {
    const current = val('color', defaults.hlColor);
    html += section('Farbe', `<div class="ed-swatches">${HL_COLORS.map(c => swatch(c, current)).join('')}</div>`);
  } else if (type !== 'blur') {
    const current = val('color', defaults.color);
    html += section('Farbe', `<div class="ed-swatches">${COLORS.map(c => swatch(c, current)).join('')}</div>`);
  }

  if (['arrow', 'line', 'rect', 'ellipse', 'magnify'].includes(type)) {
    const v = Math.round(val('lw', defaults.width * unit) / unit);
    html += section(`Linienstärke <span class="ed-val">${v}</span>`, `<input type="range" min="1" max="14" step="1" value="${v}" data-prop="lw">`);
  }
  if (type === 'magnify') {
    const f = selected && selected.sr ? selected.r / selected.sr : (defaults.lens || 2);
    html += section(`Vergrößerung <span class="ed-val">${f.toFixed(1)}×</span>`, `<input type="range" min="15" max="60" step="1" value="${Math.round(f * 10)}" data-lens="1">`);
    html += `<p class="ed-hint">Kleinen Kreis über die Stelle ziehen. Die Lupe lässt sich am Mittelpunkt verschieben und am Rand vergrößern.</p>`;
  }
  if (type === 'text') {
    const v = Math.round(val('size', defaults.textSize * unit) / unit);
    html += section(`Schriftgröße <span class="ed-val">${v}</span>`, `<input type="range" min="10" max="72" step="1" value="${v}" data-prop="size">`);
    html += toggle('Hintergrund', 'bg', val('bg', defaults.textBg));
  }
  if (type === 'step') {
    const v = Math.round(val('r', defaults.stepSize * unit) / unit);
    const n = selected ? `<div class="ed-row ed-step-n">Nummer <button class="ed-icon" data-act="step-dec">${icon('minus', 14)}</button><b>${selected.n}</b><button class="ed-icon" data-act="step-inc">${icon('plus', 14)}</button></div>` : '';
    html += section(`Größe <span class="ed-val">${v}</span>`, `<input type="range" min="8" max="40" step="1" value="${v}" data-prop="r">${n}`);
  }
  if (type === 'blur') {
    const mode = val('mode', defaults.blurMode);
    const v = Math.round(val('strength', defaults.blurStrength * unit) / unit);
    html += section('Art', `<div class="ed-seg"><button data-mode="pixelate" class="${mode === 'pixelate' ? 'on' : ''}">Verpixeln</button><button data-mode="blur" class="${mode === 'blur' ? 'on' : ''}">Weichzeichnen</button></div>`);
    html += section(`Stärke <span class="ed-val">${v}</span>`, `<input type="range" min="2" max="20" step="1" value="${v}" data-prop="strength">`);
  }
  if (type === 'rect' || type === 'ellipse') html += toggle('Füllung', 'fill', val('fill', defaults.fill));
  if (type === 'arrow') html += toggle('Gebogen', 'curved', val('curved', defaults.curved));
  if (SHADOW_TYPES.includes(type)) html += toggle('Schatten', 'shadow', val('shadow', defaults.shadow));

  if (selected) {
    html += `<div class="ed-row ed-obj-actions">
      <button class="detail-btn small" data-act="front" title="Nach vorne">Nach vorne</button>
      <button class="detail-btn small" data-act="back" title="Nach hinten">Nach hinten</button>
      <button class="detail-btn small danger-btn" data-act="delete" title="Löschen (Entf)">${icon('trash', 14)}</button></div>`;
  }
  propsEl.innerHTML = html;
}

const section = (label, body) => `<div class="ed-section"><div class="ed-label">${label}</div>${body}</div>`;
const swatch = (c, current) => `<button class="ed-swatch ${c.toLowerCase() === String(current).toLowerCase() ? 'on' : ''}" data-color="${c}" style="background:${c}" title="${c}"></button>`;
const toggle = (label, prop, on) => `<label class="ed-toggle"><span>${label}</span><span class="switch mini"><input type="checkbox" data-toggle="${prop}" ${on ? 'checked' : ''}><span></span></span></label>`;

function setStyle(prop, value, key) {
  const defaultsKey = {
    color: selected?.type === 'highlight' || (!selected && tool === 'highlight') ? 'hlColor' : 'color',
    lw: 'width', size: 'textSize', r: 'stepSize', strength: 'blurStrength',
    bg: 'textBg', fill: 'fill', curved: 'curved', shadow: 'shadow', mode: 'blurMode',
  }[prop];
  const scaled = ['lw', 'size', 'r', 'strength'].includes(prop);
  if (defaultsKey) {
    defaults[defaultsKey] = value;
    saveDefaults();
  }
  if (selected) {
    change(() => {
      selected[prop] = scaled ? value * unit : value;
      if (prop === 'curved' && !value) { delete selected.cx; delete selected.cy; }
    }, key);
  }
}

function onPropsClick(ev) {
  const pick = ev.target.closest('[data-pick]');
  if (pick) {
    const c = pickHistory[+pick.dataset.pick];
    pickHistory = [c, ...pickHistory.filter(h => h !== c)];
    copyText(c.hex, `${c.hex} kopiert`);
    renderProps();
    return;
  }
  const sw = ev.target.closest('[data-color]');
  if (sw) { setStyle('color', sw.dataset.color, ''); renderProps(); return; }
  const mode = ev.target.closest('[data-mode]');
  if (mode) { setStyle('mode', mode.dataset.mode, ''); renderProps(); return; }
  const shadow = ev.target.closest('[data-shadow]');
  if (shadow && doc?.frame) {
    change(() => { doc.frame = { ...doc.frame, shadowStyle: shadow.dataset.shadow }; });
    renderProps();
    return;
  }
  const act = ev.target.closest('[data-act]')?.dataset.act;
  if (!act) return;
  if (act === 'redact-run') runRedact();
  else if (act === 'ocr-copy') copyText(ocrText);
  else if (act === 'pick-hex' && pickHistory[0]) copyText(pickHistory[0].hex, `${pickHistory[0].hex} kopiert`);
  else if (act === 'pick-rgb' && pickHistory[0]) copyText(`rgb(${pickHistory[0].rgb})`, `rgb(${pickHistory[0].rgb}) kopiert`);
  else if (act === 'pick-use' && pickHistory[0]) {
    defaults.color = pickHistory[0].hex;
    saveDefaults();
    toast(`${pickHistory[0].hex} ist jetzt die Zeichenfarbe`);
  }
  else if (act === 'ocr-all') { ocrDraft = null; recognizeArea(null); }
  else if (act === 'fx-default') saveFrameDefault();
  else if (act === 'crop-apply') applyCrop();
  else if (act === 'crop-cancel') setTool('select');
  else if (act === 'crop-clear') { change(() => { doc.crop = null; }); cropDraft = null; setTool('select'); }
  else if (act === 'delete') deleteSelected();
  else if (act === 'front' && selected) change(() => { doc.objects = doc.objects.filter(o => o !== selected).concat(selected); });
  else if (act === 'back' && selected) change(() => { doc.objects = [selected].concat(doc.objects.filter(o => o !== selected)); });
  else if ((act === 'step-inc' || act === 'step-dec') && selected) {
    change(() => { selected.n = Math.max(1, selected.n + (act === 'step-inc' ? 1 : -1)); });
    renderProps();
  }
}

function onPropsInput(ev) {
  const t = ev.target;
  if (t.dataset.lens) {
    const f = parseInt(t.value) / 10;
    const label = t.closest('.ed-section')?.querySelector('.ed-val');
    if (label) label.textContent = f.toFixed(1) + '×';
    defaults.lens = f;
    saveDefaults();
    if (selected && selected.type === 'magnify') change(() => { selected.r = selected.sr * f; }, 'slider-lens');
    return;
  }
  if (t.dataset.toggle?.startsWith('fx-')) {
    const key = t.dataset.toggle.slice(3);
    change(() => {
      // All off stays an object: this image is copied without effects, not with the default ones.
      doc.frame = { ...(doc.frame || {}), [key]: t.checked };
    });
    if (key === 'shadow') renderProps();   // shows or hides the shadow style choice
    return;
  }
  if (t.id === 'edOcrText') {
    ocrText = t.value;
    const btn = propsEl.querySelector('[data-act="ocr-copy"]');
    if (btn) btn.disabled = !ocrText;
    return;
  }
  if (t.dataset.prop) {
    const v = parseInt(t.value);
    const label = t.closest('.ed-section')?.querySelector('.ed-val');
    if (label) label.textContent = v;
    setStyle(t.dataset.prop, v, 'slider-' + t.dataset.prop);
  } else if (t.dataset.toggle?.startsWith('redact-')) {
    defaults.redact = { ...DEFAULTS.redact, ...(defaults.redact || {}), [t.dataset.toggle.slice(7)]: t.checked };
    saveDefaults();
  } else if (t.dataset.toggle) {
    setStyle(t.dataset.toggle, t.checked, '');
  }
}

async function runRedact() {
  const info = $('edRedactInfo');
  const btn = propsEl.querySelector('[data-act="redact-run"]');
  if (btn) { btn.disabled = true; btn.textContent = 'Text wird erkannt...'; }
  try {
    const id = entry.id;
    const lines = await api.invoke('ocr_words', { id });
    if (!entry || entry.id !== id) return; // another image was opened meanwhile
    const cats = { ...DEFAULTS.redact, ...(defaults.redact || {}) };
    const boxes = findSensitive(lines, cats);
    const existing = doc.objects.filter(o => o.type === 'blur').map(norm);
    const fresh = boxes.filter(b => !existing.some(e => overlapRatio(b, e) > 0.8));
    if (fresh.length) {
      change(() => {
        for (const b of fresh) {
          doc.objects.push({ id: Math.random().toString(36).slice(2, 10), type: 'blur', ...b,
            mode: defaults.blurMode, strength: defaults.blurStrength * unit });
        }
      });
    }
    if (info) info.textContent = fresh.length
      ? `${fresh.length} Stelle${fresh.length === 1 ? '' : 'n'} verpixelt.`
      : (boxes.length ? 'Alles Gefundene ist schon verpixelt.' : 'Keine passenden Daten gefunden.');
  } catch (err) {
    if (info) info.textContent = `Fehlgeschlagen: ${err.message}`;
  } finally {
    if (btn) { btn.disabled = false; btn.textContent = 'Finden und verpixeln'; }
  }
}

// OCR of the original runs once per image; later areas reuse the word boxes.
async function loadOcrLines() {
  if (ocrCache.id === entry.id) return ocrCache.lines;
  const lines = await api.invoke('ocr_words', { id: entry.id });
  ocrCache = { id: entry.id, lines: lines || [] };
  return ocrCache.lines;
}

// Copies the words whose centre lies inside the area (or all words), keeping the line breaks.
async function recognizeArea(r) {
  const id = entry.id;
  ocrBusy = true;
  ocrText = '';
  renderProps();
  try {
    const lines = await loadOcrLines();
    if (!entry || entry.id !== id) return;
    const within = (w, b) => {
      const cx = w.x + w.w / 2, cy = w.y + w.h / 2;
      return cx >= b.x && cx <= b.x + b.w && cy >= b.y && cy <= b.y + b.h;
    };
    // Text under pixelated areas stays hidden; OCR ran on the original.
    const hidden = doc.objects.filter(o => o.type === 'blur').map(norm);
    const picked = lines.flatMap(l => l.words || [])
      .filter(w => (!r || within(w, r)) && !hidden.some(b => within(w, b)));
    ocrWords = r ? picked : [];
    ocrText = readingOrder(picked);
    if (ocrText) await copyText(ocrText);
    else toast('In diesem Bereich wurde kein Text erkannt', true);
  } catch (err) {
    toast(`Texterkennung fehlgeschlagen: ${err.message}`, true);
  } finally {
    ocrBusy = false;
    render();
    renderProps();
  }
}

// Windows OCR splits columns into separate lines; rebuild rows by vertical position instead.
// Wide gaps between words (table columns) become tabs, so the text pastes nicely into Excel.
function readingOrder(words) {
  const sorted = [...words].sort((a, b) => (a.y + a.h / 2) - (b.y + b.h / 2));
  const rows = [];
  for (const w of sorted) {
    const cy = w.y + w.h / 2;
    const row = rows.find(rw => Math.abs(rw.cy - cy) < Math.max(4, Math.min(rw.h, w.h) * 0.6));
    if (row) {
      row.words.push(w);
      row.cy = (row.cy * (row.words.length - 1) + cy) / row.words.length;
      row.h = Math.max(row.h, w.h);
    }
    else rows.push({ cy, h: w.h, words: [w] });
  }
  rows.sort((a, b) => a.cy - b.cy);
  return rows.map(row => {
    const ws = row.words.sort((a, b) => a.x - b.x);
    return ws.map((w, i) => {
      if (!i) return w.t;
      const gap = w.x - (ws[i - 1].x + ws[i - 1].w);
      return (gap > row.h * 1.6 ? '\t' : ' ') + w.t;
    }).join('');
  }).join('\n');
}

async function copyText(text, message) {
  if (!text) return;
  try {
    await navigator.clipboard.writeText(text);
  } catch {
    const ta = document.createElement('textarea');
    ta.value = text;
    document.body.appendChild(ta);
    ta.select();
    document.execCommand('copy');
    ta.remove();
  }
  const n = text.split('\n').length;
  toast(message || `Text kopiert (${n} Zeile${n === 1 ? '' : 'n'})`);
}

// Runs the rules over each OCR line and turns every match into the union of the words it covers.
function findSensitive(lines, cats) {
  const boxes = [];
  for (const line of lines || []) {
    const words = line.words || [];
    if (!words.length) continue;
    let text = '';
    const spans = words.map((w) => {
      const start = text.length ? text.length + 1 : 0;
      text += (text.length ? ' ' : '') + w.t;
      return { start, end: start + w.t.length, w };
    });
    const taken = [];
    for (const [key, rule] of Object.entries(REDACT_RULES)) {
      if (!cats[key]) continue;
      rule.re.lastIndex = 0;
      let m;
      while ((m = rule.re.exec(text))) {
        const s = m.index, e = s + m[0].length;
        if (key === 'phone') {
          const digits = m[0].replace(/\D/g, '').length;
          if (digits < 7 || /^\d{1,2}[./]\d{1,2}[./]\d{2,4}$/.test(m[0].trim())) continue;
        }
        if (taken.some(([ts, te]) => s < te && e > ts)) continue;
        taken.push([s, e]);
        const hit = spans.filter(sp => sp.start < e && sp.end > s).map(sp => sp.w);
        if (!hit.length) continue;
        const x1 = Math.min(...hit.map(w => w.x)), y1 = Math.min(...hit.map(w => w.y));
        const x2 = Math.max(...hit.map(w => w.x + w.w)), y2 = Math.max(...hit.map(w => w.y + w.h));
        const pad = Math.max(2, (y2 - y1) * 0.25);
        boxes.push({ x: Math.round(x1 - pad), y: Math.round(y1 - pad), w: Math.round(x2 - x1 + pad * 2), h: Math.round(y2 - y1 + pad * 2) });
      }
    }
  }
  return boxes;
}

function overlapRatio(a, b) {
  const w = Math.min(a.x + a.w, b.x + b.w) - Math.max(a.x, b.x);
  const h = Math.min(a.y + a.h, b.y + b.h) - Math.max(a.y, b.y);
  if (w <= 0 || h <= 0) return 0;
  return (w * h) / Math.min(a.w * a.h, b.w * b.h);
}

function deleteSelected() {
  if (!selected) return;
  const o = selected;
  selected = null;
  change(() => { doc.objects = doc.objects.filter(x => x !== o); });
  renderProps();
}

function applyCrop() {
  if (!cropDraft) return;
  const f = fullRect();
  const c = norm(cropDraft);
  const x = Math.max(0, Math.round(c.x)), y = Math.max(0, Math.round(c.y));
  const r = { x, y, w: Math.min(f.w, Math.round(c.x + c.w)) - x, h: Math.min(f.h, Math.round(c.y + c.h)) - y };
  const full = r.x === 0 && r.y === 0 && r.w === f.w && r.h === f.h;
  change(() => { doc.crop = full || r.w < 4 || r.h < 4 ? null : r; });
  cropDraft = null;
  setTool('select');
  requestAnimationFrame(fit);
}

// --- Zoom ------------------------------------------------------------------------

// Until the user zooms by hand, the image keeps fitting the window (also while the layout settles).
let autoFit = true;

function setZoom(z, byUser = true) {
  if (byUser) autoFit = false;
  zoom = Math.min(4, Math.max(0.05, z));
  render();
  if (editingText) sizeTextInput();
}

function fit() {
  if (!img) return;
  const v = viewRect();
  const w = scroller.clientWidth - 48, h = scroller.clientHeight - 48;
  if (w <= 0 || h <= 0) return;
  autoFit = true;
  setZoom(Math.min(1, w / v.w, h / v.h), false);
}

// --- Save, copy, restore ---------------------------------------------------------

// The saved file gets no frame effects (withFrame false); copying from the editor adds them.
function exportCanvas(withFrame = true) {
  const v = doc.crop || fullRect();
  const c = document.createElement('canvas');
  c.width = v.w;
  c.height = v.h;
  drawScene(c.getContext('2d'), v, null);
  return withFrame ? applyFrame(c) : c;
}

const toBlob = (c) => new Promise((resolve, reject) => c.toBlob(b => (b ? resolve(b) : reject(new Error('Bild konnte nicht erzeugt werden'))), 'image/png'));

async function save() {
  if (saving || !entry) return; // Ctrl+S while a save is running
  finishTextEdit();
  saving = true;
  const btn = $('edSave');
  btn.disabled = true;
  btn.textContent = 'Speichert...';
  // Take everything up front: the user may switch images while the requests run.
  const id = entry.id;
  const json = snapshot();
  try {
    const blob = await toBlob(exportCanvas(false));
    // Annotations first: if the image write then fails, the next save still has the newest annotations.
    await api.invoke('edit_doc', { id, doc: json });
    const res = await fetch(`/api/edit_image?id=${encodeURIComponent(id)}`, {
      method: 'POST',
      headers: { 'Content-Type': 'image/png', 'X-Token': api.token },
      body: blob,
    });
    if (!res.ok) throw new Error(await res.text());
    if (entry && entry.id === id) {
      savedJson = json;
      updateEditedState(true);
    }
    toast('Gespeichert');
    api.onSaved(id);
  } catch (err) {
    toast(`Speichern fehlgeschlagen: ${err.message}`, true);
  } finally {
    saving = false;
    btn.disabled = false;
    btn.textContent = 'Speichern';
  }
}

async function copyImage() {
  finishTextEdit();
  try {
    const blob = await toBlob(exportCanvas());
    await navigator.clipboard.write([new ClipboardItem({ 'image/png': blob })]);
    toast('In die Zwischenablage kopiert');
  } catch (err) {
    toast(`Kopieren fehlgeschlagen: ${err.message}`, true);
  }
}

async function restoreOriginal() {
  if (!confirm('Das Original wiederherstellen? Alle Bearbeitungen an diesem Bild gehen verloren.')) return;
  try {
    await api.invoke('edit_restore', { id: entry.id });
    const id = entry.id;
    savedJson = snapshot();
    entry = null;
    await openEditor(id);
    toast('Original wiederhergestellt');
    api.onSaved(id);
  } catch (err) {
    toast(`Wiederherstellen fehlgeschlagen: ${err.message}`, true);
  }
}

function updateEditedState(edited) {
  badgeEl.hidden = !edited;
  restoreBtn.hidden = !edited;
}

function closeEditor() {
  finishTextEdit();
  if (isDirty() && !confirm('Ungespeicherte Änderungen verwerfen?')) return;
  root.hidden = true;
  const id = entry?.id;
  entry = null;
  img = null;
  doc = null;
  api.onClosed(id);
}

// --- Tray, toast, keyboard ---------------------------------------------------------

function renderTray() {
  const recent = [...api.entries()]
    .sort((a, b) => new Date(b.captureTime || 0) - new Date(a.captureTime || 0))
    .slice(0, 16);
  trayEl.innerHTML = '<span class="ed-tray-label">Zuletzt</span>' + recent.map(e =>
    `<img data-id="${escAttr(e.id)}" class="${e.id === entry.id ? 'on' : ''}" src="${escAttr(api.thumbUrl(e))}" title="${escAttr(e.title || '')}" alt="">`).join('');
}

const escAttr = (s) => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));

let toastTimer = null;
function toast(msg, error = false) {
  toastEl.textContent = msg;
  toastEl.classList.toggle('error', error);
  toastEl.hidden = false;
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => { toastEl.hidden = true; }, error ? 5000 : 2200);
}

function onKeyDown(e) {
  if (!isEditorOpen()) return;
  if (document.getElementById('settingsModal')?.hidden === false) return;

  if (editingText) {
    if (e.key === 'Escape' || (e.key === 'Enter' && e.ctrlKey)) { e.preventDefault(); finishTextEdit(); }
    e.stopPropagation();
    return;
  }
  const inField = ['INPUT', 'SELECT', 'TEXTAREA'].includes(e.target.tagName) && e.target.type !== 'range' && e.target.type !== 'checkbox';
  if (inField) return;
  e.stopPropagation();

  const k = e.key.toLowerCase();
  if (e.ctrlKey || e.metaKey) {
    if (k === 'z' && !e.shiftKey) { e.preventDefault(); undo(); }
    else if (k === 'y' || (k === 'z' && e.shiftKey)) { e.preventDefault(); redo(); }
    else if (k === 's') { e.preventDefault(); save(); }
    else if (k === 'c') { e.preventDefault(); copyImage(); }
    else if (k === '0') { e.preventDefault(); fit(); }
    else if (k === '+' || k === '=') { e.preventDefault(); setZoom(zoom * 1.25); }
    else if (k === '-') { e.preventDefault(); setZoom(zoom / 1.25); }
    return;
  }

  if (e.key === 'Escape') {
    e.preventDefault();
    if (tool === 'crop') setTool('select');
    else if (tool === 'ocr' && (ocrDraft || ocrWords.length)) { ocrDraft = null; ocrWords = []; render(); }
    else if (selected) { selected = null; render(); renderProps(); }
    else closeEditor();
    return;
  }
  if (e.key === 'Enter' && tool === 'crop') { e.preventDefault(); applyCrop(); return; }
  if ((e.key === 'Delete' || e.key === 'Backspace') && selected) { e.preventDefault(); deleteSelected(); return; }
  if (e.key.startsWith('Arrow') && selected) {
    e.preventDefault();
    const step = (e.shiftKey ? 10 : 1) * unit;
    const dx = e.key === 'ArrowLeft' ? -step : e.key === 'ArrowRight' ? step : 0;
    const dy = e.key === 'ArrowUp' ? -step : e.key === 'ArrowDown' ? step : 0;
    change(() => moveObject(selected, { ...selected }, dx, dy), 'nudge');
    return;
  }
  if (TOOL_KEYS[k] && !e.altKey) { e.preventDefault(); setTool(TOOL_KEYS[k]); }
}

function loadImage(src) {
  return new Promise((resolve, reject) => {
    const i = new Image();
    i.onload = () => resolve(i);
    i.onerror = () => reject(new Error('load failed'));
    i.src = src;
  });
}

function $(id) {
  return document.getElementById(id);
}
