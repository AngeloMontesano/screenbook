import { initEditor, openEditor, isEditorOpen } from './editor.js';

// Language of the interface (see i18n.js): German texts in this file are translated on their way to the screen.
const I18N = window.I18N;

const token = new URLSearchParams(location.search).get('t') || '';

const MONTHS = ['Januar','Februar','März','April','Mai','Juni','Juli','August','September','Oktober','November','Dezember'];
// Stored values stay English; only the display is German.
const MODE_LABELS = { Region: 'Bereich', Window: 'Fenster', 'Full screen': 'Bildschirm', Fullscreen: 'Bildschirm', FullScreen: 'Bildschirm', Scrolling: 'Scrollend', File: 'Datei', GIF: 'GIF-Video', Combined: 'Kombiniert' };
const META_LABELS = { combined: 'Zusammengesetzt aus', duration: 'Dauer', 'window title': 'Fenstertitel', windowtitle: 'Fenstertitel', app: 'Programm', process: 'Prozess', 'file name': 'Dateiname', folder: 'Ordner', owner: 'Quelle' };
const modeLabel = (m) => MODE_LABELS[m] || m;
const PAGE = 300;
const SOURCE_ICONS = { folder: '&#x1F4C1;' };

let allEntries = [];
let filteredEntries = [];
let sources = [];
let ocrIndex = {};
let libVersion = -1;
let ocrVersion = -1;
let selectedId = null;
let selectedIds = new Set();
let anchorId = null;
let currentSort = { field: 'date', asc: false };
let sidebarFilter = null;
let showAllApps = false;
// View: tiles (size adjustable) or a list with details; remembered per browser profile.
let viewMode = 'grid';
let cardSize = 190;
try {
  viewMode = localStorage.getItem('view-mode') === 'list' ? 'list' : 'grid';
  cardSize = Math.min(480, Math.max(120, parseInt(localStorage.getItem('card-size'), 10) || 190));
} catch {}
let dupGroups = null; // [[id, ...]] from the last duplicate search
let dupSimilar = false;
let dupBusy = false;
let renderLimit = PAGE;
let searchDebounce = null;
let flashTimer = null;
let ocrState = null;
let manualOcrId = null;
let settingsDraft = null;
let polling = false;

const $ = (id) => document.getElementById(id);
const thumbGrid = $('thumbGrid');
const searchInput = $('searchInput');
const modeFilter = $('modeFilter');
const sidebarContent = $('sidebarContent');
const statusText = $('statusText');
const ocrStatusEl = $('ocrStatus');
const countLabel = $('countLabel');
const detailEmpty = $('detailEmpty');
const detailContent = $('detailContent');
const btnOcrAll = $('btnOcrAll');
const settingsModal = $('settingsModal');

async function invoke(cmd, args = {}) {
  const res = await fetch(`/api/${cmd}`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', 'X-Token': token },
    body: JSON.stringify(args),
  });
  const text = await res.text();
  if (!res.ok) throw new Error(text || res.statusText);
  return text ? JSON.parse(text) : null;
}

// --- Helpers ---
const hasOcrText = (id) => !!(ocrIndex[id] && ocrIndex[id].trim());
const findEntry = (id) => allEntries.find(e => e.id === id);
const sourceById = (id) => sources.find(s => s.id === id);
// rev changes when the image is edited, so the browser does not show a cached thumbnail.
const thumbUrl = (e) => `/thumb/${encodeURIComponent(e.id)}?t=${encodeURIComponent(token)}&v=${e.rev || 0}`;
const imageUrl = (e) => `/image/${encodeURIComponent(e.id)}?t=${encodeURIComponent(token)}&v=${e.rev || 0}`;
const PLACEHOLDER = '<div class="thumb-placeholder">&#x1F5BC;</div>';

function esc(s) {
  return String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
}

function parseDate(str) {
  return str ? new Date(str) : new Date(0);
}

function formatDate(str) {
  const d = parseDate(str);
  if (!str || isNaN(d.getTime())) return '';
  return d.toLocaleDateString(I18N.locale, { day: '2-digit', month: 'short', year: 'numeric' }) +
    '  ' + d.toLocaleTimeString(I18N.locale, { hour: '2-digit', minute: '2-digit' });
}

function formatDateFull(str) {
  const d = parseDate(str);
  if (!str || isNaN(d.getTime())) return 'unbekannt';
  return d.toLocaleString(I18N.locale);
}

function formatSize(bytes) {
  if (!bytes) return 'unbekannt';
  if (bytes < 1024) return bytes + ' B';
  if (bytes < 1048576) return (bytes / 1024).toLocaleString(I18N.locale, { maximumFractionDigits: 1 }) + ' KB';
  return (bytes / 1048576).toLocaleString(I18N.locale, { maximumFractionDigits: 1 }) + ' MB';
}

// Window titles mostly end with the application: "Posteingang - user@x.com - Outlook".
// Greenshot replaces characters like "|" and ":" with "_" in file names.
function appFromTitle(title) {
  const t = String(title || '').replace(/[\s\-–—_|]+$/, '').trim();
  if (!t) return '';
  const parts = t.split(/ [-–—_|] /);
  const last = parts[parts.length - 1].trim();
  // "Cherwell Service Management (lizenziert fuer ...)" -> "Cherwell Service Management"
  const app = last.replace(/\s*\([^)]*\)?\s*$/, '').trim() || last;
  return app.length > 50 ? '' : app;
}

function tagCounts() {
  const counts = new Map();
  for (const e of allEntries) for (const t of e.tags || []) counts.set(t, (counts.get(t) || 0) + 1);
  return [...counts.entries()].sort((a, b) => b[1] - a[1] || a[0].localeCompare(b[0]));
}

function appCounts() {
  const counts = new Map();
  for (const e of allEntries) if (e.app) counts.set(e.app, (counts.get(e.app) || 0) + 1);
  return [...counts.entries()].filter(([, n]) => n >= 2).sort((a, b) => b[1] - a[1]);
}

function folderName(path) {
  const parts = String(path || '').split(/[\\/]/).filter(Boolean);
  return parts.length ? parts[parts.length - 1] : path;
}

function flash(msg) {
  statusText.textContent = msg;
  clearTimeout(flashTimer);
  flashTimer = setTimeout(updateStatus, 2500);
}

// Last line of defence for actions without their own try/catch (folder pickers, clipboard, refresh).
window.addEventListener('unhandledrejection', (ev) => {
  ev.preventDefault();
  flash(`Fehler: ${ev.reason?.message || ev.reason || 'unbekannt'}`);
});

// --- Sidebar ---
function buildSidebar() {
  const tree = {};
  for (const e of allEntries) {
    if (!e.captureTime) continue;
    const d = parseDate(e.captureTime);
    const y = d.getFullYear();
    const m = d.getMonth();
    tree[y] ??= {};
    tree[y][m] = (tree[y][m] || 0) + 1;
  }
  const withText = allEntries.filter(e => hasOcrText(e.id)).length;
  const f = sidebarFilter;

  let html = `<div class="sidebar-title">Bibliothek</div>
    <div class="sidebar-item ${!f ? 'active' : ''}" data-filter="all">
      <span class="label"><span class="icon">&#x1F5C2;</span><span class="name">Alle Screenshots</span></span><span class="count">${allEntries.length}</span>
    </div>
    <div class="sidebar-item ${f?.ocr ? 'active' : ''}" data-filter="ocr">
      <span class="label"><span class="icon">&#x1F4DD;</span><span class="name">Mit Text (OCR)</span></span><span class="count">${withText}</span>
    </div>
    <div class="sidebar-item ${f?.note ? 'active' : ''}" data-filter="note">
      <span class="label"><span class="icon">&#x270E;</span><span class="name">Mit Notiz</span></span><span class="count">${allEntries.filter(e => e.note).length}</span>
    </div>
    <div class="sidebar-item ${f?.fav ? 'active' : ''}" data-filter="fav">
      <span class="label"><span class="icon">&#x2B50;</span><span class="name">Favoriten</span></span><span class="count">${allEntries.filter(e => e.fav).length}</span>
    </div>
    <div class="sidebar-item ${f?.dup ? 'active' : ''}" data-filter="dup" title="Gleiche oder fast gleiche Screenshots finden">
      <span class="label"><span class="icon">&#x29C9;</span><span class="name">Duplikate</span></span><span class="count">${dupGroups ? dupSurplus() : ''}</span>
    </div>
    <div class="sidebar-title">Quellen</div>`;

  for (const src of sources) {
    const active = f?.source === src.id;
    html += `<div class="sidebar-item ${active ? 'active' : ''} ${src.exists ? '' : 'missing'}" data-source="${esc(src.id)}"
        title="${esc(src.path)}${src.exists ? '' : ' (nicht gefunden)'}">
      <span class="label"><span class="icon">${SOURCE_ICONS[src.type] || SOURCE_ICONS.folder}</span><span class="name">${esc(src.name)}</span></span>
      <span class="count">${src.exists ? src.count : '!'}</span>
    </div>`;
  }
  html += `<div class="sidebar-item add-source" data-filter="add"><span class="label"><span class="icon">+</span><span class="name">Ordner hinzufügen...</span></span></div>`;

  const tags = tagCounts();
  if (tags.length) {
    html += '<div class="sidebar-title">Tags</div>';
    for (const [tag, count] of tags) {
      html += `<div class="sidebar-item ${f?.tag === tag ? 'active' : ''}" data-tag="${esc(tag)}" title="${esc(tag)}">
        <span class="label"><span class="icon">#</span><span class="name">${esc(tag)}</span></span><span class="count">${count}</span>
      </div>`;
    }
  }

  const apps = appCounts();
  if (apps.length) {
    const showAll = showAllApps;
    const visible = showAll ? apps : apps.slice(0, 10);
    if (f?.app && !visible.some(([a]) => a === f.app)) visible.push(apps.find(([a]) => a === f.app) || [f.app, 0]);
    html += '<div class="sidebar-title">Apps</div>';
    for (const [app, count] of visible) {
      html += `<div class="sidebar-item ${f?.app === app ? 'active' : ''}" data-app="${esc(app)}" title="${esc(app)}">
        <span class="label"><span class="icon">&#x1FA9F;</span><span class="name">${esc(app)}</span></span><span class="count">${count}</span>
      </div>`;
    }
    if (apps.length > 10) {
      html += `<div class="sidebar-item add-source" data-filter="apps-toggle"><span class="label"><span class="icon">${showAll ? '&#x25B4;' : '&#x25BE;'}</span>
        <span class="name">${showAll ? 'Weniger anzeigen' : `Alle ${apps.length} Apps anzeigen`}</span></span></div>`;
    }
  }

  html += '<div class="sidebar-title">Nach Datum</div>';

  for (const year of Object.keys(tree).sort((a, b) => b - a)) {
    const yearCount = Object.values(tree[year]).reduce((a, b) => a + b, 0);
    const isOpen = f?.year == year;
    const isYearActive = isOpen && f.month === undefined;
    html += `<div class="sidebar-year ${isYearActive ? 'active' : ''}" data-year="${year}">
      <span class="arrow ${isOpen ? 'open' : ''}">&#x25B6;</span>${year}<span class="count">${yearCount}</span>
    </div><div class="sidebar-months ${isOpen ? 'open' : ''}">`;
    for (const m of Object.keys(tree[year]).sort((a, b) => b - a)) {
      const isMonthActive = isOpen && f.month == m;
      html += `<div class="sidebar-month ${isMonthActive ? 'active' : ''}" data-year="${year}" data-month="${m}">
        <span>${MONTHS[m]}</span><span class="count">${tree[year][m]}</span>
      </div>`;
    }
    html += '</div>';
  }

  sidebarContent.innerHTML = html;
}

function setSidebarFilter(filter) {
  sidebarFilter = filter;
  applyFilters();
  buildSidebar();
}

sidebarContent.addEventListener('click', (ev) => {
  const el = ev.target.closest('[data-filter], [data-source], [data-app], [data-tag], .sidebar-year, .sidebar-month');
  if (!el) return;
  if (el.dataset.tag) return setSidebarFilter(sidebarFilter?.tag === el.dataset.tag ? null : { tag: el.dataset.tag });
  if (el.dataset.filter === 'fav') return setSidebarFilter(sidebarFilter?.fav ? null : { fav: true });
  if (el.dataset.filter === 'dup') {
    if (sidebarFilter?.dup) return setSidebarFilter(null);
    setSidebarFilter({ dup: true });
    if (!dupGroups && !dupBusy) findDuplicates();
    return;
  }
  if (el.dataset.filter === 'apps-toggle') {
    showAllApps = !showAllApps;
    return buildSidebar();
  }
  if (el.dataset.app) return setSidebarFilter(sidebarFilter?.app === el.dataset.app ? null : { app: el.dataset.app });
  if (el.dataset.filter === 'all') return setSidebarFilter(null);
  if (el.dataset.filter === 'ocr') return setSidebarFilter(sidebarFilter?.ocr ? null : { ocr: true });
  if (el.dataset.filter === 'note') return setSidebarFilter(sidebarFilter?.note ? null : { note: true });
  if (el.dataset.filter === 'add') return openSettings({ addFolder: true });
  if (el.dataset.source) return setSidebarFilter(sidebarFilter?.source === el.dataset.source ? null : { source: el.dataset.source });
  if (el.classList.contains('sidebar-month')) {
    return setSidebarFilter({ year: parseInt(el.dataset.year), month: parseInt(el.dataset.month) });
  }
  const year = parseInt(el.dataset.year);
  const same = sidebarFilter?.year === year && sidebarFilter.month === undefined;
  setSidebarFilter(same ? null : { year });
});

// --- Filtering & sorting ---
function applyFilters({ keepScroll = false } = {}) {
  const query = searchInput.value.toLowerCase().trim();
  const mode = modeFilter.value;
  const f = sidebarFilter;

  if (f?.dup) {
    // Group order matters here, so no search filter or sorting.
    filteredEntries = liveDupGroups().flat().map(findEntry);
    renderGrid();
    updateStatus();
    return;
  }

  filteredEntries = allEntries.filter(e => {
    if (f?.ocr && !hasOcrText(e.id)) return false;
    if (f?.note && !e.note) return false;
    if (f?.fav && !e.fav) return false;
    if (f?.tag && !(e.tags || []).includes(f.tag)) return false;
    if (f?.source && e.source !== f.source) return false;
    if (f?.app && e.app !== f.app) return false;
    if (f?.year !== undefined) {
      const d = parseDate(e.captureTime);
      if (d.getFullYear() !== f.year) return false;
      if (f.month !== undefined && d.getMonth() !== f.month) return false;
    }
    if (mode && e.captureMode !== mode) return false;
    if (query) {
      const searchable = [
        e.title, e.app, e.note, ...(e.tags || []), e.captureMode, modeLabel(e.captureMode), e.filePath, e.sourceName, ocrIndex[e.id] || '',
        ...Object.values(e.metaData || {}),
      ].join(' ').toLowerCase();
      if (!searchable.includes(query)) return false;
    }
    return true;
  });

  sortEntries();
  if (!keepScroll) renderLimit = PAGE;
  renderGrid(keepScroll);
  updateStatus();
}

function sortEntries() {
  const { field, asc } = currentSort;
  filteredEntries.sort((a, b) => {
    let cmp = 0;
    if (field === 'date') cmp = parseDate(a.captureTime) - parseDate(b.captureTime);
    else if (field === 'name') cmp = (a.title || '').localeCompare(b.title || '');
    else if (field === 'size') cmp = (a.fileSizeBytes || 0) - (b.fileSizeBytes || 0);
    else if (field === 'source') cmp = (a.sourceName || '').localeCompare(b.sourceName || '') || (parseDate(a.captureTime) - parseDate(b.captureTime));
    return asc ? cmp : -cmp;
  });
}

// --- Grid ---
function emptyHtml() {
  let msg = 'Keine Screenshots passen zum aktuellen Filter';
  if (!allEntries.length) {
    msg = sources.length
      ? 'In deinen Quellen wurden noch keine Screenshots gefunden'
      : 'Keine Quellen eingerichtet. In den Einstellungen einen Ordner hinzufügen.';
  }
  return `<div class="empty-state"><div class="icon">&#x1F4F7;</div><div class="msg">${esc(msg)}</div></div>`;
}

function createCard(entry) {
  const card = document.createElement('div');
  card.className = 'thumb-card' + (selectedIds.has(entry.id) ? ' selected' : '');
  card.dataset.id = entry.id;
  card.title = entry.filePath || '';
  card.innerHTML = `
    <div class="thumb-image-wrap"><img alt="" loading="lazy" /></div>
    ${hasOcrText(entry.id) ? '<div class="ocr-dot" title="Text erkannt"></div>' : ''}
    ${badgesHtml(entry)}
    <div class="thumb-info">
      <div class="thumb-title">${esc(entry.title || entry.id)}</div>
      <div class="thumb-date">${esc(formatDate(entry.captureTime))}</div>
    </div>
    <div class="thumb-meta"><span title="${esc(entry.app || '')}">${esc(entry.app || '')}</span><span>${esc(entry.fileSizeBytes ? formatSize(entry.fileSizeBytes) : '')}</span><span title="${esc(entry.sourceName || '')}">${esc(entry.sourceName || '')}</span></div>
    ${tagsHtml(entry)}`;
  const img = card.querySelector('img');
  img.draggable = false;
  img.addEventListener('error', () => { img.parentElement.innerHTML = PLACEHOLDER; }, { once: true });
  // Big tiles would blur the small thumbnails; load the image itself instead (only visible ones load).
  img.src = viewMode === 'grid' && cardSize >= BIG_TILE ? imageUrl(entry) : thumbUrl(entry);

  // Dragging a card into Explorer, Outlook or Teams drops the image file.
  card.draggable = true;
  card.addEventListener('dragstart', (ev) => {
    const name = String(entry.filePath || '').split(/[\\/]/).pop() || `${entry.id}.png`;
    const mime = /\.jpe?g$/i.test(name) ? 'image/jpeg' : 'image/png';
    ev.dataTransfer.setData('DownloadURL', `${mime}:${name}:${location.origin}${imageUrl(entry)}`);
    ev.dataTransfer.effectAllowed = 'copy';
  });
  return card;
}

function badgesHtml(e) {
  const inner = (e.fav ? '<span class="b-fav" title="Favorit">&#x2605;</span>' : '') +
    (e.note ? `<span class="b-note" title="${esc(e.note)}">&#x270E;</span>` : '');
  return inner ? `<div class="card-badges">${inner}</div>` : '';
}

function tagsHtml(e) {
  return e.tags?.length ? `<div class="thumb-tags">${e.tags.slice(0, 3).map(t => `<span>${esc(t)}</span>`).join('')}</div>` : '';
}

function refreshCard(id) {
  const card = cardFor(id);
  const e = findEntry(id);
  if (!card || !e) return;
  card.querySelector('.card-badges')?.remove();
  card.querySelector('.thumb-tags')?.remove();
  const badges = badgesHtml(e);
  if (badges) card.querySelector('.thumb-image-wrap').insertAdjacentHTML('afterend', badges);
  const tags = tagsHtml(e);
  if (tags) card.querySelector('.thumb-info').insertAdjacentHTML('afterend', tags);
}

function renderGrid(keepScroll = false) {
  const scroll = thumbGrid.scrollTop;
  if (sidebarFilter?.dup) {
    renderDupGrid();
    thumbGrid.scrollTop = keepScroll ? scroll : 0;
    return;
  }
  if (!filteredEntries.length) {
    thumbGrid.innerHTML = emptyHtml();
    return;
  }
  const frag = document.createDocumentFragment();
  for (const entry of filteredEntries.slice(0, renderLimit)) frag.appendChild(createCard(entry));
  thumbGrid.replaceChildren(frag);
  thumbGrid.scrollTop = keepScroll ? scroll : 0;
}

// --- View mode & tile size ---
const BIG_TILE = 330;

function applyView(rerender) {
  thumbGrid.classList.toggle('list-view', viewMode === 'list');
  thumbGrid.style.setProperty('--card-w', cardSize + 'px');
  const slider = $('cardSize');
  slider.value = cardSize;
  slider.disabled = viewMode === 'list';
  for (const b of document.querySelectorAll('[data-view]')) b.classList.toggle('active', b.dataset.view === viewMode);
  if (rerender) renderGrid(true);
}

function setCardSize(px) {
  const wasBig = cardSize >= BIG_TILE;
  cardSize = Math.min(480, Math.max(120, Math.round(px / 10) * 10));
  try { localStorage.setItem('card-size', cardSize); } catch {}
  applyView(wasBig !== (cardSize >= BIG_TILE));
}

$('cardSize').addEventListener('input', (ev) => setCardSize(+ev.target.value));
$('viewToggle').addEventListener('click', (ev) => {
  const b = ev.target.closest('[data-view]');
  if (!b || b.dataset.view === viewMode) return;
  viewMode = b.dataset.view;
  try { localStorage.setItem('view-mode', viewMode); } catch {}
  applyView(true);
  if (selectedId) cardFor(selectedId)?.scrollIntoView({ block: 'nearest' });
});
thumbGrid.addEventListener('wheel', (ev) => {
  if (!ev.ctrlKey || viewMode === 'list') return;
  ev.preventDefault();
  setCardSize(cardSize + (ev.deltaY < 0 ? 20 : -20));
}, { passive: false });
applyView(false);

// --- Duplicates ---
async function findDuplicates() {
  dupBusy = true;
  if (sidebarFilter?.dup) renderGrid();
  try {
    dupGroups = await invoke('duplicates', { similar: dupSimilar });
  } catch (err) {
    flash(`Duplikatsuche fehlgeschlagen: ${err.message}`);
    dupGroups = [];
  } finally {
    dupBusy = false;
  }
  buildSidebar();
  if (sidebarFilter?.dup) applyFilters();
}

const liveDupGroups = () => (dupGroups || []).map(g => g.filter(id => findEntry(id))).filter(g => g.length > 1);
const dupSurplus = () => liveDupGroups().reduce((n, g) => n + g.length - 1, 0);

// The copy to keep: favourite, note, tags or edits win, otherwise the newest.
function dupKeeper(group) {
  const score = (e) => (e.fav ? 8 : 0) + (e.note ? 4 : 0) + (e.tags?.length ? 2 : 0) + (e.edited ? 1 : 0);
  return group.map(findEntry).sort((a, b) => score(b) - score(a) || parseDate(b.captureTime) - parseDate(a.captureTime))[0].id;
}

function markDuplicates() {
  selectedIds = new Set();
  for (const g of liveDupGroups()) {
    const keep = dupKeeper(g);
    for (const id of g) if (id !== keep) selectedIds.add(id);
  }
  anchorId = null;
  showSelection();
}

function renderDupGrid() {
  const groups = liveDupGroups();
  const surplus = groups.reduce((n, g) => n + g.length - 1, 0);
  const frag = document.createDocumentFragment();
  const head = document.createElement('div');
  head.className = 'dup-banner';
  const msg = dupBusy ? 'Suche läuft... Beim ersten Mal dauert das etwas.'
    : !dupGroups ? 'Noch nicht gesucht.'
    : groups.length ? `${groups.length} ${groups.length === 1 ? 'Gruppe' : 'Gruppen'} gefunden, ${surplus} ${surplus === 1 ? 'Bild ist' : 'Bilder sind'} doppelt. Grün umrandet bleibt.`
    : 'Keine Duplikate gefunden.';
  head.innerHTML = `<span class="dup-msg">${esc(msg)}</span>
    <label class="dup-similar"><input type="checkbox" id="dupSimilar" ${dupSimilar ? 'checked' : ''} ${dupBusy ? 'disabled' : ''}> auch ähnliche Bilder</label>
    ${surplus && !dupBusy ? '<button class="detail-btn primary-btn small" id="dupMark">Doppelte markieren</button>' : ''}
    <button class="detail-btn small" id="dupRescan" ${dupBusy ? 'disabled' : ''}>Neu suchen</button>`;
  frag.appendChild(head);
  groups.forEach((g, i) => {
    const h = document.createElement('div');
    h.className = 'dup-group-head';
    h.textContent = `Gruppe ${i + 1} · ${g.length} Bilder`;
    frag.appendChild(h);
    const keep = dupKeeper(g);
    for (const id of g) {
      const card = createCard(findEntry(id));
      if (id === keep) card.classList.add('dup-keep');
      frag.appendChild(card);
    }
  });
  thumbGrid.replaceChildren(frag);
}

thumbGrid.addEventListener('change', (ev) => {
  if (ev.target.id !== 'dupSimilar') return;
  dupSimilar = ev.target.checked;
  findDuplicates();
});

function renderMore() {
  const rendered = thumbGrid.querySelectorAll('.thumb-card').length;
  if (!rendered || rendered >= filteredEntries.length) return false;
  renderLimit = rendered + PAGE;
  const frag = document.createDocumentFragment();
  for (const entry of filteredEntries.slice(rendered, renderLimit)) frag.appendChild(createCard(entry));
  thumbGrid.appendChild(frag);
  return true;
}

thumbGrid.addEventListener('scroll', () => {
  if (thumbGrid.scrollTop + thumbGrid.clientHeight > thumbGrid.scrollHeight - 800) renderMore();
});

thumbGrid.addEventListener('click', (ev) => {
  if (ev.target.closest('#dupMark')) return markDuplicates();
  if (ev.target.closest('#dupRescan')) return findDuplicates();
  const card = ev.target.closest('.thumb-card');
  if (!card) return;
  const id = card.dataset.id;
  if (ev.shiftKey && anchorId) {
    const a = filteredEntries.findIndex(e => e.id === anchorId);
    const b = filteredEntries.findIndex(e => e.id === id);
    if (a >= 0 && b >= 0) {
      if (!ev.ctrlKey) selectedIds = new Set();
      for (let i = Math.min(a, b); i <= Math.max(a, b); i++) selectedIds.add(filteredEntries[i].id);
      showSelection();
      return;
    }
  }
  if (ev.ctrlKey || ev.metaKey) {
    if (selectedIds.has(id)) selectedIds.delete(id); else selectedIds.add(id);
    anchorId = id;
    showSelection();
    return;
  }
  selectEntry(id);
});

function refreshSelectionClasses() {
  for (const c of thumbGrid.querySelectorAll('.thumb-card')) c.classList.toggle('selected', selectedIds.has(c.dataset.id));
}

function showSelection() {
  refreshSelectionClasses();
  if (selectedIds.size === 0) return showEmptyDetail();
  if (selectedIds.size === 1) return selectEntry([...selectedIds][0], { keepAnchor: true });

  selectedId = null;
  detailEmpty.style.display = 'none';
  detailContent.style.display = 'none';
  $('multiSelect').style.display = 'block';
  const ids = [...selectedIds];
  $('multiCount').textContent = `${ids.length} Screenshots ausgewählt`;
  const shown = ids.slice(0, 8).map(id => findEntry(id)).filter(Boolean);
  $('multiThumbs').innerHTML = shown.map(e => `<img src="${esc(thumbUrl(e))}" alt="" />`).join('') +
    (ids.length > shown.length ? `<div class="more">+${ids.length - shown.length}</div>` : '');
}

async function deleteSelection() {
  const ids = [...selectedIds].filter(id => findEntry(id));
  if (!ids.length) return;
  const question = ids.length === 1
    ? `„${findEntry(ids[0]).title || 'Screenshot'}“ in den Papierkorb verschieben?`
    : `${ids.length} Screenshots in den Papierkorb verschieben?`;
  if (!confirm(question)) return;
  try {
    const res = await invoke('delete', { ids });
    const gone = new Set(res.deleted);
    allEntries = allEntries.filter(e => !gone.has(e.id));
    showEmptyDetail();
    buildSidebar();
    applyFilters({ keepScroll: true });
    flash(res.failed.length
      ? `${res.deleted.length} gelöscht, ${res.failed.length} fehlgeschlagen (${res.failed[0]})`
      : `${res.deleted.length} ${res.deleted.length === 1 ? 'Screenshot' : 'Screenshots'} in den Papierkorb verschoben`);
  } catch (err) {
    flash(`Löschen fehlgeschlagen: ${err.message}`);
  }
}

$('btnDelete').onclick = deleteSelection;
$('btnDeleteMulti').onclick = deleteSelection;
$('btnClearSelection').onclick = () => showEmptyDetail();

thumbGrid.addEventListener('dblclick', (ev) => {
  const card = ev.target.closest('.thumb-card');
  if (card) openEditor(card.dataset.id);
});

function cardFor(id) {
  for (const c of thumbGrid.querySelectorAll('.thumb-card')) if (c.dataset.id === id) return c;
  return null;
}

function refreshOcrDots() {
  for (const card of thumbGrid.querySelectorAll('.thumb-card')) {
    if (card.querySelector('.ocr-dot') || !hasOcrText(card.dataset.id)) continue;
    card.querySelector('.thumb-image-wrap').insertAdjacentHTML('afterend', '<div class="ocr-dot" title="Text erkannt"></div>');
  }
}

// --- Detail panel ---
function showEmptyDetail() {
  selectedId = null;
  selectedIds = new Set();
  refreshSelectionClasses();
  detailEmpty.style.display = 'flex';
  detailContent.style.display = 'none';
  $('multiSelect').style.display = 'none';
}

function selectEntry(id, { keepAnchor = false } = {}) {
  const entry = findEntry(id);
  if (!entry) return;
  selectedId = id;
  selectedIds = new Set([id]);
  if (!keepAnchor) anchorId = id;

  const idx = filteredEntries.findIndex(e => e.id === id);
  while (idx >= 0 && idx >= thumbGrid.querySelectorAll('.thumb-card').length && renderMore()) { /* render until visible */ }
  refreshSelectionClasses();
  const card = cardFor(id);
  if (card) card.scrollIntoView({ block: 'nearest' });

  detailEmpty.style.display = 'none';
  $('multiSelect').style.display = 'none';
  detailContent.style.display = 'block';

  $('dTitle').textContent = entry.title || entry.id;
  if (entry.edited) $('dTitle').insertAdjacentHTML('beforeend', '<span class="edited-tag">bearbeitet</span>');
  $('dTime').textContent = formatDateFull(entry.captureTime);
  $('dSource').textContent = entry.sourceName || '';
  $('dApp').textContent = entry.app || '';
  $('rowApp').style.display = entry.app ? '' : 'none';
  $('dMode').textContent = modeLabel(entry.captureMode || '');
  $('rowMode').style.display = entry.captureMode ? '' : 'none';
  const dims = entry.width && entry.height ? `${entry.width} × ${entry.height}` : 'unbekannt';
  $('dSize').textContent = `${dims} (${formatSize(entry.fileSizeBytes)})`;
  $('dFile').textContent = entry.filePath || 'unbekannt';

  renderOcrSection(entry);
  renderMetadata(entry);
  if (noteEntryId && noteEntryId !== entry.id) saveNote();
  noteEntryId = entry.id;
  $('dNote').value = entry.note || '';
  $('noteStatus').textContent = '';
  renderTags(entry);
  $('btnFav').classList.toggle('on', !!entry.fav);
  $('btnFav').innerHTML = entry.fav ? '&#x2605;' : '&#x2606;';

  const preview = $('previewImg');
  preview.onerror = () => { preview.onerror = null; preview.src = thumbUrl(entry); };
  preview.src = imageUrl(entry);
}

function renderOcrSection(entry, error = '') {
  const processed = entry.id in ocrIndex;
  const has = hasOcrText(entry.id);
  const running = manualOcrId === entry.id;

  $('ocrDot').style.display = has ? 'inline-block' : 'none';
  $('ocrText').style.display = has ? 'block' : 'none';
  $('ocrText').textContent = has ? ocrIndex[entry.id] : '';
  $('btnCopyOcr').style.display = has ? 'inline-block' : 'none';

  const note = $('noOcr');
  note.style.display = has ? 'none' : 'block';
  note.classList.toggle('ocr-error', !!error);
  if (error) note.textContent = `Texterkennung fehlgeschlagen: ${error}`;
  else if (running) note.textContent = 'Text wird erkannt...';
  else note.textContent = processed ? 'In diesem Bild wurde kein Text gefunden' : 'Noch kein Text erkannt';

  const btn = $('btnRunOcr');
  btn.disabled = running || ocrState?.available === false && !!ocrState?.error;
  btn.textContent = running ? 'Wird erkannt...' : (processed ? 'Erneut erkennen' : 'Text erkennen');
}

function renderMetadata(entry) {
  const meta = Object.entries(entry.metaData || {});
  $('metaSection').style.display = meta.length ? 'block' : 'none';
  $('metaGrid').innerHTML = meta.map(([k, v]) =>
    `<span class="metadata-key">${esc(META_LABELS[k] || k)}</span><span class="detail-value">${esc(v)}</span>`).join('');
}

function updateStatus() {
  statusText.textContent = `${filteredEntries.length} von ${allEntries.length} Screenshots`;
  countLabel.textContent = `${filteredEntries.length} Einträge`;
}

function updateModeFilter() {
  const modes = [...new Set(allEntries.map(e => e.captureMode).filter(Boolean))].sort();
  const current = modeFilter.value;
  modeFilter.innerHTML = '<option value="">Alle Modi</option>' +
    modes.map(m => `<option value="${esc(m)}">${esc(modeLabel(m))}</option>`).join('');
  if (modes.includes(current)) modeFilter.value = current;
}

// --- Data & state ---
async function loadLibrary() {
  const lib = await invoke('library');
  const first = libVersion < 0;
  allEntries = lib.entries || [];
  for (const e of allEntries) {
    // Own captures know the real program; UWP apps all run in ApplicationFrameHost, so use the title there.
    const known = e.metaData?.app;
    e.app = known && e.metaData?.process !== 'ApplicationFrameHost'
      ? known
      : appFromTitle(e.metaData?.['window title'] || e.metaData?.windowtitle || e.title);
  }
  sources = lib.sources || [];
  libVersion = lib.version;
  if (sidebarFilter?.source && !sourceById(sidebarFilter.source)) sidebarFilter = null;
  updateModeFilter();
  buildSidebar();
  applyFilters({ keepScroll: !first });
  if (selectedIds.size > 1) {
    selectedIds = new Set([...selectedIds].filter(id => findEntry(id)));
    showSelection();
  } else if (selectedId && !findEntry(selectedId)) {
    showEmptyDetail();
  }
  selectPending();
  openPendingGuide();
}

// A capture started from the dashboard is selected as soon as the library has picked up the file.
let pendingSelectId = null;
let pendingSelectUntil = 0;
let pendingEdit = false;
let pendingGuide = null;

// After a click recording: wait until the library has all steps, then open the guide dialog with them.
function openPendingGuide() {
  if (!pendingGuide) return;
  if (Date.now() > pendingGuide.until) { pendingGuide = null; return; }
  const steps = allEntries.filter(e => (e.tags || []).includes(pendingGuide.tag));
  if (steps.length < pendingGuide.count) return;
  const tag = pendingGuide.tag;
  pendingGuide = null;
  sidebarFilter = { tag };
  searchInput.value = '';
  buildSidebar();
  applyFilters();
  selectedIds = new Set(steps.map(e => e.id));
  showSelection();
  openGuide();
  $('guideTitle').value = tag.replace('Klickfolge', 'Anleitung');
}

function selectPending() {
  if (!pendingSelectId) return;
  if (Date.now() > pendingSelectUntil) { pendingSelectId = null; return; }
  if (!findEntry(pendingSelectId)) return;
  if (!filteredEntries.some(e => e.id === pendingSelectId)) {
    sidebarFilter = null;
    searchInput.value = '';
    modeFilter.value = '';
    buildSidebar();
    applyFilters();
  }
  const id = pendingSelectId;
  pendingSelectId = null;
  selectEntry(id);
  if (pendingEdit) openEditor(id);
  pendingEdit = false;
}

async function loadOcr(version) {
  ocrIndex = await invoke('ocr_index') || {};
  ocrVersion = version;
  refreshOcrDots();
  buildSidebar();
  if (searchInput.value.trim() || sidebarFilter?.ocr) applyFilters({ keepScroll: true });
  const entry = selectedId && findEntry(selectedId);
  if (entry && manualOcrId !== entry.id) renderOcrSection(entry);
}

function renderOcrStatus(state) {
  const o = state.ocr;
  let text = '';
  if (o.running) text = `OCR ${o.done}/${o.total}${o.current ? ': ' + o.current : ''}`;
  else if (!o.available && o.error) text = `OCR nicht verfügbar: ${o.error}`;
  else if (o.auto) text = `OCR: automatisch${o.language ? ' (' + o.language + ')' : ''}`;
  else if (o.language) text = `OCR: ${o.language}`;
  if (state.scanning) text = 'Quellen werden eingelesen...' + (text ? '   |   ' + text : '');
  ocrStatusEl.textContent = text;

  btnOcrAll.textContent = o.running ? 'Erkennung stoppen' : 'Text erkennen';
  btnOcrAll.disabled = !o.available && !!o.error;
}

async function pollState() {
  if (polling) return;
  polling = true;
  try {
    const state = await invoke('state');
    if (state.version !== libVersion) await loadLibrary();
    if (state.ocrVersion !== ocrVersion) await loadOcr(state.ocrVersion);
    ocrState = state.ocr;
    renderOcrStatus(state);
    if (state.pendingAction === 'settings') openSettings();
    if (state.pendingAction === 'help') openHelp();
    if (state.pendingAction?.startsWith('guide:')) {
      const rest = state.pendingAction.slice(6);
      const sep = rest.indexOf(':');
      pendingGuide = { count: parseInt(rest.slice(0, sep)), tag: rest.slice(sep + 1), until: Date.now() + 30000 };
      openPendingGuide();
    }
    if (state.pendingAction?.startsWith('select:') || state.pendingAction?.startsWith('edit:')) {
      const [kind, id] = [state.pendingAction.split(':')[0], state.pendingAction.slice(state.pendingAction.indexOf(':') + 1)];
      pendingSelectId = id;
      pendingEdit = kind === 'edit';
      pendingSelectUntil = Date.now() + 15000;
      selectPending();
    }
  } catch (err) {
    statusText.textContent = 'Keine Verbindung zu Screenbook. Läuft die App noch im Infobereich?';
  } finally {
    polling = false;
  }
}

// --- Actions ---
async function openEntry(id) {
  try { await invoke('open_file', { id }); }
  catch (err) { flash(`Öffnen nicht möglich: ${err.message}`); }
}

// --- Notes: saved automatically while typing ---
let noteEntryId = null;
let noteTimer = null;

async function saveNote() {
  clearTimeout(noteTimer);
  const id = noteEntryId;
  const entry = findEntry(id);
  if (!entry) return;
  const text = $('dNote').value.trim();
  if ((entry.note || '') === text) return;
  try {
    await invoke('note_set', { id, text });
    entry.note = text;
    if (noteEntryId === id) $('noteStatus').textContent = 'Gespeichert';
    refreshCard(id);
    buildSidebar();
  } catch (err) {
    if (noteEntryId === id) $('noteStatus').textContent = 'Speichern fehlgeschlagen';
  }
}

$('dNote').addEventListener('input', () => {
  $('noteStatus').textContent = '…';
  clearTimeout(noteTimer);
  noteTimer = setTimeout(saveNote, 700);
});
$('dNote').addEventListener('blur', saveNote);

// --- Tags & favourites ---
function renderTags(entry) {
  $('tagChips').innerHTML = (entry.tags || []).map(t =>
    `<span class="tag-chip">${esc(t)}<button data-remove-tag="${esc(t)}" title="Tag entfernen">&#x2715;</button></span>`).join('');
  $('tagList').innerHTML = tagCounts().map(([t]) => `<option value="${esc(t)}"></option>`).join('');
}

// Optimistic: quick Enter-Enter must build on the previous tag, not on the server's last answer.
// Requests are chained so the server always receives the lists in order.
let tagQueue = Promise.resolve();
function saveTags(entry, tags) {
  const before = entry.tags || [];
  entry.tags = tags;
  renderTags(entry);
  refreshCard(entry.id);
  buildSidebar();
  tagQueue = tagQueue.then(() => invoke('tags_set', { id: entry.id, tags })).catch((err) => {
    entry.tags = before;
    renderTags(entry);
    refreshCard(entry.id);
    buildSidebar();
    flash(`Tags konnten nicht gespeichert werden: ${err.message}`);
  });
  return tagQueue;
}

$('tagInput').addEventListener('keydown', (ev) => {
  const entry = findEntry(selectedId);
  if (!entry) return;
  if (ev.key === 'Enter') {
    ev.preventDefault();
    const tag = ev.target.value.trim();
    ev.target.value = '';
    if (tag && !(entry.tags || []).some(t => t.toLowerCase() === tag.toLowerCase())) saveTags(entry, [...(entry.tags || []), tag]);
  } else if (ev.key === 'Backspace' && !ev.target.value && entry.tags?.length) {
    saveTags(entry, entry.tags.slice(0, -1));
  }
});

$('tagChips').addEventListener('click', (ev) => {
  const btn = ev.target.closest('[data-remove-tag]');
  const entry = findEntry(selectedId);
  if (btn && entry) saveTags(entry, (entry.tags || []).filter(t => t !== btn.dataset.removeTag));
});
$('tagEditor').addEventListener('click', (ev) => { if (ev.target.id === 'tagEditor') $('tagInput').focus(); });

async function setFavorite(ids, fav) {
  try {
    await invoke('fav_set', { ids, fav });
    for (const id of ids) {
      const e = findEntry(id);
      if (e) e.fav = fav;
      refreshCard(id);
    }
    buildSidebar();
    if (sidebarFilter?.fav) applyFilters({ keepScroll: true });
  } catch (err) {
    flash(`Favorit konnte nicht gesetzt werden: ${err.message}`);
  }
}

$('btnFav').onclick = async () => {
  const entry = findEntry(selectedId);
  if (!entry) return;
  await setFavorite([entry.id], !entry.fav);
  $('btnFav').classList.toggle('on', !!entry.fav);
  $('btnFav').innerHTML = entry.fav ? '&#x2605;' : '&#x2606;';
};

// --- Sharing ---
$('btnCopyImage').onclick = async () => {
  const entry = findEntry(selectedId);
  if (!entry) return;
  try {
    // The app copies it, with the default effects from the settings.
    await invoke('copy_image', { id: entry.id });
    flash('Bild kopiert');
  } catch (err) {
    flash(`Kopieren fehlgeschlagen: ${err.message}`);
  }
};

async function mail(ids) {
  const first = findEntry(ids[0]);
  const subject = ids.length === 1 ? `Screenshot: ${first?.title || ''}` : `${ids.length} Screenshots`;
  try {
    await invoke('mail', { ids, subject });
    flash('Outlook-Mail geöffnet');
  } catch (err) {
    flash(`Mail fehlgeschlagen: ${err.message}`);
  }
}

$('btnMail').onclick = () => selectedId && mail([selectedId]);
$('btnMailMulti').onclick = () => mail([...selectedIds]);
$('btnPin').onclick = async () => {
  if (!selectedId) return;
  try { await invoke('pin', { id: selectedId }); }
  catch (err) { flash(`Anheften fehlgeschlagen: ${err.message}`); }
};
$('btnFavMulti').onclick = () => {
  const ids = [...selectedIds];
  const allFav = ids.every(id => findEntry(id)?.fav);
  setFavorite(ids, !allFav);
};
$('btnTagMulti').onclick = async () => {
  const ids = [...selectedIds];
  const tag = (prompt(`Tag für ${ids.length} Screenshots:`) || '').trim();
  if (!tag) return;
  try {
    await invoke('tags_add', { ids, tag });
    for (const id of ids) {
      const e = findEntry(id);
      if (e && !(e.tags || []).some(t => t.toLowerCase() === tag.toLowerCase())) e.tags = [...(e.tags || []), tag];
      refreshCard(id);
    }
    buildSidebar();
    flash(`Tag „${tag}“ hinzugefügt`);
  } catch (err) {
    flash(`Tag konnte nicht gesetzt werden: ${err.message}`);
  }
};

// --- Guide export ---
const guideModal = $('guideModal');
let guideSteps = [];

function openGuide() {
  // Start in capture order; the user can reorder in the dialog.
  guideSteps = [...selectedIds].map(id => findEntry(id)).filter(Boolean)
    .sort((a, b) => parseDate(a.captureTime) - parseDate(b.captureTime))
    .map(e => ({ id: e.id, text: e.note || '' }));
  if (!guideSteps.length) return;
  $('guideTitle').value = (I18N.lang === 'en' ? 'Guide ' : 'Anleitung ') + new Date().toLocaleDateString(I18N.locale);
  try { $('guideFormat').value = localStorage.getItem('guide-format') || 'docx'; } catch {}
  $('guideTarget').textContent = 'Wird in Dokumente\\Screenshot-Anleitungen gespeichert';
  renderGuideSteps();
  guideModal.hidden = false;
  $('guideTitle').focus();
  $('guideTitle').select();
}

function renderGuideSteps() {
  $('guideSteps').innerHTML = guideSteps.map((s, i) => {
    const e = findEntry(s.id);
    return `<div class="guide-step">
      <span class="num">${i + 1}</span>
      <img src="${esc(thumbUrl(e))}" alt="" />
      <textarea class="note-input" data-step="${i}" placeholder="Was passiert in diesem Schritt?">${esc(s.text)}</textarea>
      <div class="moves">
        <button class="icon-btn" data-edit-step="${i}" title="Im Editor anpassen">&#x270E;</button>
        <button class="icon-btn" data-move="${i}" data-dir="-1" title="Nach oben" ${i === 0 ? 'disabled' : ''}>&#x25B2;</button>
        <button class="icon-btn" data-move="${i}" data-dir="1" title="Nach unten" ${i === guideSteps.length - 1 ? 'disabled' : ''}>&#x25BC;</button>
        <button class="icon-btn danger" data-drop="${i}" title="Schritt entfernen">&#x2715;</button>
      </div>
    </div>`;
  }).join('');
}

$('guideSteps').addEventListener('input', (ev) => {
  const i = ev.target.dataset.step;
  if (i != null) guideSteps[+i].text = ev.target.value;
});

// Editing a step leaves the dialog; it comes back with the same order and texts when the editor closes.
let guideResume = false;

function resumeGuide() {
  if (!guideResume) return;
  guideResume = false;
  renderGuideSteps();
  guideModal.hidden = false;
}

$('guideSteps').addEventListener('click', (ev) => {
  const move = ev.target.closest('[data-move]');
  const drop = ev.target.closest('[data-drop]');
  const edit = ev.target.closest('[data-edit-step]');
  if (edit) {
    guideResume = true;
    guideModal.hidden = true;
    openEditor(guideSteps[+edit.dataset.editStep].id);
    return;
  }
  if (move) {
    const i = +move.dataset.move, j = i + +move.dataset.dir;
    [guideSteps[i], guideSteps[j]] = [guideSteps[j], guideSteps[i]];
    renderGuideSteps();
  } else if (drop) {
    guideSteps.splice(+drop.dataset.drop, 1);
    if (!guideSteps.length) guideModal.hidden = true;
    else renderGuideSteps();
  }
});

$('btnGuide').onclick = openGuide;
$('btnGuideClose').onclick = () => { guideModal.hidden = true; };
$('btnGuideCancel').onclick = () => { guideModal.hidden = true; };
$('btnGuideExport').onclick = async () => {
  const btn = $('btnGuideExport');
  const format = $('guideFormat').value;
  try { localStorage.setItem('guide-format', format); } catch {}
  btn.disabled = true;
  btn.textContent = 'Wird erstellt...';
  try {
    const res = await invoke('export_guide', { title: $('guideTitle').value.trim(), format, steps: guideSteps });
    for (const s of guideSteps) {
      const e = findEntry(s.id);
      if (e) { e.note = s.text.trim(); refreshCard(s.id); }
    }
    buildSidebar();
    guideModal.hidden = true;
    flash(`Anleitung erstellt: ${res.path}`);
  } catch (err) {
    flash(`Export fehlgeschlagen: ${err.message}`);
  } finally {
    btn.disabled = false;
    btn.textContent = 'Exportieren';
  }
};

$('btnOpen').onclick = () => selectedId && openEntry(selectedId);
$('btnEdit').onclick = () => selectedId && openEditor(selectedId);

$('btnFolder').onclick = async () => {
  if (!selectedId) return;
  try { await invoke('open_in_explorer', { id: selectedId }); }
  catch (err) { flash(`Ordner kann nicht geöffnet werden: ${err.message}`); }
};

$('btnCopyPath').onclick = async () => {
  const entry = findEntry(selectedId);
  if (!entry?.filePath) return;
  await navigator.clipboard.writeText(entry.filePath);
  flash('Pfad kopiert');
};

$('btnCopyOcr').onclick = async () => {
  const text = ocrIndex[selectedId];
  if (!text) return;
  await navigator.clipboard.writeText(text);
  flash('Text kopiert');
};

$('btnRunOcr').onclick = async () => {
  const entry = findEntry(selectedId);
  if (!entry || manualOcrId) return;
  manualOcrId = entry.id;
  renderOcrSection(entry);
  let error = '';
  try {
    ocrIndex[entry.id] = (await invoke('run_ocr', { id: entry.id })) || '';
    refreshOcrDots();
    buildSidebar();
  } catch (err) {
    error = err.message;
  }
  manualOcrId = null;
  if (selectedId === entry.id) renderOcrSection(entry, error);
};

btnOcrAll.onclick = async () => {
  try {
    await invoke(ocrState?.running ? 'ocr_stop' : 'ocr_all');
    setTimeout(pollState, 300);
  } catch (err) {
    flash(err.message);
  }
};

$('btnRefresh').onclick = async () => {
  await invoke('rescan');
  flash('Quellen werden neu eingelesen...');
  setTimeout(pollState, 800);
};

$('btnSettings').onclick = () => openSettings();

// --- Combine several screenshots into one image ---
const combineModal = $('combineModal');
const COMBINE_DEFAULTS = { layout: 'row', gap: 16, bg: '#ffffff', equal: true, numbers: false, border: false, openEditor: false };
let combine = null; // { items: [{ id, img }], opts }

function combineOpts() {
  let saved = {};
  try { saved = JSON.parse(localStorage.getItem('combine-options') || '{}'); } catch {}
  return { ...COMBINE_DEFAULTS, ...saved };
}

async function openCombine() {
  const entries = [...selectedIds].map(findEntry).filter(Boolean)
    .filter(e => !/\.gif$/i.test(e.filePath || ''))
    .sort((a, b) => parseDate(a.captureTime) - parseDate(b.captureTime));
  if (entries.length < 2) { flash('Für das Kombinieren mindestens zwei Bilder markieren (keine GIFs)'); return; }
  if (entries.length > 12) { flash('Höchstens 12 Bilder auf einmal kombinieren'); return; }
  flash('Bilder werden geladen...');
  let images;
  try {
    images = await Promise.all(entries.map(e => new Promise((resolve, reject) => {
      const img = new Image();
      img.onload = () => resolve(img);
      img.onerror = () => reject(new Error(e.title || e.id));
      img.src = imageUrl(e);
    })));
  } catch (err) {
    flash(`Bild konnte nicht geladen werden: ${err.message}`);
    return;
  }
  combine = { items: entries.map((e, i) => ({ id: e.id, img: images[i] })), opts: combineOpts() };
  $('combineName').value = (I18N.lang === 'en' ? 'Combined ' : 'Kombiniert ') + new Date().toLocaleDateString(I18N.locale);
  syncCombineControls();
  renderCombineOrder();
  combineModal.hidden = false;
  drawCombine();
  updateStatus();
}

function syncCombineControls() {
  const o = combine.opts;
  for (const b of $('combineLayout').children) b.classList.toggle('on', b.dataset.layout === o.layout);
  for (const b of $('combineBg').children) b.classList.toggle('on', b.dataset.bg === o.bg);
  $('combineGap').value = o.gap;
  $('combineGapVal').textContent = o.gap + ' px';
  $('combineEqual').checked = o.equal;
  $('combineNumbers').checked = o.numbers;
  $('combineBorder').checked = o.border;
  $('combineOpenEditor').checked = o.openEditor;
}

function renderCombineOrder() {
  const n = combine.items.length;
  $('combineOrder').innerHTML = combine.items.map((it, i) => `<div class="combine-item">
      <img src="${esc(thumbUrl(findEntry(it.id)))}" alt=""><span class="num">${i + 1}</span>
      <div class="combine-moves">
        <button class="icon-btn" data-cmove="${i}" data-dir="-1" title="Nach vorne" ${i === 0 ? 'disabled' : ''}>&#x25C0;</button>
        <button class="icon-btn" data-cmove="${i}" data-dir="1" title="Nach hinten" ${i === n - 1 ? 'disabled' : ''}>&#x25B6;</button>
      </div></div>`).join('');
}

// Lays the images out; "equal" scales them to a common height (row) or width (column, grid).
// The median size is the target, so one tiny or huge image does not blur or shrink all the others.
function combineLayout() {
  const { layout, gap, equal } = combine.opts;
  const imgs = combine.items.map(it => ({ w: it.img.naturalWidth, h: it.img.naturalHeight, img: it.img }));
  const n = imgs.length;
  const cols = layout === 'row' ? n : layout === 'column' ? 1 : Math.ceil(Math.sqrt(n));
  const median = (vals) => { const s = [...vals].sort((a, b) => a - b); return s[Math.floor((s.length - 1) / 2)]; };
  if (equal) {
    if (layout === 'row') {
      const h = median(imgs.map(i => i.h));
      for (const i of imgs) { i.w = Math.round(i.w * h / i.h); i.h = h; }
    } else {
      const w = median(imgs.map(i => i.w));
      for (const i of imgs) { i.h = Math.round(i.h * w / i.w); i.w = w; }
    }
  }
  const rows = [];
  for (let r = 0; r < Math.ceil(n / cols); r++) rows.push(imgs.slice(r * cols, r * cols + cols));
  const colW = [];
  for (let c = 0; c < cols; c++) colW[c] = Math.max(0, ...rows.map(row => (row[c] ? row[c].w : 0)));
  const rowH = rows.map(row => Math.max(...row.map(i => i.h)));
  const pad = gap;
  const W = colW.reduce((a, b) => a + b, 0) + gap * (cols - 1) + pad * 2;
  const H = rowH.reduce((a, b) => a + b, 0) + gap * (rows.length - 1) + pad * 2;
  let y = pad;
  rows.forEach((row, r) => {
    let x = pad;
    row.forEach((i, c) => {
      // Centre each image in its cell.
      i.x = x + Math.round((colW[c] - i.w) / 2);
      i.y = y + Math.round((rowH[r] - i.h) / 2);
      x += colW[c] + gap;
    });
    y += rowH[r] + gap;
  });
  // Browsers cannot handle huge canvases; shrink everything if needed.
  const scale = Math.min(1, 16000 / W, 16000 / H, Math.sqrt(120e6 / (W * H)));
  return { W: Math.round(W * scale), H: Math.round(H * scale), scale, imgs };
}

function renderCombined(canvas) {
  const { W, H, scale, imgs } = combineLayout();
  const o = combine.opts;
  canvas.width = W;
  canvas.height = H;
  const g = canvas.getContext('2d');
  g.clearRect(0, 0, W, H);
  if (o.bg !== 'transparent') { g.fillStyle = o.bg; g.fillRect(0, 0, W, H); }
  g.imageSmoothingQuality = 'high';
  const unit = Math.max(1, Math.min(...imgs.map(i => Math.min(i.w, i.h))) / 500) * scale;
  imgs.forEach((i, k) => {
    const x = i.x * scale, y = i.y * scale, w = i.w * scale, h = i.h * scale;
    g.drawImage(i.img, x, y, w, h);
    if (o.border) {
      g.lineWidth = Math.max(1, 1.5 * unit);
      g.strokeStyle = o.bg === '#1e1e2e' ? 'rgba(255,255,255,0.35)' : 'rgba(0,0,0,0.25)';
      g.strokeRect(x + g.lineWidth / 2, y + g.lineWidth / 2, w - g.lineWidth, h - g.lineWidth);
    }
    if (o.numbers) {
      const r = Math.max(12, 16 * unit);
      const cx = x + r * 1.4, cy = y + r * 1.4;
      g.save();
      g.shadowColor = 'rgba(0,0,0,0.35)';
      g.shadowBlur = 6 * unit;
      g.fillStyle = '#E24B4A';
      g.beginPath();
      g.arc(cx, cy, r, 0, Math.PI * 2);
      g.fill();
      g.restore();
      g.lineWidth = Math.max(1.5, r * 0.14);
      g.strokeStyle = '#fff';
      g.stroke();
      g.fillStyle = '#fff';
      g.font = `700 ${r * 1.15}px "Segoe UI", system-ui, sans-serif`;
      g.textAlign = 'center';
      g.textBaseline = 'middle';
      g.fillText(String(k + 1), cx, cy + r * 0.05);
    }
  });
  return canvas;
}

function drawCombine() {
  const c = renderCombined($('combineCanvas'));
  $('combineSize').textContent = `${c.width} × ${c.height} px`;
}

function setCombineOpt(key, value) {
  combine.opts[key] = value;
  try { localStorage.setItem('combine-options', JSON.stringify(combine.opts)); } catch {}
  syncCombineControls();
  drawCombine();
}

const combineBlob = () => new Promise((resolve, reject) =>
  renderCombined(document.createElement('canvas')).toBlob(b => (b ? resolve(b) : reject(new Error('Bild zu groß'))), 'image/png'));

async function saveCombine() {
  const btn = $('btnCombineSave');
  btn.disabled = true;
  btn.textContent = 'Speichert...';
  try {
    const blob = await combineBlob();
    const title = $('combineName').value.trim();
    const res = await fetch(`/api/combine_save?count=${combine.items.length}&title=${encodeURIComponent(title)}`, {
      method: 'POST', headers: { 'Content-Type': 'image/png', 'X-Token': token }, body: blob,
    });
    const text = await res.text();
    if (!res.ok) throw new Error(text || res.statusText);
    const { id } = JSON.parse(text);
    const openAfter = combine.opts.openEditor;
    combineModal.hidden = true;
    combine = null;
    // The folder scan picks the new file up within a moment.
    for (let i = 0; i < 20 && !findEntry(id); i++) {
      await new Promise(r => setTimeout(r, 300));
      await loadLibrary();
    }
    if (findEntry(id)) {
      setSidebarFilter(null);
      selectEntry(id);
      if (openAfter) openEditor(id);
    }
    flash('Kombiniertes Bild gespeichert');
  } catch (err) {
    flash(`Speichern fehlgeschlagen: ${err.message}`);
  } finally {
    btn.disabled = false;
    btn.textContent = 'Als neues Bild speichern';
  }
}

async function copyCombine() {
  try {
    const blob = await combineBlob();
    await navigator.clipboard.write([new ClipboardItem({ 'image/png': blob })]);
    flash('Kombiniertes Bild in die Zwischenablage kopiert');
  } catch (err) {
    flash(`Kopieren fehlgeschlagen: ${err.message}`);
  }
}

const closeCombine = () => { combineModal.hidden = true; combine = null; };
$('btnCombine').onclick = openCombine;
$('btnCombineClose').onclick = closeCombine;
$('btnCombineSave').onclick = saveCombine;
$('btnCombineCopy').onclick = copyCombine;
combineModal.addEventListener('mousedown', (ev) => { if (ev.target === combineModal) closeCombine(); });
$('combineLayout').onclick = (ev) => { const b = ev.target.closest('[data-layout]'); if (b) setCombineOpt('layout', b.dataset.layout); };
$('combineBg').onclick = (ev) => { const b = ev.target.closest('[data-bg]'); if (b) setCombineOpt('bg', b.dataset.bg); };
$('combineGap').oninput = (ev) => setCombineOpt('gap', +ev.target.value);
$('combineEqual').onchange = (ev) => setCombineOpt('equal', ev.target.checked);
$('combineNumbers').onchange = (ev) => setCombineOpt('numbers', ev.target.checked);
$('combineBorder').onchange = (ev) => setCombineOpt('border', ev.target.checked);
$('combineOpenEditor').onchange = (ev) => setCombineOpt('openEditor', ev.target.checked);
$('combineOrder').onclick = (ev) => {
  const b = ev.target.closest('[data-cmove]');
  if (!b) return;
  const i = +b.dataset.cmove, j = i + +b.dataset.dir;
  [combine.items[i], combine.items[j]] = [combine.items[j], combine.items[i]];
  renderCombineOrder();
  drawCombine();
};

// --- Help & about ---
const helpModal = $('helpModal');

async function openHelp() {
  helpModal.hidden = false;
  try {
    const [about, cfg] = await Promise.all([invoke('about'), invoke('settings_get')]);
    $('helpVersion').textContent = `Version ${about.version} · Build vom ${about.built}`;
    $('helpDeveloper').textContent = about.developer;
    const hotkeys = cfg.settings.Hotkeys || {};
    $('helpHotkeys').innerHTML = Object.entries(HOTKEY_NAMES).map(([key, name]) =>
      `<span>${esc(name)}</span><kbd>${hotkeys[key] ? esc(displayHotkey(hotkeys[key])) : '<i>nicht belegt</i>'}</kbd>`).join('');
    $('helpSystem').innerHTML = [
      ['Programm', about.exe], ['Einstellungen', about.settingsFolder], ['Daten und Sicherungen', about.dataFolder],
      ['Laufzeit', about.runtime], ['Windows', about.os],
    ].map(([k, v]) => `<span>${esc(k)}</span><span title="${esc(v)}">${esc(v)}</span>`).join('');
  } catch (err) {
    $('helpVersion').textContent = `Infos nicht verfügbar: ${err.message}`;
  }
}

const closeHelp = () => { helpModal.hidden = true; };
$('btnHelp').onclick = openHelp;
$('btnHelpClose').onclick = closeHelp;
$('btnHelpOk').onclick = closeHelp;
helpModal.addEventListener('mousedown', (ev) => { if (ev.target === helpModal) closeHelp(); });

document.querySelectorAll('.sort-btn').forEach(btn => {
  btn.onclick = () => {
    const field = btn.dataset.sort;
    currentSort = currentSort.field === field ? { field, asc: !currentSort.asc } : { field, asc: field === 'name' || field === 'source' };
    document.querySelectorAll('.sort-btn').forEach(b => {
      const active = b.dataset.sort === field;
      b.classList.toggle('active', active);
      let arrow = b.querySelector('.sort-arrow');
      if (!arrow) {
        arrow = document.createElement('span');
        arrow.className = 'sort-arrow';
        b.appendChild(arrow);
      }
      arrow.textContent = active ? (currentSort.asc ? '▲' : '▼') : '';
    });
    applyFilters();
  };
});

searchInput.oninput = () => {
  clearTimeout(searchDebounce);
  searchDebounce = setTimeout(applyFilters, 200);
};

modeFilter.onchange = () => applyFilters();

// --- Capture ---
const captureMenu = $('captureMenu');
const HOTKEY_NAMES = {
  region: 'Bereich',
  window: 'Fenster (aktives Fenster)',
  fullscreen: 'Bildschirm (Monitor mit Mauszeiger)',
  scrolling: 'Scrollendes Fenster',
  delayed: 'Bereich, zeitverzögert',
  text: 'Text aufnehmen (OCR)',
  clicks: 'Klickfolge starten / beenden',
  gif: 'Bildschirmvideo (GIF) starten / beenden',
};

// Shown with German keyboard labels; stored as English key names for RegisterHotKey.
const KEY_LABELS = { PrintScreen: 'Druck', Ctrl: 'Strg', Shift: 'Umschalt', Space: 'Leertaste', Delete: 'Entf', Insert: 'Einfg', Home: 'Pos1', End: 'Ende', PageUp: 'Bild auf', PageDown: 'Bild ab', Up: '↑', Down: '↓', Left: '←', Right: '→' };
const displayHotkey = (combo) => (combo || '').split('+').filter(Boolean).map(k => KEY_LABELS[k] || k).join(' + ');

async function loadCaptureInfo() {
  try {
    const res = await invoke('settings_get');
    const hotkeys = res.settings.Hotkeys || {};
    for (const kbd of document.querySelectorAll('[data-hotkey]')) {
      const combo = hotkeys[kbd.dataset.hotkey];
      kbd.textContent = combo ? displayHotkey(combo) + (res.hotkeyErrors?.[kbd.dataset.hotkey] ? ' (belegt)' : '') : '';
    }
    $('delayedLabel').textContent = `Zeitverzögert (${res.settings.CaptureDelay} s)`;
  } catch {}
}

$('btnCapture').onclick = (ev) => {
  ev.stopPropagation();
  captureMenu.hidden = !captureMenu.hidden;
};

captureMenu.addEventListener('click', async (ev) => {
  const btn = ev.target.closest('[data-capture]');
  if (!btn) return;
  captureMenu.hidden = true;
  try { await invoke('capture', { mode: btn.dataset.capture }); }
  catch (err) { flash(`Aufnahme fehlgeschlagen: ${err.message}`); }
});

document.addEventListener('click', (ev) => {
  if (!captureMenu.hidden && !ev.target.closest('.capture-menu')) captureMenu.hidden = true;
});

function renderHotkeys() {
  const hotkeys = settingsDraft.settings.Hotkeys || {};
  const errors = settingsDraft.hotkeyErrors || {};
  $('hotkeyList').innerHTML = Object.entries(HOTKEY_NAMES).map(([key, name]) => `
    <div class="hotkey-row">
      <span class="name">${esc(name)}</span>
      <span class="hotkey-note">${errors[key] && hotkeys[key] === settingsDraft.savedHotkeys[key] ? esc(errors[key]) : ''}</span>
      <span class="hotkey-input ${errors[key] && hotkeys[key] === settingsDraft.savedHotkeys[key] ? 'conflict' : ''}" tabindex="0" data-hotkey-edit="${key}">${esc(displayHotkey(hotkeys[key]) || 'Keins')}</span>
    </div>`).join('');
}

const MODIFIER_KEYS = ['Control', 'Alt', 'Shift', 'Meta', 'AltGraph'];

function comboFromEvent(e) {
  if (MODIFIER_KEYS.includes(e.key)) return null;
  let key = e.key;
  if (/^Key[A-Z]$/.test(e.code)) key = e.code.slice(3);
  else if (/^Digit\d$/.test(e.code)) key = e.code.slice(5);
  else if (key.startsWith('Arrow')) key = key.slice(5);
  else if (key === ' ') key = 'Space';
  const mods = [];
  if (e.ctrlKey) mods.push('Ctrl');
  if (e.altKey) mods.push('Alt');
  if (e.shiftKey) mods.push('Shift');
  if (e.metaKey) mods.push('Win');
  // Plain letters would steal normal typing; require a modifier except for Print and F-keys.
  if (!mods.length && !(key === 'PrintScreen' || /^F\d{1,2}$/.test(key))) return null;
  return [...mods, key].join('+');
}

function setHotkey(el, combo) {
  settingsDraft.settings.Hotkeys[el.dataset.hotkeyEdit] = combo;
  el.textContent = displayHotkey(combo) || 'Keins';
  el.classList.remove('conflict', 'recording');
  el.previousElementSibling.textContent = '';
}

$('hotkeyList').addEventListener('focusin', (ev) => {
  const el = ev.target.closest('[data-hotkey-edit]');
  if (!el) return;
  el.classList.add('recording');
  el.dataset.before = el.textContent;
  el.textContent = 'Tasten drücken...';
  invoke('hotkeys_suspend', { on: true }).catch(() => {});
});

$('hotkeyList').addEventListener('focusout', (ev) => {
  const el = ev.target.closest('[data-hotkey-edit]');
  if (!el) return;
  if (el.classList.contains('recording')) {
    el.classList.remove('recording');
    el.textContent = el.dataset.before;
  }
  invoke('hotkeys_suspend', { on: false }).catch(() => {});
});

$('hotkeyList').addEventListener('keydown', (ev) => {
  const el = ev.target.closest('[data-hotkey-edit]');
  if (!el) return;
  ev.preventDefault();
  ev.stopPropagation();
  const plain = !ev.ctrlKey && !ev.altKey && !ev.shiftKey && !ev.metaKey;
  if (plain && (ev.key === 'Backspace' || ev.key === 'Delete')) { setHotkey(el, ''); el.blur(); return; }
  if (plain && (ev.key === 'Escape' || ev.key === 'Tab')) { el.blur(); return; }
  const combo = comboFromEvent(ev);
  if (combo) { setHotkey(el, combo); el.blur(); }
});

// Browsers only report the Print key on key-up.
$('hotkeyList').addEventListener('keyup', (ev) => {
  const el = ev.target.closest('[data-hotkey-edit]');
  if (!el || ev.key !== 'PrintScreen' || !el.classList.contains('recording')) return;
  ev.preventDefault();
  setHotkey(el, comboFromEvent(ev));
  el.blur();
});

$('btnPickCapture').onclick = async () => {
  const path = await invoke('pick_folder', { initial: settingsDraft.settings.CaptureFolder });
  if (path && settingsDraft) {
    settingsDraft.settings.CaptureFolder = path;
    renderSettings();
  }
};

$('setCaptureFormat').onchange = (ev) => { settingsDraft.settings.CaptureFormat = ev.target.value; };
$('setCaptureDelay').onchange = (ev) => { settingsDraft.settings.CaptureDelay = parseInt(ev.target.value); };
$('setCaptureClipboard').onchange = (ev) => { settingsDraft.settings.CaptureToClipboard = ev.target.checked; };
$('setCapturePreview').onchange = (ev) => { settingsDraft.settings.CapturePreview = ev.target.checked; };
const fxDraft = () => (settingsDraft.settings.Effects ||= { Shadow: false, ShadowStyle: 'br', Rounded: false, Border: false, Torn: false });
$('setFxShadow').onchange = (ev) => { fxDraft().Shadow = ev.target.checked; $('setFxShadowStyle').disabled = !ev.target.checked; };
$('setFxShadowStyle').onchange = (ev) => { fxDraft().ShadowStyle = ev.target.value; };
$('setFxRounded').onchange = (ev) => { fxDraft().Rounded = ev.target.checked; };
$('setFxBorder').onchange = (ev) => { fxDraft().Border = ev.target.checked; };
$('setFxTorn').onchange = (ev) => { fxDraft().Torn = ev.target.checked; };

// --- Settings dialog ---
async function openSettings({ addFolder = false } = {}) {
  if (!settingsModal.hidden) return;
  let res;
  try { res = await invoke('settings_get'); }
  catch (err) { flash(`Einstellungen konnten nicht geladen werden: ${err.message}`); return; }
  settingsDraft = {
    settings: res.settings,
    startWithWindows: res.startWithWindows,
    savedStart: res.startWithWindows,
    startLocked: !!res.startLocked,
    ocrLanguage: res.ocrLanguage,
    ocrLanguages: res.ocrLanguages || [],
    ocrError: res.ocrError,
    hotkeyErrors: res.hotkeyErrors || {},
    savedHotkeys: { ...(res.settings.Hotkeys || {}) },
    savedLanguage: res.settings.Language,
    packaged: !!res.packaged,
    version: res.version,
  };
  renderSettings();
  settingsModal.hidden = false;
  loadBackups();
  showUpdateState(false);
  if (addFolder) addFolderToDraft();
}

const BACKUP_KINDS = { auto: 'Automatisch', manual: 'Manuell', 'before-restore': 'Vor Wiederherstellung' };

// null leaves the autostart alone: it may have been switched in Windows while the dialog was open.
const changedStart = () => settingsDraft.startWithWindows === settingsDraft.savedStart ? null : settingsDraft.startWithWindows;

async function loadBackups() {
  const list = $('backupList');
  let res;
  try { res = await invoke('backup_list'); }
  catch (err) { list.innerHTML = `<div class="backup-row ocr-note ocr-error">${esc(err.message)}</div>`; return; }
  if (!settingsDraft) return;
  const backups = res.backups || [];
  if (!backups.length) {
    list.innerHTML = `<div class="backup-row"><span class="when ocr-note">Noch keine Backups${res.lastError ? ' – letzter Versuch fehlgeschlagen: ' + esc(res.lastError) : ''}</span></div>`;
    return;
  }
  const shown = backups.slice(0, 6);
  list.innerHTML = shown.map(b => `
    <div class="backup-row">
      <span class="when">${esc(formatDateFull(b.time))}</span>
      <span class="badge ${esc(b.kind)}">${esc(BACKUP_KINDS[b.kind] || b.kind)}</span>
      <span class="size">${esc(formatSize(b.size))}</span>
      <button class="detail-btn small" data-restore="${esc(b.name)}" data-time="${esc(b.time)}">Wiederherstellen</button>
    </div>`).join('') +
    (backups.length > shown.length ? `<div class="backup-more">+ ${backups.length - shown.length} ältere im Backup-Ordner</div>` : '');
}

$('backupList').addEventListener('click', async (ev) => {
  const btn = ev.target.closest('[data-restore]');
  if (!btn) return;
  const ok = confirm(`Backup vom ${formatDateFull(btn.dataset.time)} wiederherstellen?\n\n` +
    'Deine aktuellen Einstellungen und der OCR-Text werden durch das Backup ersetzt. Vorher wird automatisch eine Sicherheitskopie des aktuellen Stands angelegt.');
  if (!ok) return;
  btn.disabled = true;
  try {
    await invoke('backup_restore', { name: btn.dataset.restore });
    closeSettings();
    flash('Backup wiederhergestellt');
    setTimeout(pollState, 500);
  } catch (err) {
    btn.disabled = false;
    flash(`Wiederherstellen fehlgeschlagen: ${err.message}`);
  }
});

$('btnBackupNow').onclick = async () => {
  const btn = $('btnBackupNow');
  btn.disabled = true;
  btn.textContent = 'Wird gesichert...';
  try {
    await invoke('backup_now');
    await loadBackups();
  } catch (err) {
    flash(`Backup fehlgeschlagen: ${err.message}`);
  } finally {
    btn.disabled = false;
    btn.textContent = 'Jetzt sichern';
  }
};

$('btnBackupFolder').onclick = () => invoke('backup_open_folder').catch(err => flash(err.message));

$('btnPickBackup').onclick = async () => {
  const path = await invoke('pick_folder', { initial: settingsDraft.settings.BackupFolder });
  if (path && settingsDraft) {
    settingsDraft.settings.BackupFolder = path;
    renderSettings();
  }
};

$('setCleanupEnabled').onchange = (ev) => { settingsDraft.settings.CleanupEnabled = ev.target.checked; };
$('setCleanupDays').onchange = (ev) => { settingsDraft.settings.CleanupDays = parseInt(ev.target.value); };
$('btnPickCleanup').onclick = async () => {
  const path = await invoke('pick_folder', { initial: settingsDraft.settings.CleanupFolder });
  if (path && settingsDraft) {
    settingsDraft.settings.CleanupFolder = path;
    renderSettings();
  }
};

// Uses the values currently shown in the dialog, so they are saved first.
$('btnCleanupNow').onclick = async () => {
  const info = $('cleanupInfo');
  try {
    await invoke('settings_save', { Settings: settingsDraft.settings, StartWithWindows: changedStart() });
    settingsDraft.savedStart = settingsDraft.startWithWindows;
    const preview = await invoke('cleanup_preview');
    if (!preview.count) { info.textContent = 'Nichts zu archivieren.'; return; }
    const days = settingsDraft.settings.CleanupDays;
    if (!confirm(`${preview.count} Screenshots (${formatSize(preview.bytes)}) sind älter als ${days} Tage und keine Favoriten.\n\n` +
      `Sie werden nach „${settingsDraft.settings.CleanupFolder}“ verschoben (nicht gelöscht) und erscheinen danach nicht mehr in der Bibliothek.`)) return;
    info.textContent = 'Wird archiviert...';
    const res = await invoke('cleanup_run');
    info.textContent = `${res.moved} Screenshots archiviert.`;
    setTimeout(pollState, 800);
  } catch (err) {
    info.textContent = `Fehlgeschlagen: ${err.message}`;
  }
};

$('setBackupEnabled').onchange = (ev) => { settingsDraft.settings.BackupEnabled = ev.target.checked; };
$('setBackupKeep').onchange = (ev) => { settingsDraft.settings.BackupKeep = parseInt(ev.target.value); };

function closeSettings() {
  settingsModal.hidden = true;
  settingsDraft = null;
}

function renderSettings() {
  const s = settingsDraft.settings;
  $('setAutoOcr').checked = s.AutoOcr;
  const langs = settingsDraft.ocrLanguages;
  $('setOcrLanguage').innerHTML = (langs.length > 1 ? '<option value="auto">Automatisch</option>' : '') +
    langs.map(l => `<option value="${esc(l.tag)}">${esc(l.name)}</option>`).join('');
  $('setOcrLanguage').value = langs.some(l => l.tag === s.OcrLanguage) ? s.OcrLanguage : (langs.length > 1 ? 'auto' : (langs[0]?.tag || ''));
  // Screenbook can only offer the languages whose text recognition is installed in Windows.
  const hasLang = (prefix) => langs.some(l => l.tag.toLowerCase().startsWith(prefix));
  const missing = !hasLang('en') ? 'Englisch' : (!hasLang('de') ? 'Deutsch' : '');
  $('ocrLangHint').textContent = !langs.length ? ''
    : missing ? `Für ${missing} ist in Windows keine Texterkennung installiert. Nachrüsten: Windows-Einstellungen → Zeit und Sprache → Sprache und Region → Sprache hinzufügen, danach Screenbook neu starten.`
    : '„Automatisch“ erkennt je Bild, ob der Text deutsch oder englisch ist. Gilt für neu erkannte Bilder.';
  $('setOpenOnStart').checked = s.OpenWindowOnStart;
  $('setStartWithWindows').checked = settingsDraft.startWithWindows;
  $('swStartWithWindows').hidden = settingsDraft.startLocked;
  $('btnStartSettings').hidden = !settingsDraft.startLocked;
  $('startHint').textContent = !settingsDraft.startLocked ? 'Läuft im Infobereich der Taskleiste'
    : settingsDraft.startWithWindows ? 'Eingeschaltet. Lässt sich nur in den Windows-Einstellungen ändern.'
    : 'Ausgeschaltet. Lässt sich nur in den Windows-Einstellungen ändern.';
  $('setLanguage').value = s.Language === 'en' ? 'en' : 'de';
  $('setAutoUpdate').checked = s.AutoUpdateCheck;
  $('rowAutoUpdate').hidden = settingsDraft.packaged;
  $('btnUpdateCheck').hidden = settingsDraft.packaged;
  $('setCaptureFolder').textContent = s.CaptureFolder;
  $('setCaptureFolder').title = s.CaptureFolder;
  $('setCaptureFormat').value = s.CaptureFormat;
  const delay = $('setCaptureDelay');
  if (![...delay.options].some(o => +o.value === s.CaptureDelay)) delay.add(new Option(`${s.CaptureDelay} Sekunden`, s.CaptureDelay));
  delay.value = String(s.CaptureDelay);
  $('setCaptureClipboard').checked = s.CaptureToClipboard;
  $('setCapturePreview').checked = s.CapturePreview;
  const fx = s.Effects || {};
  $('setFxShadow').checked = !!fx.Shadow;
  $('setFxShadowStyle').value = fx.ShadowStyle === 'all' ? 'all' : 'br';
  $('setFxShadowStyle').disabled = !fx.Shadow;
  $('setFxRounded').checked = !!fx.Rounded;
  $('setFxBorder').checked = !!fx.Border;
  $('setFxTorn').checked = !!fx.Torn;
  renderHotkeys();
  $('setCleanupEnabled').checked = s.CleanupEnabled;
  const days = $('setCleanupDays');
  if (![...days.options].some(o => +o.value === s.CleanupDays)) days.add(new Option(`${s.CleanupDays} Tagen`, s.CleanupDays));
  days.value = String(s.CleanupDays);
  $('setCleanupFolder').textContent = s.CleanupFolder;
  $('setCleanupFolder').title = s.CleanupFolder;
  $('setBackupEnabled').checked = s.BackupEnabled;
  $('setBackupFolder').textContent = s.BackupFolder;
  $('setBackupFolder').title = s.BackupFolder;
  const keep = $('setBackupKeep');
  if (![...keep.options].some(o => +o.value === s.BackupKeep)) keep.add(new Option(`die letzten ${s.BackupKeep}`, s.BackupKeep));
  keep.value = String(s.BackupKeep);
  $('ocrLangInfo').textContent = settingsDraft.ocrError
    ? settingsDraft.ocrError
    : `Nutzt die Windows-Texterkennung${settingsDraft.ocrLanguage ? ' (' + settingsDraft.ocrLanguage + ')' : ''}. Läuft im Hintergrund.`;

  $('folderList').innerHTML = s.Folders.map((folder, i) => `
    <div class="source-row ${folder.Enabled ? '' : 'disabled'}">
      <span class="source-icon">&#x1F4C1;</span>
      <div class="source-main">
        <div class="source-name">${esc(folderName(folder.Path))}</div>
        <div class="source-path" title="${esc(folder.Path)}">${esc(folder.Path)}</div>
      </div>
      <label class="source-option" title="Unterordner einbeziehen">
        <span class="switch mini"><input type="checkbox" data-idx="${i}" data-field="Recursive" ${folder.Recursive ? 'checked' : ''} /><span></span></span>
        Unterordner
      </label>
      <label class="switch" title="Diesen Ordner anzeigen"><input type="checkbox" data-idx="${i}" data-field="Enabled" ${folder.Enabled ? 'checked' : ''} /><span></span></label>
      <button class="icon-btn danger" data-remove="${i}" title="Ordner entfernen">&#x2715;</button>
    </div>`).join('');
}

async function addFolderToDraft() {
  let path;
  try { path = await invoke('pick_folder', { initial: '' }); }
  catch (err) { flash(`Ordnerauswahl fehlgeschlagen: ${err.message}`); return; }
  if (!path || !settingsDraft) return;
  const folders = settingsDraft.settings.Folders;
  if (!folders.some(f => f.Path.toLowerCase() === path.toLowerCase())) {
    folders.push({ Id: '', Path: path, Recursive: true, Enabled: true });
  }
  renderSettings();
}

$('folderList').addEventListener('change', (ev) => {
  const input = ev.target;
  if (!input.dataset.field || !settingsDraft) return;
  settingsDraft.settings.Folders[+input.dataset.idx][input.dataset.field] = input.checked;
  renderSettings();
});

$('folderList').addEventListener('click', (ev) => {
  const btn = ev.target.closest('[data-remove]');
  if (!btn || !settingsDraft) return;
  settingsDraft.settings.Folders.splice(+btn.dataset.remove, 1);
  renderSettings();
});

$('setAutoOcr').onchange = (ev) => { settingsDraft.settings.AutoOcr = ev.target.checked; };
$('setOcrLanguage').onchange = (ev) => { settingsDraft.settings.OcrLanguage = ev.target.value; };
$('setOpenOnStart').onchange = (ev) => { settingsDraft.settings.OpenWindowOnStart = ev.target.checked; };
$('setStartWithWindows').onchange = (ev) => { settingsDraft.startWithWindows = ev.target.checked; };
$('btnStartSettings').onclick = () => invoke('open_startup_settings').then(closeSettings, err => flash(err.message));
$('setLanguage').onchange = (ev) => { settingsDraft.settings.Language = ev.target.value; };
$('setAutoUpdate').onchange = (ev) => { settingsDraft.settings.AutoUpdateCheck = ev.target.checked; };

// --- Updates ---
// Store installs are updated by the Store; everything else asks GitHub and installs after a confirmation.
async function showUpdateState(checkNow) {
  const info = $('updateInfo'), install = $('btnUpdateInstall'), page = $('btnUpdatePage'), check = $('btnUpdateCheck');
  const version = settingsDraft?.version || '';
  install.hidden = true;
  page.hidden = true;
  if (settingsDraft?.packaged) {
    info.textContent = `Installierte Version ${version}. Updates kommen über den Microsoft Store.`;
    return;
  }
  info.textContent = checkNow ? 'Suche nach Updates...' : `Installierte Version ${version}`;
  check.disabled = checkNow;
  try {
    const res = await invoke('update_check', { now: checkNow });
    if (!settingsDraft) return;
    if (res.error) info.textContent = `Prüfung fehlgeschlagen: ${res.error}`;
    else if (res.available) {
      info.textContent = `Version ${res.latest} ist verfügbar.`;
      install.hidden = !res.canInstall;
      page.hidden = res.canInstall;
      install.dataset.version = res.latest;
    } else if (checkNow) info.textContent = `Screenbook ist aktuell (Version ${res.current}).`;
  } catch (err) {
    info.textContent = `Prüfung fehlgeschlagen: ${err.message}`;
  } finally {
    check.disabled = false;
  }
}

$('btnUpdateCheck').onclick = () => showUpdateState(true);
$('btnUpdatePage').onclick = () => invoke('open_release_page').catch(err => flash(err.message));
$('btnUpdateInstall').onclick = async () => {
  const btn = $('btnUpdateInstall'), info = $('updateInfo');
  if (!confirm(`Version ${btn.dataset.version} jetzt installieren? Screenbook startet danach neu.`)) return;
  btn.disabled = true;
  info.textContent = 'Update wird heruntergeladen und installiert...';
  try {
    await invoke('update_install');
    info.textContent = 'Update installiert. Screenbook startet neu...';
  } catch (err) {
    info.textContent = `Update fehlgeschlagen: ${err.message}`;
    btn.disabled = false;
  }
};

$('btnAddFolder').onclick = () => addFolderToDraft();
$('btnSettingsClose').onclick = closeSettings;
$('btnSettingsCancel').onclick = closeSettings;
settingsModal.addEventListener('mousedown', (ev) => { if (ev.target === settingsModal) closeSettings(); });

$('btnSettingsSave').onclick = async () => {
  const btn = $('btnSettingsSave');
  btn.disabled = true;
  try {
    const languageChanged = settingsDraft.settings.Language !== settingsDraft.savedLanguage;
    await invoke('settings_save', { Settings: settingsDraft.settings, StartWithWindows: changedStart() });
    closeSettings();
    if (languageChanged) { location.reload(); return; }
    flash('Einstellungen gespeichert. Quellen werden neu eingelesen...');
    setTimeout(pollState, 800);
    loadCaptureInfo();
  } catch (err) {
    flash(`Speichern fehlgeschlagen: ${err.message}`);
  } finally {
    btn.disabled = false;
  }
};

// --- Keyboard ---
document.addEventListener('keydown', (e) => {
  if (isEditorOpen()) return;
  if (!guideModal.hidden) {
    if (e.key === 'Escape') guideModal.hidden = true;
    return;
  }
  if (!combineModal.hidden) {
    if (e.key === 'Escape') closeCombine();
    return;
  }
  if (!helpModal.hidden) {
    if (e.key === 'Escape') closeHelp();
    return;
  }
  if (e.key === 'F1') {
    e.preventDefault();
    openHelp();
    return;
  }
  if (!settingsModal.hidden) {
    if (e.key === 'Escape') closeSettings();
    return;
  }
  if (e.key === 'F5') { e.preventDefault(); $('btnRefresh').click(); return; }
  if (e.ctrlKey && e.key.toLowerCase() === 'f') { e.preventDefault(); searchInput.focus(); searchInput.select(); return; }
  if (e.target === searchInput) {
    if (e.key === 'Escape') { searchInput.value = ''; applyFilters(); searchInput.blur(); }
    return;
  }
  if (['SELECT', 'INPUT', 'TEXTAREA'].includes(e.target.tagName) || !filteredEntries.length) return;
  if (e.key === 'Delete' && selectedIds.size) { e.preventDefault(); deleteSelection(); return; }
  if (e.ctrlKey && e.key.toLowerCase() === 'a') {
    e.preventDefault();
    selectedIds = new Set(filteredEntries.map(x => x.id));
    showSelection();
    return;
  }

  const idx = filteredEntries.findIndex(x => x.id === selectedId);
  const cols = viewMode === 'list' ? 1 : Math.max(1, Math.floor((thumbGrid.clientWidth - 24 + 8) / (cardSize + 8)));
  const moves = { ArrowRight: 1, ArrowLeft: -1, ArrowDown: cols, ArrowUp: -cols };
  if (e.key in moves) {
    e.preventDefault();
    const next = idx < 0 ? 0 : Math.min(Math.max(idx + moves[e.key], 0), filteredEntries.length - 1);
    selectEntry(filteredEntries[next].id);
  } else if (e.key === 'Enter' && selectedId) {
    openEditor(selectedId);
  }
});

initEditor({
  invoke,
  token,
  findEntry,
  entries: () => allEntries,
  thumbUrl,
  flash,
  onSaved: () => pollState(),
  onClosed: (id) => {
    if (guideResume) {
      // Pick up the new rev so the dialog shows the edited thumbnail.
      pollState().finally(resumeGuide);
      return;
    }
    if (id && findEntry(id)) selectEntry(id);
  },
});

pollState();
loadCaptureInfo();
setInterval(pollState, 2000);
