// Застосунок водія: карта паркування → бронювання → паркування → оплата → чек.
let me, st = { kind: 'none' }, fetchedAt = Date.now(), parking, spots = [], ev = false;
let simFail = false, tab = 'map', selected = null, flow = null, unavailable = null, route = null, dismissedExpired = 0, busy = false, updated = Date.now();

const STATUS = { Free: 'Вільне', Reserved: 'Заброньоване', Occupied: 'Зайнято', Maintenance: 'Обслуговування' };
const METHOD = { GooglePay: 'Google Pay', ApplePay: 'Apple Pay' };
const root = document.getElementById('root');

async function init() {
  me = await requireRole('Driver'); if (!me) return;
  await refresh(); render();
  setInterval(async () => { if (flow?.step !== 'bio' && !busy) { await refresh(); render(); } }, 3000);
  setInterval(tick, 250);
}

async function refresh() {
  try {
    [st, parking, spots] = await Promise.all([api('/driver/state'), api('/parking'), api('/spots')]);
    fetchedAt = Date.now(); updated = fetchedAt; anchor();
  } catch (e) { if (e.status !== 401) toast(e.message); }
}

// Таймери рахуються від стабільних якорів (час закінчення / старту), а не від кожної відповіді сервера.
// Якір оновлюється лише при розбіжності > 2 с (наприклад, після прискорення годинника в демо) — це прибирає «стрибки».
let expiring = false, expiryAt = 0, startAt = 0, anchorKey = '';
function anchor() {
  const b = st.booking, s = st.session;
  if (b) { const n = fetchedAt + b.remainingSeconds * 1000, k = 'b' + b.id; if (k !== anchorKey || Math.abs(n - expiryAt) > 2000) expiryAt = n; anchorKey = k; }
  if (s) { const n = fetchedAt - s.elapsedSeconds * 1000, k = 's' + s.id; if (k !== anchorKey || Math.abs(n - startAt) > 2000) startAt = n; anchorKey = k; }
}
const remaining = () => Math.max(0, Math.ceil((expiryAt - Date.now()) / 1000));
const elapsed = () => Math.max(0, Math.floor((Date.now() - startAt) / 1000));

function tick() {
  const t = document.getElementById('t-rem');
  if (t) { const r = remaining(); t.textContent = mmss(r); if (r <= 0 && !busy && !expiring) { expiring = true; refresh().then(render).finally(() => setTimeout(() => expiring = false, 1500)); } }
  const e = document.getElementById('t-el');
  if (e) e.textContent = hhmmss(elapsed());
}

function render() {
  const titles = { map: 'Карта паркування', my: 'Моє паркування' };
  const right = tab === 'map' ? `<button class="btn ${ev ? 'on' : ''}" data-act="ev">${ev ? '✓ ' : ''}Зарядка для EV</button><span>Оновлено щойно</span>` : '';
  root.innerHTML = shell(me, tab, [{ id: 'map', label: 'Карта паркування' }, { id: 'my', label: 'Моє паркування' }], titles[tab], right);
  document.getElementById('view').innerHTML = unavailable ? vUnavailable() : tab === 'map' ? (selected ? vDetails() : vMap()) : vMy();
  if (tab === 'my' && st.kind === 'booking' && !route) loadRoute();
}

// ---------- Карта ----------
function spotCell(s) {
  const free = s.status === 'Free';
  const label = free ? '✓ Вільне' : STATUS[s.status];
  const evTag = s.type === 'Ev' ? ' EV' : '';
  return `<div class="spot ${s.status} ${selected?.number === s.number ? 'sel' : ''}" ${free ? `data-spot="${s.number}"` : ''} title="${esc(s.type)}">
    <small>${s.number}${evTag}</small><div>🚗</div><b>${label}</b></div>`;
}

function vMap() {
  const list = ev ? spots.filter(s => s.type === 'Ev') : spots;
  const free = list.filter(s => s.status === 'Free').length;
  const levels = [...new Set(list.map(s => s.level))];
  const body = levels.map(l => `<p class="muted small">${ev ? 'EV-місця · ' : ''}рівень ${l} · ${list.filter(s => s.level === l && s.status === 'Free').length} вільних</p>
    <div class="grid">${list.filter(s => s.level === l).map(spotCell).join('')}</div><div class="lane"><span>Вʼїзд →</span><span>→ → →</span><span>Виїзд</span></div>`).join('');
  const legend = '<div class="legend"><span><i style="background:var(--free)"></i>Вільне</span><span><i style="background:var(--busy)"></i>Зайняте / бронь</span><span><i style="background:var(--maint)"></i>Обслуговування</span></div>';
  let panel;
  if (free === 0) {
    panel = `<div class="card"><h2>${ev ? 'Вільних місць із зарядкою немає' : 'Паркінг повністю заповнений'}</h2>
      <p class="muted">${ev ? `Усі ${list.length} EV-місць зайняті. Поверніться на карту — змініть фільтр або оновіть пошук.` : 'Зараз усі місця зайняті. Повторіть пошук, щоб перевірити доступність.'}</p>
      <div class="row"><span>Вільних місць</span><b>0 з ${list.length}</b></div>
      <button class="btn primary block" data-act="${ev ? 'ev' : 'reload'}">${ev ? 'Змінити фільтр' : 'Повторити пошук'}</button>
      ${ev ? '<button class="btn block" data-act="ev">Перейти на карту</button>' : ''}</div>`;
  } else if (ev) {
    const e = parking;
    panel = `<div class="card"><h2>Місця із зарядкою</h2><p class="muted small">Показано лише EV-місця. Тип зарядки: Type 2 · 22 кВт</p>
      <div class="row"><span>EV-місць усього</span><b>${e.evTotal}</b></div><div class="row"><span>Вільних зараз</span><b>${e.evFree}</b></div>
      <div class="hint"><b>Оберіть місце</b>Натисніть вільне місце на карті, щоб побачити деталі та забронювати.</div></div>`;
  } else {
    panel = `<div class="card"><h2>Паркінг «${esc(parking.name)}»</h2><p class="muted small">${esc(parking.address)} · ${esc(parking.hours)}</p>
      <div class="row"><span>Усього місць</span><b>${parking.total}</b></div><div class="row"><span>Вільних зараз</span><b>${parking.free}</b></div>
      <div class="row"><span>Тариф</span><b>${money(parking.hourlyRate)} / год</b></div>
      <div class="hint"><b>Як забронювати?</b>1. Оберіть вільне місце на схемі.<br>2. Натисніть «Забронювати» — місце закріпиться на 15 хв.<br>3. Дістаньтесь до паркінгу й відкрийте шлагбаум за QR.</div></div>`;
  }
  return `<div class="content"><div class="card">${body}${legend}</div>${panel}</div>`;
}

// ---------- Деталі місця та бронювання ----------
function vDetails() {
  const s = selected, isEv = s.type === 'Ev';
  return `<div class="content"><div class="card"><button class="btn" data-act="back">‹ Назад до карти</button><br><br>
    <div class="grid" style="grid-template-columns:repeat(3,1fr)">${spots.filter(x => x.level === s.level && (isEv ? x.type === 'Ev' : true)).slice(0, 3).map(spotCell).join('')}</div>
    <div class="lane"><span>Вʼїзд →</span><span>→ →</span><span>Виїзд</span></div></div>
    <div class="card"><h2>Місце ${s.number} <span class="badge free">Вільне</span></h2><p class="muted small">Паркінг «${esc(parking.name)}» · рівень ${s.level}</p>
    <div class="row"><span>Тип місця</span><b>${isEv ? 'Зарядка для EV' : esc(s.type)}</b></div>
    ${isEv ? `<div class="row"><span>Зарядні роз'єми</span><b>${esc(s.connector)} · ${s.powerKw} кВт</b></div>` : ''}
    <div class="row"><span>Тариф паркування</span><b>${money(s.hourlyRate)} / год</b></div>
    <div class="hint"><b>Бронювання на 15 хвилин</b>Місце буде закріплено за вами на 15 хвилин. Встигніть дістатися до завершення таймера.</div>
    <button class="btn primary block" data-act="book" ${busy ? 'disabled' : ''}>Забронювати</button></div></div>`;
}

function vUnavailable() {
  return `<div class="content one"><div class="card center"><div class="icon bad">!</div><h2>Місце вже недоступне</h2>
    <p>Поки ви переглядали деталі, місце зайняли. Бронювання не створено, кошти не списані.</p>
    <div class="hint"><b>Оберіть інше місце</b>${esc(unavailable)}</div>
    <button class="btn primary block" data-act="dismiss-unavail">Обрати інше місце</button></div></div>`;
}

// ---------- Моє паркування ----------
function vMy() {
  if (st.kind === 'booking') return vBooking();
  if (st.kind === 'session') return vSession();
  if (st.kind === 'pending_payment') {
    if (flow?.step === 'bio') return vBio();
    if (flow?.step === 'error') return vPayError();
    return vPay();
  }
  if (flow?.step === 'success') return vSuccess();
  if (st.lastBooking?.state === 'Expired' && st.lastBooking.id !== dismissedExpired) return vExpired();
  return `<div class="content one"><div class="card center"><h2>Немає активного паркування</h2><p class="muted">Оберіть вільне місце на карті, щоб забронювати.</p>
    <button class="btn primary block" data-act="to-map">Перейти до карти</button></div></div>`;
}

function vBooking() {
  const b = st.booking, sp = spots.find(s => s.number === b.spotNumber);
  return `<div class="content"><div class="card center"><span class="badge busy">Заброньовано</span><div class="timer" id="t-rem">${mmss(remaining())}</div>
    <h2>Заїдьте, щоб дістати QR</h2><div class="qr">${b.qrSvg}</div>
    <p class="small muted">QR-код для шлагбаума: ${esc(b.qr)}</p>
    <div class="hint" style="text-align:left"><b>Встигніть протягом 15 хвилин</b>Якщо не доїдете, бронювання знімається автоматично.</div>
    <button class="btn primary block" data-act="enter" ${busy ? 'disabled' : ''}>Я на місці — відкрити шлагбаум</button>
    <button class="btn block" data-act="cancel-booking">Скасувати бронювання</button></div>
    <div class="card"><h2>Місце ${esc(b.spotNumber)} <span class="badge busy">Заброньовано</span></h2><p class="muted small">Паркінг «${esc(parking.name)}» · рівень ${sp?.level ?? 1}</p>
    <div class="row"><span>Тип місця</span><b>${sp?.type === 'Ev' ? 'Зарядка для EV' : esc(sp?.type)}</b></div>
    ${sp?.type === 'Ev' ? `<div class="row"><span>Зарядні роз'єми</span><b>${esc(sp.connector)} · ${sp.powerKw} кВт</b></div>` : ''}
    <div class="row"><span>Тариф паркування</span><b>${money(parking.hourlyRate)} / год</b></div>
    <div class="row"><span>Маршрут (Google Maps)</span><b>${route ? `${route.distanceKm} км · ~${route.etaMinutes} хв` : '…'}</b></div>
    ${route ? `<a class="btn block" style="display:block;text-align:center;text-decoration:none" target="_blank" href="${esc(route.mapUrl)}">Прокласти маршрут</a>` : ''}</div></div>`;
}

async function loadRoute() {
  route = { distanceKm: '…', etaMinutes: '…', mapUrl: '#' };
  try { route = await api('/parking/route?lat=50.4501&lng=30.5234'); render(); } catch { }
}

function vSession() {
  const s = st.session;
  return `<div class="content"><div class="card center"><span class="badge free">Сесія активна</span>
    <p class="muted small">ТРИВАЛІСТЬ ПАРКУВАННЯ</p><div class="timer" id="t-el">${hhmmss(elapsed())}</div>
    <h2>Поточна сума: ${money(s.currentAmount)}</h2><p class="muted small">Тариф ${money(s.rate)} / год · місце ${esc(s.spotNumber)}</p>
    <button class="btn primary block" data-act="finish" ${busy ? 'disabled' : ''}>Завершити сесію</button></div>
    <div class="card"><h2>Місце ${esc(s.spotNumber)} <span class="badge free">Сесія активна</span></h2><p class="muted small">Паркінг «${esc(parking.name)}»</p>
    <div class="row"><span>Старт</span><b>${hm(s.startedAt)}</b></div><div class="row"><span>Тариф</span><b>${money(s.rate)} / год</b></div>
    <div class="hint"><b>Готові виїжджати?</b>Завершіть сесію, щоб перевірити суму й перейти до оплати через мобільний гаманець.</div></div></div>`;
}

function vPay() {
  const s = st.session;
  return `<div class="content"><div class="card"><h2>Підсумок паркування</h2><p class="muted small">Паркінг «${esc(parking.name)}» · місце ${esc(s.spotNumber)}</p>
    <div class="row"><span>Дата</span><b>${dt(s.startedAt)}</b></div><div class="row"><span>Період</span><b>${hm(s.startedAt)}–${hm(s.endedAt)}</b></div>
    <div class="row"><span>Тривалість</span><b>${durText(s.minutes)}</b></div><div class="row"><span>Тариф</span><b>${money(s.rate)} / год</b></div>
    <div class="sep"></div><div class="row"><span>До оплати</span><span class="total">${money(s.amount)}</span></div></div>
    <div class="card"><h2>Оберіть мобільний гаманець</h2><p class="muted small">Сесію завершено. Оберіть спосіб оплати.</p>
    <button class="btn block" data-pay="GooglePay">Google Pay</button><button class="btn primary block" data-pay="ApplePay">Apple Pay · Обрати</button>
    <label class="small muted" style="display:block;margin-top:12px"><input type="checkbox" id="simfail" ${simFail ? 'checked' : ''} onchange="simFail = this.checked"> Імітувати відмову оплати (демо)</label></div></div>`;
}

function vBio() {
  const s = st.session;
  return `<div class="content one"><div class="card center"><h2>${METHOD[flow.method]}</h2><p class="muted small">Паркінг «${esc(parking.name)}» · місце ${esc(s.spotNumber)}</p>
    <div class="total">${money(s.amount)}</div><div class="sep"></div><div class="spin"></div><h2>Підтвердіть біометрією</h2>
    <p class="muted small">Скористайтеся Face ID або Touch ID. Не закривайте сторінку до завершення перевірки.</p>
    <button class="btn block" data-act="cancel-bio">Скасувати та повернутися</button></div></div>`;
}

function vPayError() {
  const s = st.session;
  return `<div class="content one"><div class="card center"><div class="icon bad">!</div><h2>Оплата не пройшла</h2>
    <p>${esc(flow.error)} Спробуйте ще раз або оберіть інший гаманець.</p>
    <div class="card" style="text-align:left"><b>Сесія очікує оплати</b><p class="muted small">Паркінг «${esc(parking.name)}» · місце ${esc(s.spotNumber)}</p><div class="row"><span>До оплати</span><b>${money(s.amount)}</b></div></div>
    <div class="hint"><b>Чек не сформований</b>Електронний чек зʼявиться лише після успішної оплати.</div>
    <button class="btn primary block" data-act="retry">Повторити оплату</button><button class="btn block" data-act="change-method">Змінити спосіб оплати</button></div></div>`;
}

function vSuccess() {
  const r = flow.receipt;
  return `<div class="content"><div class="card center"><div class="icon ok">✓</div><h2>Оплата успішна</h2><p class="muted small">Шлагбаум на виїзді відкрито. Електронний чек доступний для перегляду.</p>
    <span class="badge free">Сесію завершено · Оплачено</span><p class="small muted">Нараховано балів лояльності: ${r.pointsEarned}</p>
    <button class="btn primary block" data-act="done">Повернутися на карту</button></div>
    <div class="card"><h2>Електронний чек</h2><p class="muted small">Паркінг «${esc(r.parking)}» · місце ${esc(r.spotNumber)}</p>
    <div class="row"><span>Дата</span><b>${dt(r.date)}</b></div><div class="row"><span>Період</span><b>${hm(r.startedAt)}–${hm(r.endedAt)}</b></div>
    <div class="row"><span>Тривалість</span><b>${durText(r.minutes)}</b></div><div class="row"><span>Тариф</span><b>${money(r.rate)} / год</b></div>
    <div class="sep"></div><div class="row"><span>Сплачено</span><span class="total">${money(r.amount)}</span></div>
    <div class="row"><span>Спосіб оплати</span><b>${METHOD[r.method]}</b></div><div class="row"><span>Транзакція</span><b>${esc(r.reference)}</b></div></div></div>`;
}

function vExpired() {
  const b = st.lastBooking;
  return `<div class="content one"><div class="card center"><span class="badge bad">Час вичерпано</span><div class="timer">00:00</div><h2>Бронювання знято автоматично</h2>
    <div class="card" style="text-align:left"><b>Місце ${esc(b.spotNumber)}</b> <span class="badge free">Вільне</span><p class="muted small">Паркінг «${esc(parking.name)}»</p></div>
    <div class="hint"><b>15 хвилин минуло</b>Ви не доїхали вчасно. Місце знову доступне іншим водіям. Штрафів немає.</div>
    <button class="btn primary block" data-act="expired-ok">Повернутися на карту</button></div></div>`;
}

// ---------- Дії ----------
const act = {
  logout: () => logout(),
  ev: () => { ev = !ev; selected = null; render(); },
  reload: async () => { await refresh(); render(); toast('Пошук оновлено'); },
  back: () => { selected = null; render(); },
  'to-map': () => { tab = 'map'; render(); },
  'dismiss-unavail': async () => { unavailable = null; selected = null; ev = true; tab = 'map'; await refresh(); render(); },
  'expired-ok': () => { dismissedExpired = st.lastBooking.id; tab = 'map'; render(); },
  done: () => { flow = null; tab = 'map'; render(); },
  book: async () => {
    busy = true; render();
    try { await api('/bookings', { method: 'POST', body: { spot: selected.number } }); selected = null; route = null; tab = 'my'; }
    catch (e) { if (e.status === 409) { unavailable = e.message; } else toast(e.message); }
    busy = false; await refresh(); render();
  },
  'cancel-booking': async () => { await run(() => api('/bookings/current', { method: 'DELETE' })); route = null; tab = 'map'; render(); },
  enter: () => run(() => api('/access/enter', { method: 'POST' }), 'Шлагбаум відкрито. Гарного паркування!'),
  finish: () => run(() => api('/sessions/finish', { method: 'POST' })),
  'cancel-bio': () => { flow = null; render(); },
  retry: () => { simFail = false; startPay(flow.method); },
  'change-method': () => { flow = null; render(); },
};

async function run(fn, okMsg) {
  busy = true; render();
  try { await fn(); if (okMsg) toast(okMsg); } catch (e) { toast(e.message); }
  busy = false; await refresh(); render();
}

async function startPay(method) {
  flow = { step: 'bio', method }; render();
  await new Promise(r => setTimeout(r, 2000));
  if (flow?.step !== 'bio') return; // користувач скасував
  try {
    const out = await api(`/sessions/${st.session.id}/pay`, { method: 'POST', body: { method, simulateFailure: simFail } });
    flow = { step: 'success', receipt: out.receipt };
  } catch (e) {
    flow = { step: 'error', method, error: e.body?.error || e.message };
  }
  await refresh(); render();
}

root.addEventListener('click', e => {
  const nav = e.target.closest('[data-nav]'); if (nav) { tab = nav.dataset.nav; selected = null; unavailable = null; if (tab === 'my' && st.kind === 'none' && flow?.step !== 'success') flow = null; render(); return; }
  const spot = e.target.closest('[data-spot]'); if (spot) { selected = spots.find(s => s.number === spot.dataset.spot); render(); return; }
  const pay = e.target.closest('[data-pay]'); if (pay) { startPay(pay.dataset.pay); return; }
  const a = e.target.closest('[data-act]'); if (a && act[a.dataset.act]) act[a.dataset.act]();
});

init();
