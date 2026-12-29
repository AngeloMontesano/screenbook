// What the window remembers between starts. Kept by the app (ui.json), not in localStorage: that belongs to
// the page's address, and the port in it changes with every start. Loaded before the modules that import this.
const token = new URLSearchParams(location.search).get('t') || '';

const call = (cmd, args, keepalive = false) => fetch(`/api/${cmd}`, {
  method: 'POST',
  headers: { 'Content-Type': 'application/json', 'X-Token': token },
  body: JSON.stringify(args),
  keepalive,
});

let values = {};
try {
  const res = await call('ui_get', {});
  if (res.ok) values = await res.json() || {};
} catch {}

let pending = {};
let timer = null;

function flush(keepalive = false) {
  clearTimeout(timer);
  timer = null;
  if (!Object.keys(pending).length) return;
  const changes = pending;
  pending = {};
  call('ui_set', changes, keepalive).catch(() => {});
}

// Closing the window must not lose the last change.
addEventListener('pagehide', () => flush(true));

export const prefs = {
  get: (key) => values[key] ?? null,
  set(key, value) {
    values[key] = pending[key] = String(value);
    clearTimeout(timer);
    timer = setTimeout(flush, 400);
  },
};
