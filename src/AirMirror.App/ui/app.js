/* Air Mirror window. It draws whatever state the app sends and sends back button presses. It holds no state of its
   own about the network, the firewall or the connection: every screen comes from the app's real checks and events. */
(() => {
'use strict';
const $ = (s, r = document) => r.querySelector(s), $$ = (s, r = document) => [...r.querySelectorAll(s)];
const bridge = window.chrome && window.chrome.webview;
const send = (name, arg) => { if (bridge) bridge.postMessage(JSON.stringify({ name, arg: arg == null ? null : String(arg) })); };

let S = null;          // the last state the app sent
let shown = null;      // the screen currently on display

/* ---------- running / error screens ---------- */
const N = 6;
const prog = i => `<div class="prog" role="img" aria-label="Step ${i + 1} of ${N}">${Array.from({ length: N }, (_, k) => `<i class="${k < i ? 'done' : k === i ? 'now' : ''}"></i>`).join('')}</div>`;
const run = (id, i, o) => `<section class="screen" data-screen="${id}" aria-label="${o.title}"><div class="col"><div class="eyebrow">${o.eyebrow}</div><h1 tabindex="-1">${o.title}</h1><p class="lead" ${o.leadId ? `id="${o.leadId}"` : ''}>${o.body}</p>${o.extra || ''}<p class="fine" id="${id}-note" hidden style="margin-top:14px"></p>${prog(i)}</div>
  <div class="foot"><button class="btn quiet" data-cmd="stop" type="button">Stop</button><button class="btn" disabled><span class="pulse"></span>${o.busy}</button></div></section>`;
const err = (id, o) => `<section class="screen" data-screen="${id}" aria-label="${o.title}"><div class="col"><div class="eyebrow">Needs attention</div><h1 tabindex="-1">${o.title}</h1><p class="lead" id="${id}-body">${o.body}</p><div class="row" style="margin-top:34px">${o.actions}</div></div></section>`;

const RUN = {
  preparing: [0, { eyebrow: 'Working', title: 'Getting ready.', body: 'Checking your network, firewall and files.', busy: 'Preparing…' }],
  starting: [1, { eyebrow: 'Working', title: 'Starting the receiver.', body: 'Opening the ports your iPhone connects to.', busy: 'Starting…' }],
  waiting: [2, { eyebrow: 'Waiting for you', title: 'Waiting for your iPhone.', body: 'Open Control Center, tap Screen Mirroring, and choose “Air Mirror”.', busy: 'Waiting…' }],
  pin: [3, { eyebrow: 'Waiting for you', title: 'Enter this PIN on your iPhone.', body: 'Type the digits below into the box on the iPhone.', busy: 'Waiting for PIN…',
    extra: '<div class="pin" id="pin-digits" role="img" aria-label="PIN"></div><div class="fine">Random, shown only here, and good for one pairing.</div>' }],
  connecting: [4, { eyebrow: 'Working', title: 'Connecting to your iPhone.', body: 'Waiting for the first picture.', busy: 'Connecting…' }],
};

$('#running').outerHTML = Object.entries(RUN).map(([id, [i, o]]) => run(id, i, o)).join('') + `
<section class="screen" data-screen="mirroring" aria-label="Mirroring"><div class="col">
  <div class="eyebrow">Mirroring</div><h1 tabindex="-1">Connected.</h1>
  <p class="lead">Your iPhone’s screen is in its own window.</p>
  <dl class="kv" style="margin-top:26px;width:100%;max-width:340px"><dt>Frame rate</dt><dd id="m-fps">…</dd><dt>Control</dt><dd>View only</dd><dt>Sound</dt><dd>Not supported yet</dd></dl>
  <div class="row" style="margin-top:32px"><button class="btn primary" data-cmd="stop" type="button">Disconnect</button><button class="btn" data-cmd="showViewer" type="button">Show picture</button><button class="btn" data-cmd="fullscreen" type="button">Full screen</button></div>
  <div class="row" style="margin-top:8px"><button class="btn quiet" data-open="restore" type="button">Network changes</button></div>
</div></section>
<section class="screen" data-screen="lost" aria-label="Connection lost"><div class="col"><div class="eyebrow">Reconnecting</div><h1 tabindex="-1">Connection lost.</h1>
  <p class="lead">Air Mirror is still running and will be ready again as soon as the receiver has restarted its listener.</p>${prog(2)}</div>
  <div class="foot"><button class="btn quiet" data-cmd="stop" type="button">Stop</button><button class="btn" disabled><span class="pulse"></span>Recovering…</button></div></section>` +
  err('err-public', { title: 'This network is Public.', body: 'Windows blocks incoming connections on Public networks, so your iPhone can’t reach this PC. Windows sometimes switches a network back to Public after a restart.',
    actions: '<button class="btn primary" id="fix-public" type="button">Switch to Private…</button><button class="btn" data-cmd="skipPrivate" type="button">Try anyway</button><button class="btn quiet" data-cmd="stop" type="button">Stop</button>' }) +
  err('err-firewall', { title: 'The firewall isn’t set up for Air Mirror.', body: '…',
    actions: '<button class="btn primary" id="fix-fw" type="button">Add rule…</button><button class="btn" data-cmd="start" type="button">Check again</button><button class="btn quiet" data-cmd="stop" type="button">Stop</button>' }) +
  err('err-ports', { title: 'Another program is using Air Mirror’s ports.', body: '…',
    actions: '<button class="btn primary" data-cmd="start" type="button">Try again</button><button class="btn quiet" data-cmd="stop" type="button">Stop</button>' }) +
  err('err-missing', { title: 'A required part is missing.', body: '…',
    actions: '<button class="btn primary" data-cmd="saveDiagnostics" type="button">Save diagnostics…</button><button class="btn" data-cmd="start" type="button">Check again</button><button class="btn quiet" data-cmd="stop" type="button">Stop</button>' }) +
  err('err-network', { title: 'No network connection.', body: 'Air Mirror needs your PC to be on the same Wi-Fi or Ethernet network as your iPhone. Connect, then try again.',
    actions: '<button class="btn primary" data-cmd="start" type="button">Try again</button><button class="btn quiet" data-cmd="stop" type="button">Stop</button>' }) +
  err('err-domain', { title: 'This network is managed by your organization.', body: 'Air Mirror doesn’t change managed networks or their firewall policy. Use a home network, or ask your administrator.',
    actions: '<button class="btn primary" data-cmd="start" type="button">Try again</button><button class="btn quiet" data-cmd="stop" type="button">Stop</button>' }) +
  err('err-stream', { title: 'Air Mirror couldn’t read your iPhone’s video.', body: 'Pairing worked, but no readable picture arrived. This can happen if your iOS version sends video this release doesn’t handle yet. Nothing was changed on your iPhone or PC.',
    actions: '<button class="btn primary" data-cmd="start" type="button">Try again</button><button class="btn" data-cmd="saveDiagnostics" type="button">Save diagnostics…</button><button class="btn quiet" data-cmd="stop" type="button">Stop</button>' }) +
  err('err-receiver', { title: 'The receiver stopped unexpectedly.', body: 'Air Mirror’s receiver program ended. Nothing was changed on your iPhone or PC.',
    actions: '<button class="btn primary" data-cmd="start" type="button">Try again</button><button class="btn" data-cmd="saveDiagnostics" type="button">Save diagnostics…</button><button class="btn quiet" data-cmd="stop" type="button">Stop</button>' });

/* ---------- screens ---------- */
const live = $('#live');
function show(id) {
  $$('.screen').forEach(s => { const on = s.dataset.screen === id; s.classList.toggle('active', on); s.inert = !on; s.setAttribute('aria-hidden', String(!on)); });
  const h = $('.screen.active h1');
  if (h) h.focus({ preventScroll: true });
  const t = h ? h.textContent : id;
  live.textContent = t;
  shown = id;
}

/* ---------- rendering ---------- */
const CAT = { public: 'Public', private: 'Private', domain: 'Managed', unknown: 'Unknown' };

function render(st) {
  S = st;
  const busy = !!st.busy;
  if (st.screen !== shown) show(st.screen);

  // landing
  const primary = $('#land-primary');
  primary.textContent = st.onboarded ? 'Start' : 'Get Started';
  primary.dataset.cmd = st.onboarded ? 'start' : 'getStarted';
  $('#land-setup').hidden = !st.onboarded;

  // step 1
  const cat = st.network.category;
  $('#net-name').textContent = st.network.found ? st.network.name : 'No network connection found';
  $('#nettxt').textContent = st.network.found ? (CAT[cat] || cat) : 'Offline';
  $('#netchip').className = 'chip ' + (cat === 'private' ? 'ok' : 'warn');
  $('#netopts').hidden = cat === 'private';
  $('#netdone').hidden = cat !== 'private';
  $('#hint-net').hidden = cat === 'private' || !st.network.found;
  $('#btn-private').disabled = busy || !st.network.found || cat === 'domain';
  $('#go-fw').disabled = busy || !(cat === 'private');

  // step 2
  $('#fwact').hidden = st.firewall !== 'none';
  $('#fwdone').hidden = st.firewall !== 'allowed';
  $('#fwblocked').hidden = st.firewall !== 'blocked';
  $('#fwblockedtxt').hidden = st.firewall !== 'blocked';
  $('#fw-recheck').hidden = st.firewall !== 'blocked';
  $('#btn-rule').disabled = busy;
  $('#go-phone').disabled = busy || st.firewall !== 'allowed';

  // step 4
  $('#checks').innerHTML = st.checks.map(c => `<li><span class="s ${c.ok ? '' : 'bad'}"><svg viewBox="0 0 24 24">${c.ok ? '<path d="M5 12.5l4.5 4.5L19 7.5"/>' : '<path d="M6 6l12 12M18 6L6 18"/>'}</svg></span><div>${esc(c.title)}<small>${esc(c.detail)}</small></div></li>`).join('');
  $('#finish').disabled = busy || !st.checksOk;

  // running screens
  $$('[id$="-note"]').forEach(n => { const on = n.closest('.screen').dataset.screen === st.screen && !!st.note; n.hidden = !on; if (on) n.textContent = st.note; });
  const digits = $('#pin-digits');
  if (digits) {
    digits.setAttribute('aria-label', st.pin ? 'PIN ' + st.pin.split('').join(' ') : 'PIN');
    digits.innerHTML = st.pin ? st.pin.split('').map(d => `<span>${esc(d)}</span>`).join('') : '';
  }
  $('#m-fps').textContent = st.fps > 0 ? Math.round(st.fps) + ' per second (idle screens send fewer)' : 'Waiting for movement';

  // error screens
  $('#err-firewall-body').textContent = st.firewall === 'blocked'
    ? 'A Windows Block rule for Air Mirror’s receiver overrides the allow rule. Remove that inbound Block rule in Windows Security, then check again. Air Mirror never removes rules it didn’t create.'
    : 'Windows would otherwise ask each time, or block your iPhone. Air Mirror adds one narrow rule: its receiver only, Private networks only, local network only.';
  $('#fix-fw').hidden = st.firewall === 'blocked';
  $('#err-ports-body').textContent = 'These are in use: ' + (st.busyPorts.join(', ') || 'unknown') + '. Close the other program (another AirPlay receiver such as UxPlay is a common cause), then try again.';
  $('#err-missing-body').textContent = 'Not found: ' + (st.missing.join(', ') || 'unknown') + '. Reinstall Air Mirror, or save diagnostics to see what is missing.';

  // toast: errors and in-progress approvals
  const toast = $('#toast');
  const msg = st.busy || st.error;
  toast.hidden = !msg;
  toast.textContent = msg || '';
  toast.className = 'toast' + (st.busy ? ' busy' : '');

  if ($('#scrim-restore').classList.contains('open')) renderRestore();
  $$('.screen.active .btn[data-cmd]').forEach(b => { if (b.id !== 'go-fw' && b.id !== 'go-phone' && b.id !== 'finish') b.disabled = busy; });
}

const esc = s => String(s).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));

/* ---------- sheets ---------- */
let lastFocus = null;
function openSheet(sc) { lastFocus = document.activeElement; sc.classList.add('open'); const b = $('button', sc); if (b) b.focus(); }
function closeSheet(sc) { sc.classList.remove('open'); if (lastFocus && lastFocus.focus) lastFocus.focus(); }
function consent(o) {
  $('#adm-t').textContent = o.title; $('#adm-p').textContent = o.body;
  $('#adm-ul').innerHTML = o.list.map(x => `<li>${esc(x)}</li>`).join('');
  const sc = $('#scrim-admin');
  $('#adm-ok').onclick = () => { closeSheet(sc); send(o.cmd); };
  $('#adm-cancel').onclick = () => closeSheet(sc);
  openSheet(sc);
}
const askPrivate = cmd => consent({ cmd, title: 'Switch this network to Private?', body: 'Windows will ask for administrator approval next. Only this one network changes.',
  list: ['Your PC becomes discoverable on this network.', 'Windows applies its Private-network firewall settings.', 'You can switch back under Network changes.'] });
const askRule = cmd => consent({ cmd, title: 'Add the Air Mirror firewall rule?', body: 'Windows will ask for administrator approval next. This adds one rule and leaves the firewall on.',
  list: ['Applies to Air Mirror’s receiver program only.', 'Private networks only, from your local network only.', 'Removable any time under Network changes.'] });

function renderRestore() {
  const items = S ? S.changes : [];
  $('#rs-list').innerHTML = items.length
    ? items.map(c => `<div class="chg"><div>${esc(c.title)}<small>${esc(c.detail)}</small></div><button class="btn" data-undo="${esc(c.id)}" type="button">${esc(c.button)}</button></div>`).join('')
    : '<div class="chg"><div>Nothing to undo<small>Air Mirror hasn’t changed anything on this PC.</small></div></div>';
}

/* ---------- events ---------- */
document.addEventListener('click', e => {
  const t = e.target.closest('button'); if (!t) return;
  if (t.dataset.cmd && !t.disabled) { send(t.dataset.cmd); return; }
  if (t.dataset.open === 'restore') { renderRestore(); openSheet($('#scrim-restore')); return; }
  if (t.dataset.undo) { send('undo', t.dataset.undo); return; }
  if (t.id === 'btn-private') askPrivate('switchPrivate');
  else if (t.id === 'btn-rule') askRule('addRule');
  else if (t.id === 'fix-public') askPrivate('fixPublic');
  else if (t.id === 'fix-fw') askRule('fixFirewall');
});
$('#rs-close').addEventListener('click', () => closeSheet($('#scrim-restore')));
$$('.scrim').forEach(s => s.addEventListener('click', e => { if (e.target === s) closeSheet(s); }));
document.addEventListener('keydown', e => { if (e.key === 'Escape') $$('.scrim.open').forEach(closeSheet); });

function fit() { $$('.fitwrap').forEach(w => { w.style.setProperty('--fs', Math.min(1, w.parentElement.clientWidth / 560).toFixed(3)); }); }
addEventListener('resize', fit);
fit();

/* ---------- connection to the app ---------- */
if (bridge) {
  bridge.addEventListener('message', e => {
    try { render(typeof e.data === 'string' ? JSON.parse(e.data) : e.data); }
    catch (err) { console.error('bad state from the app', err); }
  });
  send('ready');
}
window.__airMirrorRender = render;     // lets the app (and tests) draw a state directly
})();

