// Інтерфейс власника: фінансовий звіт і завантаженість, тариф, експорт платежів.
let me, tab = 'report', days = 30, rep = null, rate = null;
const root = document.getElementById('root');
const TABS = [{ id: 'report', label: 'Звіти' }, { id: 'tariff', label: 'Тарифи' }];

const range = () => { const to = new Date(Date.now() + 86400000), from = new Date(Date.now() - days * 86400000); return `from=${from.toISOString()}&to=${to.toISOString()}`; };

async function load() {
  try {
    if (tab === 'report') rep = await api('/owner/report?' + range());
    else rate = (await api('/owner/tariff')).hourlyRate;
  } catch (e) { if (e.status !== 401) toast(e.message); }
}

function render() {
  root.innerHTML = shell(me, tab, TABS, tab === 'report' ? 'Звіт власника' : 'Тарифи паркінгу', '');
  document.getElementById('view').innerHTML = tab === 'report' ? vReport() : vTariff();
}

function vReport() {
  if (!rep) return '';
  const kp = (l, n) => `<div class="card center"><div class="total">${n}</div><div class="muted small">${l}</div></div>`;
  const max = Math.max(1, ...rep.daily.map(d => d.revenue));
  const bars = rep.daily.map(d => `<div style="display:flex;align-items:center;gap:8px;margin:4px 0"><span class="small muted" style="width:80px">${d.day}</span>
    <div style="background:var(--dark);height:16px;border-radius:4px;width:${Math.max(2, d.revenue / max * 100)}%"></div><b class="small">${money(d.revenue)}</b></div>`).join('');
  return `<div style="padding:20px"><div style="margin-bottom:12px;display:flex;gap:8px;align-items:center">
    ${[7, 30, 90].map(d => `<button class="btn ${d === days ? 'on' : ''}" data-days="${d}">${d} днів</button>`).join('')}
    <button class="btn" data-act="csv">Експорт платежів (CSV)</button>
    <span class="small muted">Сформовано ${hm(rep.generatedAt)} ${rep.fromCache ? '· з кешу (оновлюється кожні 30 с)' : '· свіжий розрахунок'}</span></div>
    <div style="display:grid;grid-template-columns:repeat(auto-fit,minmax(150px,1fr));gap:12px;margin-bottom:16px">
    ${kp('Дохід', money(rep.revenue))}${kp('Оплачених сесій', rep.paidSessions)}${kp('Невдалих платежів', rep.failedPayments)}
    ${kp('Середня тривалість', durText(rep.averageMinutes))}${kp('Завантаженість зараз', rep.occupancyPercent + '%')}${kp('Частка EV-сесій', rep.evSharePercent + '%')}${kp('Поточний тариф', money(rep.hourlyRate) + '/год')}</div>
    <div class="card"><h2>Дохід по днях</h2>${bars || '<p class="muted">За обраний період оплат немає.</p>'}</div></div>`;
}

function vTariff() {
  return `<div class="content one"><div class="card"><h2>Погодинний тариф</h2><p class="muted small">Новий тариф застосовується до нових паркувальних сесій. Діючі сесії рахуються за тарифом на момент старту.</p>
    <label>Тариф, ₴ / година<input id="rate" type="number" min="1" step="1" value="${rate ?? ''}" style="width:100%;padding:10px;border:1px solid var(--line);border-radius:8px;margin:6px 0"></label>
    <button class="btn primary block" data-act="save">Зберегти тариф</button></div></div>`;
}

const act = {
  logout: () => logout(),
  save: async () => {
    try { await api('/owner/tariff', { method: 'PUT', body: { hourlyRate: +document.getElementById('rate').value } }); toast('Тариф збережено'); await load(); render(); }
    catch (e) { toast(e.message); }
  },
  csv: async () => {
    try {
      const text = await api('/owner/payments.csv?' + range());
      const a = document.createElement('a'); a.href = URL.createObjectURL(new Blob(['\ufeff' + text], { type: 'text/csv' })); a.download = 'payments.csv'; a.click();
    } catch (e) { toast(e.message); }
  },
};

root.addEventListener('click', async e => {
  const nav = e.target.closest('[data-nav]'); if (nav) { tab = nav.dataset.nav; await load(); render(); return; }
  const d = e.target.closest('[data-days]'); if (d) { days = +d.dataset.days; await load(); render(); return; }
  const a = e.target.closest('[data-act]'); if (a && act[a.dataset.act]) act[a.dataset.act]();
});

(async () => {
  me = await requireRole('Owner'); if (!me) return;
  await load(); render();
  setInterval(async () => { if (tab === 'report') { await load(); render(); } }, 15000);
})();
