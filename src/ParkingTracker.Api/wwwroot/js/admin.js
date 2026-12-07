// Інтерфейс адміністратора: огляд і керування місцями, броні/сесії, симулятори інтеграцій, журнали.
let me, tab = 'overview', data = {}, busy = false, lastScan = null;
const root = document.getElementById('root');
const STATUS = { Free: 'Вільне', Reserved: 'Заброньоване', Occupied: 'Зайнято', Maintenance: 'Обслуговування' };
const SSTATE = { Active: 'Активна', PendingPayment: 'Очікує оплати', Paid: 'Оплачена' };
const BSTATE = { Active: 'Активна', Expired: 'Прострочена', Cancelled: 'Скасована', Used: 'Використана' };
const TABS = [{ id: 'overview', label: 'Огляд і місця' }, { id: 'sessions', label: 'Броні та сесії' }, { id: 'sim', label: 'Симулятори' }, { id: 'logs', label: 'Журнали' }];
const TITLES = { overview: 'Огляд паркінгу', sessions: 'Броні та сесії', sim: 'Панель симуляторів (демо)', logs: 'Журнали подій' };

async function load() {
  try {
    if (tab === 'overview') [data.dash, data.spots] = await Promise.all([api('/admin/dashboard'), api('/spots')]);
    if (tab === 'sessions') [data.bookings, data.sessions] = await Promise.all([api('/admin/bookings'), api('/admin/sessions')]);
    if (tab === 'sim') data.sim = await api('/sim');
    if (tab === 'logs') [data.notes, data.events] = await Promise.all([api('/admin/notifications'), api('/admin/events')]);
  } catch (e) { if (e.status !== 401) toast(e.message); }
}

function render() {
  root.innerHTML = shell(me, tab, TABS, TITLES[tab], `<button class="btn" data-act="reload">Оновити</button>`);
  const v = document.getElementById('view');
  v.innerHTML = { overview: vOverview, sessions: vSessions, sim: vSim, logs: vLogs }[tab]();
}

function vOverview() {
  const d = data.dash, kp = (l, n) => `<div class="card center"><div class="total">${n}</div><div class="muted small">${l}</div></div>`;
  if (!d) return '';
  const rows = data.spots.map(s => `<tr><td><b>${s.number}</b></td><td>${s.type}</td><td>${s.level}</td><td><span class="badge ${s.status === 'Free' ? 'free' : s.status === 'Maintenance' ? 'bad' : 'busy'}">${STATUS[s.status]}</span></td>
    <td>${s.status === 'Maintenance' ? `<button class="btn" data-maint="${s.number}" data-on="false">Завершити обслуговування</button>`
      : s.status === 'Free' ? `<button class="btn" data-maint="${s.number}" data-on="true">На обслуговування</button>` : ''}
      ${s.status === 'Free' ? `<button class="btn" data-sensor="${s.number}" data-occ="true">Датчик: авто є</button>` : ''}
      ${s.status === 'Occupied' ? `<button class="btn" data-sensor="${s.number}" data-occ="false">Датчик: авто поїхало</button>` : ''}</td></tr>`).join('');
  return `<div style="padding:20px"><div style="display:grid;grid-template-columns:repeat(auto-fit,minmax(130px,1fr));gap:12px;margin-bottom:16px">
    ${kp('Усього місць', d.total)}${kp('Вільних', d.free)}${kp('Заброньованих', d.reserved)}${kp('Зайнятих', d.occupied)}${kp('Обслуговування', d.maintenance)}${kp('Сесій активних', d.activeSessions)}${kp('Очікують оплати', d.pendingPayments)}</div>
    <div class="card"><h2>Паркомісця</h2><table><tr><th>Місце</th><th>Тип</th><th>Рівень</th><th>Статус</th><th>Дії</th></tr>${rows}</table></div></div>`;
}

function vSessions() {
  const b = data.bookings?.map(x => `<tr><td>${x.bookingId}</td><td>${x.spotNumber}</td><td>${dt(x.createdAt)}</td><td>${hm(x.expiresAt)}</td><td>${BSTATE[x.state]}</td></tr>`).join('') || '';
  const s = data.sessions?.map(x => `<tr><td>${x.id}</td><td>${x.spotNumber}</td><td>${dt(x.startedAt)}</td><td>${x.endedAt ? hm(x.endedAt) : '—'}</td><td>${SSTATE[x.state]}</td><td>${x.minutes ? durText(x.minutes) : '—'}</td><td>${x.amount ? money(x.amount) : '—'}</td></tr>`).join('') || '';
  return `<div class="content" style="grid-template-columns:1fr"><div class="card"><h2>Бронювання (7 днів)</h2><table><tr><th>№</th><th>Місце</th><th>Створено</th><th>Діє до</th><th>Стан</th></tr>${b || '<tr><td colspan=5 class="muted">Немає</td></tr>'}</table></div>
    <div class="card"><h2>Паркувальні сесії</h2><table><tr><th>№</th><th>Місце</th><th>Старт</th><th>Кінець</th><th>Стан</th><th>Тривалість</th><th>Сума</th></tr>${s || '<tr><td colspan=7 class="muted">Немає</td></tr>'}</table></div></div>`;
}

function vSim() {
  const m = data.sim; if (!m) return '';
  const tgl = (act, on, onT, offT) => `<button class="btn ${on ? 'on' : ''}" data-act="${act}">${on ? onT : offT}</button>`;
  return `<div class="content" style="grid-template-columns:repeat(auto-fit,minmax(320px,1fr))">
    <div class="card"><h2>Платіжний шлюз</h2><p class="muted small">Режим відповіді симулятора Google Pay / Apple Pay.</p>
      ${tgl('pay-mode', m.paymentMode === 'decline', 'Відхиляє всі платежі (натисніть, щоб відновити)', 'Схвалює платежі (натисніть, щоб відхиляти)')}</div>
    <div class="card"><h2>Шлагбаум</h2><p class="muted small">Несправність блокує в'їзд за QR.</p>
      ${tgl('barrier', m.barrierFault, 'Несправний (натисніть, щоб відновити)', 'Справний (натисніть, щоб зламати)')}</div>
    <div class="card"><h2>Сповіщення (Gmail)</h2><p class="muted small">Недоставлені листи позначаються у журналі.</p>
      ${tgl('notifier', m.notifierFault, 'Недоступний (натисніть, щоб відновити)', 'Працює (натисніть, щоб вимкнути)')}</div>
    <div class="card"><h2>Годинник системи</h2><p class="muted small">Зараз: <b>${dt(m.now)}</b> (зсув ${Math.round(m.offsetMinutes)} хв)</p>
      <button class="btn" data-adv="1">+1 хв</button> <button class="btn" data-adv="5">+5 хв</button> <button class="btn" data-adv="16">+16 хв</button> <button class="btn" data-adv="30">+30 хв</button> <button class="btn" data-adv="90">+90 хв</button>
      <button class="btn" data-act="clock-reset">Скинути</button><p class="muted small">+16 хв знімає прострочені броні; +90 хв — для сесії 1:30.</p></div>
    <div class="card"><h2>Сканер QR на в'їзді</h2><p class="muted small">Вставте QR-рядок із екрана водія.</p>
      <input id="qr" style="width:100%;padding:8px;border:1px solid var(--line);border-radius:8px" placeholder="PARKUI:..."><button class="btn primary block" data-act="scan">Сканувати</button>
      ${lastScan ? `<p class="small">${esc(lastScan)}</p>` : ''}<button class="btn block" data-act="release">Зняти прострочені броні зараз</button></div></div>`;
}

function vLogs() {
  const n = (data.notes || []).map(x => `<tr><td>${dt(x.createdAt)}</td><td>${esc(x.recipient)}</td><td>${esc(x.subject)}</td><td>${x.delivered ? '✓' : '<span class="badge bad">не доставлено</span>'}</td></tr>`).join('');
  const e = (data.events || []).map(x => `<tr><td>${dt(x.at)}</td><td><span class="badge">${esc(x.source)}</span></td><td>${esc(x.message)}</td></tr>`).join('');
  return `<div class="content" style="grid-template-columns:1fr"><div class="card"><h2>Інтеграційні події (датчики, шлагбаум, платежі)</h2><table><tr><th>Час</th><th>Джерело</th><th>Подія</th></tr>${e || '<tr><td colspan=3 class="muted">Немає</td></tr>'}</table></div>
    <div class="card"><h2>Надіслані сповіщення</h2><table><tr><th>Час</th><th>Кому</th><th>Тема</th><th>Доставлено</th></tr>${n || '<tr><td colspan=4 class="muted">Немає</td></tr>'}</table></div></div>`;
}

async function call(fn, msg) {
  try { const r = await fn(); if (msg) toast(msg); return r; } catch (e) { toast(e.message); }
}
const post = (p, b) => api(p, { method: 'POST', body: b });
const act = {
  logout: () => logout(),
  reload: async () => { await load(); render(); },
  'pay-mode': async () => { await call(() => post('/sim/payment', { mode: data.sim.paymentMode === 'decline' ? 'approve' : 'decline' })); await load(); render(); },
  barrier: async () => { await call(() => post('/sim/barrier', { fault: !data.sim.barrierFault })); await load(); render(); },
  notifier: async () => { await call(() => post('/sim/notifier', { fault: !data.sim.notifierFault })); await load(); render(); },
  'clock-reset': async () => { await call(() => post('/sim/clock', { reset: true }), 'Годинник скинуто'); await load(); render(); },
  release: async () => { const r = await call(() => post('/admin/release-expired')); if (r) toast('Знято броней: ' + r.released); },
  scan: async () => {
    const q = document.getElementById('qr').value.trim();
    const r = await call(() => post('/admin/scan-qr', { qr: q }));
    lastScan = r ? `Шлагбаум відкрито, сесію №${r.id} розпочато (місце ${r.spotNumber}).` : 'Помилка: QR недійсний або шлагбаум несправний.'; render();
  },
};

root.addEventListener('click', async e => {
  const nav = e.target.closest('[data-nav]'); if (nav) { tab = nav.dataset.nav; await load(); render(); return; }
  const m = e.target.closest('[data-maint]');
  if (m) { await call(() => post(`/admin/spots/${m.dataset.maint}/maintenance`, { enable: m.dataset.on === 'true' }), 'Статус місця змінено'); await load(); render(); return; }
  const s = e.target.closest('[data-sensor]');
  if (s) { await call(() => post('/sim/sensor', { spot: s.dataset.sensor, occupied: s.dataset.occ === 'true' }), 'Датчик оновлено'); await load(); render(); return; }
  const a = e.target.closest('[data-adv]');
  if (a) { await call(() => post('/sim/clock', { advanceMinutes: +a.dataset.adv }), `Час зсунуто на ${a.dataset.adv} хв`); await load(); render(); return; }
  const b = e.target.closest('[data-act]'); if (b && act[b.dataset.act]) act[b.dataset.act]();
});

(async () => {
  me = await requireRole('Admin'); if (!me) return;
  await load(); render();
  setInterval(async () => { if (tab === 'overview' || tab === 'logs') { await load(); render(); } }, 4000);
})();
