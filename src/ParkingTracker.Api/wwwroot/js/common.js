// Спільні утиліти для всіх інтерфейсів (вхід, водій, адміністратор, власник).
const TOKEN_KEY = 'parkui_token';
const THEME_KEY = 'parkui_theme';
const HOME = { Driver: '/driver.html', Admin: '/admin.html', Owner: '/owner.html' };

function isDarkTheme() {
  const saved = localStorage.getItem(THEME_KEY);
  return saved ? saved === 'dark' : false;
}

function applyTheme(dark) {
  document.documentElement.classList.toggle('dark', dark);
  localStorage.setItem(THEME_KEY, dark ? 'dark' : 'light');
  document.querySelectorAll('[data-theme-label]').forEach(el => {
    el.textContent = dark ? '🌙 Темна' : '☀️ Світла';
  });
}

function toggleTheme() {
  applyTheme(!document.documentElement.classList.contains('dark'));
}

function themeToggleHtml() {
  const dark = document.documentElement.classList.contains('dark');
  return `<button type="button" class="theme-toggle" data-theme-toggle aria-label="Перемкнути тему">
    <span data-theme-label>${dark ? '🌙 Темна' : '☀️ Світла'}</span>
    <span class="theme-switch" aria-hidden="true"><i></i></span>
  </button>`;
}

// Застосовуємо збережену тему одразу під час завантаження скрипта і слухаємо кліки глобально.
applyTheme(isDarkTheme());
document.addEventListener('click', e => {
  if (e.target.closest('[data-theme-toggle]')) {
    toggleTheme();
  }
});

const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const money = n => Number(n).toFixed(2).replace('.', ',') + ' ₴';
const hm = d => new Date(d).toLocaleTimeString('uk-UA', { hour: '2-digit', minute: '2-digit' });
const dt = d => new Date(d).toLocaleString('uk-UA', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' });
const mmss = s => String(Math.floor(s / 60)).padStart(2, '0') + ':' + String(Math.floor(s % 60)).padStart(2, '0');
const hhmmss = s => [Math.floor(s / 3600), Math.floor(s % 3600 / 60), Math.floor(s % 60)].map(x => String(x).padStart(2, '0')).join(':');
const durText = m => (m >= 60 ? Math.floor(m / 60) + ' год ' : '') + (m % 60) + ' хв';

class ApiError extends Error { constructor(msg, status, body) { super(msg); this.status = status; this.body = body; } }

async function api(path, { method = 'GET', body } = {}) {
  const headers = { 'Content-Type': 'application/json' };
  const t = localStorage.getItem(TOKEN_KEY);
  if (t) headers.Authorization = 'Bearer ' + t;
  const res = await fetch('/api' + path, { method, headers, body: body ? JSON.stringify(body) : undefined });
  const type = res.headers.get('content-type') || '';
  const data = res.status === 204 ? null : type.includes('json') ? await res.json() : await res.text();
  if (res.status === 401 && !path.startsWith('/auth/login')) { logout(true); }
  if (!res.ok) throw new ApiError((data && data.error) || (data && data.Error) || 'Помилка ' + res.status, res.status, data);
  return data;
}

function logout(skipCall) {
  if (!skipCall) api('/auth/logout', { method: 'POST' }).catch(() => { });
  localStorage.removeItem(TOKEN_KEY);
  location.href = '/index.html';
}

// Перевіряє токен і роль; при невідповідності перенаправляє.
async function requireRole(role) {
  if (!localStorage.getItem(TOKEN_KEY)) { location.href = '/index.html'; return null; }
  const me = await api('/auth/me');
  if (me.role !== role) { location.href = HOME[me.role]; return null; }
  return me;
}

function toast(msg) {
  const el = document.createElement('div');
  el.className = 'toast'; el.textContent = msg; document.body.appendChild(el);
  setTimeout(() => el.remove(), 3000);
}

function shell(me, active, tabs, title, right = '') {
  return `<div class="app"><aside class="side">
    <div class="brand"><div class="logo">P</div><div><b>PARKUI</b><small>Smart Parking</small></div></div>
    ${tabs.map(t => `<button class="nav ${t.id === active ? 'active' : ''}" data-nav="${t.id}">${esc(t.label)}</button>`).join('')}
    <div class="spacer"></div><div class="user">${esc(me.fullName)}<br>${esc(me.role)}</div>
    <button class="nav" data-act="logout">Вийти</button></aside>
    <main class="main"><div class="top"><h1>${esc(title)}</h1><div class="right">${right}${themeToggleHtml()}</div></div><div id="view"></div></main></div>`;
}
