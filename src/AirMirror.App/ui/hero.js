/* iPhone + Windows laptop illustration. Decorative only: it is not a live connection.
   The icons, wallpapers and laptop are original drawings that evoke familiar designs. No maker's artwork, logos
   or product names are used. */
(() => {
const ring = (n, fn) => Array.from({ length: n }, (_, i) => fn(i * 360 / n, i)).join('');
const bar = (x, y, w, fill, h = 3) => `<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${h / 2}" fill="${fill}"/>`;

// Each icon is drawn on a 60 x 60 tile; the tile's colour is the CSS class i-<name>.
const ART = {
  phone: '<path fill="#fff" d="M15.6 10.5c2-1.5 4.8-1.1 6.2 1l4 6c1.2 1.8 1 4.1-.5 5.6l-2.4 2.4c2.1 4.2 5.7 7.8 9.9 9.9l2.4-2.4c1.5-1.5 3.8-1.7 5.6-.5l6 4c2.1 1.4 2.5 4.2 1 6.2-2 2.7-5 4.5-8.6 4.2C26 46 14 34 11.9 20.7c-.6-4.2 1.1-7.8 3.7-10.2z"/>',
  browser: `<circle cx="30" cy="30" r="22" fill="#1d84ee"/>${ring(12, a => `<path d="M30 11v3.5" stroke="#fff" stroke-width="1.6" transform="rotate(${a} 30 30)"/>`)}<g transform="rotate(-38 30 30)"><path d="M30 12l5.5 18h-11z" fill="#ff7a45"/><path d="M30 48l-5.5-18h11z" fill="#fff"/></g>`,
  messages: '<rect x="10" y="12" width="40" height="30" rx="14" fill="#fff"/><path d="M36 39l12 11-4-15z" fill="#fff"/>',
  music: '<circle cx="30" cy="30" r="20" fill="none" stroke="#fff" stroke-width="2.6" opacity=".55"/><ellipse cx="25.5" cy="39" rx="7" ry="5.2" fill="#fff" transform="rotate(-18 25.5 39)"/><path d="M31 39V17c3 5 11 5 10 14" fill="none" stroke="#fff" stroke-width="3.6" stroke-linecap="round"/>',
  video: '<rect x="9" y="19" width="29" height="23" rx="7" fill="#fff"/><path d="M40 27l11-7v21l-11-7z" fill="#fff"/>',
  photos: ring(6, (a, i) => `<ellipse cx="30" cy="18" rx="7.6" ry="11" fill="${['#ffb000', '#ff5f45', '#e2439c', '#7b61ff', '#1f9ff0', '#3fc46a'][i]}" opacity=".82" transform="rotate(${a} 30 30)"/>`),
  camera: '<path d="M21 19l3.5-6h11l3.5 6z" fill="#24262b"/><rect x="8" y="18" width="44" height="29" rx="8" fill="#24262b"/><circle cx="30" cy="32.5" r="10.5" fill="#5c7fb8" stroke="#eef1f6" stroke-width="3"/><circle cx="33" cy="29.5" r="2.6" fill="#fff" opacity=".8"/><circle cx="45" cy="24.5" r="2.4" fill="#ffd23a"/>',
  mail: '<rect x="9" y="17" width="42" height="28" rx="6" fill="#fff"/><path d="M11 20l19 15 19-15" fill="none" stroke="#3b8cf0" stroke-width="2.8" stroke-linejoin="round"/>',
  clock: `<circle cx="30" cy="30" r="23" fill="#fff"/>${ring(12, a => `<path d="M30 10v4" stroke="#222" stroke-width="1.8" transform="rotate(${a} 30 30)"/>`)}<path d="M30 30l-10-7M30 30l13-9" stroke="#15161a" stroke-width="3" stroke-linecap="round"/><path d="M30 35V11" stroke="#ff8a1f" stroke-width="1.6" transform="rotate(205 30 30)"/><circle cx="30" cy="30" r="2.4" fill="#ff8a1f"/>`,
  maps: '<path d="M0 0h60v60H0z" fill="#e8f0dc"/><path d="M0 40c14-8 22 6 36-2s16-6 24-4v26H0z" fill="#a9d98f"/><path d="M42 0c-4 14 8 20 4 32s6 20 6 28h-9c0-10-9-16-6-28S30 14 33 0z" fill="#8cc6f2"/><path d="M-2 22h64M18-2v64" stroke="#fff" stroke-width="7"/><path d="M-2 22h64" stroke="#ffc94a" stroke-width="3"/><path d="M19 14c6 0 9.5 4.4 9.5 9 0 6-9.5 15-9.5 15s-9.5-9-9.5-15c0-4.6 3.5-9 9.5-9z" fill="#ef4f4a"/><circle cx="19" cy="23" r="3.6" fill="#fff"/>',
  weather: '<circle cx="23" cy="23" r="11" fill="#ffd84a"/><path d="M21 46c-6 0-10-3.8-10-8.800s4.200-8.700 9.500-8.500c1.700-5 6-8 11-8 6.3 0 11.2 4.700 11.500 10.700 4 .4 7 3.400 7 7.300 0 4.2-3.4 7.300-8 7.300z" fill="#fff"/>',
  notes: `<path d="M0 0h60v17H0z" fill="#ffcf33"/>${bar(11, 27, 38, '#b9bcc4')}${bar(11, 37, 38, '#b9bcc4')}${bar(11, 47, 24, '#b9bcc4')}`,
  reminders: [['#2f8cff', 16], ['#ff9f1c', 30], ['#f0495a', 44]].map(([c, y]) => `<circle cx="15" cy="${y}" r="5" fill="${c}"/><circle cx="15" cy="${y}" r="2" fill="#fff"/>${bar(25, y - 1.5, 25, '#aeb2bb')}`).join(''),
  store: '<path d="M14 23h32l-2.5 25a4 4 0 0 1-4 3.5h-19a4 4 0 0 1-4-3.5z" fill="#fff"/><path d="M22.5 26v-8a7.500 7.500 0 0 1 15 0v8" fill="none" stroke="#fff" stroke-width="3.2" stroke-linecap="round"/><path d="M30 31l2.2 4.8 5.2.6-3.900 3.500 1.100 5.1-4.6-2.600-4.6 2.600 1.100-5.1-3.900-3.500 5.200-.6z" fill="#2a86f5"/>',
  tv: '<rect x="9" y="13" width="42" height="29" rx="5" fill="none" stroke="#fff" stroke-width="3"/><path d="M26 21l11 6.500-11 6.500z" fill="#fff"/><path d="M20 49h20" stroke="#fff" stroke-width="3" stroke-linecap="round"/>',
  health: '<path d="M30 49S9 36.500 9 22.500C9 16 14 11.500 19.500 11.500c4.500 0 8.3 2.5 10.5 6.500 2.200-4 6-6.500 10.500-6.500C46 11.500 51 16 51 22.500 51 36.500 30 49 30 49z" fill="#ff4f7b"/>',
  wallet: `<rect x="10" y="11" width="40" height="14" rx="4" fill="#3d9bff"/><rect x="10" y="18" width="40" height="14" rx="4" fill="#ffb020"/><rect x="10" y="25" width="40" height="14" rx="4" fill="#38c172"/><path d="M8 32h14c2 0 3 5 8 5s6-5 8-5h14v13a5 5 0 0 1-5 5H13a5 5 0 0 1-5-5z" fill="#d9c5a0"/>`,
  books: '<path d="M30 17c-5-5-13-6-21-4v31c8-2 16-1 21 4 5-5 13-6 21-4V13c-8-2-16-1-21 4z" fill="#fff"/><path d="M30 17v31" stroke="#f08a1d" stroke-width="2"/>',
  podcasts: '<path d="M17 42a18.500 18.500 0 1 1 26 0M22.500 36a11 11 0 1 1 15 0" fill="none" stroke="#fff" stroke-width="3.2" stroke-linecap="round"/><circle cx="30" cy="28" r="5" fill="#fff"/><path d="M27 37h6l-1.500 13h-3z" fill="#fff"/>',
  home: '<path d="M9 28L30 11l21 17v21a3 3 0 0 1-3 3H12a3 3 0 0 1-3-3z" fill="#ff9d2e"/><rect x="23" y="33" width="14" height="19" rx="2" fill="#fff"/>',
  fitness: '<path d="M8 33h11l5-15 9 28 6-20 3 7h10" fill="none" stroke="#b6f23a" stroke-width="4" stroke-linecap="round" stroke-linejoin="round"/>',
  calculator: Array.from({ length: 9 }, (_, i) => `<circle cx="${16 + (i % 3) * 14}" cy="${16 + Math.floor(i / 3) * 14}" r="5.600" fill="${i % 3 === 2 ? '#ff9f0a' : '#8b8d93'}"/>`).join(''),
  translate: '<rect x="8" y="10" width="29" height="25" rx="8" fill="#fff"/><rect x="24" y="26" width="28" height="24" rx="8" fill="#4aa3ff"/><text x="22.500" y="29" font-size="19" text-anchor="middle" fill="#14213d">A</text><text x="38" y="43" font-size="19" text-anchor="middle" fill="#fff">a</text>',
  compass: `${ring(36, a => `<path d="M30 6v4" stroke="#fff" stroke-width="1" opacity=".7" transform="rotate(${a} 30 30)"/>`)}<path d="M30 14l6 16H24z" fill="#ff453a"/><path d="M30 46l-6-16h12z" fill="#dfe1e6"/>`,
  voice: [8, 16, 30, 20, 38, 24, 12, 26, 14].map((h, i) => `<rect x="${9 + i * 4.8}" y="${30 - h / 2}" width="2.600" height="${h}" rx="1.300" fill="${i === 4 ? '#ff453a' : '#fff'}"/>`).join(''),
  files: '<path d="M9 17a4 4 0 0 1 4-4h11l5 6h18a4 4 0 0 1 4 4v3H9z" fill="#2a78d8"/><rect x="9" y="23" width="42" height="25" rx="4" fill="#47a0f5"/>',
  settings: `${ring(10, a => `<rect x="26.500" y="6" width="7" height="12" rx="2" fill="#f1f2f4" transform="rotate(${a} 30 30)"/>`)}<circle cx="30" cy="30" r="17" fill="#f1f2f4"/><circle cx="30" cy="30" r="7.500" fill="#6d7078"/>`,
  journal: '<path d="M17 9h26a3 3 0 0 1 3 3v39L30 40 14 51V12a3 3 0 0 1 3-3z" fill="#fff"/>',
  stocks: '<path d="M7 44l11-10 8 6 10-18 7 9 10-15" fill="none" stroke="#35d46e" stroke-width="3.600" stroke-linecap="round" stroke-linejoin="round"/>',
  games: '<g transform="rotate(42 30 30)"><path d="M30 7c8 7 10 18 7 31H23c-3-13-1-24 7-31z" fill="#fff"/><circle cx="30" cy="22" r="4.500" fill="#4b63e6"/><path d="M23 30l-8 12 9-2zM37 30l8 12-9-2z" fill="#ffd1e8"/><path d="M26 41h8l-4 11z" fill="#ffb02e"/></g>',
  find: '<circle cx="30" cy="30" r="22" fill="#d9f6df"/><circle cx="30" cy="30" r="14" fill="#9fe3ad"/><circle cx="30" cy="30" r="7" fill="#2a86f5" stroke="#fff" stroke-width="2.500"/>',
  shortcuts: '<rect x="11" y="11" width="28" height="28" rx="8" fill="#ff7ab6"/><rect x="21" y="21" width="28" height="28" rx="8" fill="#6fd6ff" opacity=".9"/>',
  magnifier: '<circle cx="26" cy="26" r="13" fill="none" stroke="#fff" stroke-width="4"/><path d="M36 36l13 13" stroke="#fff" stroke-width="5" stroke-linecap="round"/>',
  measure: `<g transform="rotate(-32 30 30)"><rect x="5" y="22" width="50" height="16" rx="3" fill="#ffd23a"/>${[12, 19, 26, 33, 40, 47].map(x => `<path d="M${x} 22v7" stroke="#222" stroke-width="1.600"/>`).join('')}</g>`,
  sketch: '<path d="M9 40c8-22 14-24 14-10s8 14 14 0 8-14 14-8" fill="none" stroke="#7b61ff" stroke-width="4" stroke-linecap="round"/><path d="M11 48h36" stroke="#ff7a45" stroke-width="3" stroke-linecap="round"/>',
  calendar: '<text x="30" y="19" font-size="12" text-anchor="middle" fill="#e5484d">THU</text><text x="30" y="48" font-size="31" text-anchor="middle" fill="#15161a">25</text>'
};
const icon = k => `<span class="ic i-${k}"><svg viewBox="0 0 60 60" aria-hidden="true">${ART[k]}</svg></span>`;
const app = ([name, key], tap) => `<div class="ap${tap ? ' tap' : ''}">${icon(key)}<span class="lb">${name}</span></div>`;

const P1 = [['Video', 'video'], ['Photos', 'photos'], ['Camera', 'camera'], ['Mail', 'mail'], ['Clock', 'clock'], ['Maps', 'maps'], ['Notes', 'notes'], ['Reminders', 'reminders'], ['Store', 'store'], ['TV', 'tv'], ['Health', 'health'], ['Wallet', 'wallet']];
const P2 = [['Calendar', 'calendar'], ['Books', 'books'], ['Podcasts', 'podcasts'], ['Home', 'home'], ['Fitness', 'fitness'], ['Calculator', 'calculator'], ['Weather', 'weather'], ['Translate', 'translate'], ['Compass', 'compass'], ['Voice', 'voice'], ['Files', 'files'], ['Settings', 'settings'], ['Journal', 'journal'], ['Stocks', 'stocks'], ['Games', 'games'], ['Find', 'find'], ['Shortcuts', 'shortcuts'], ['Magnifier', 'magnifier'], ['Measure', 'measure'], ['Sketch', 'sketch']];
const TAPPED = 6;   // Weather: third column, second row of page two (the animation's positions depend on this)
const DOCK = ['phone', 'browser', 'messages', 'music'];

const sun = '<svg viewBox="0 0 20 20"><circle cx="10" cy="10" r="5.5" fill="#ffd84a"/></svg>';
const cloud = '<svg viewBox="0 0 20 20"><path d="M6 15a3.600 3.600 0 0 1-.3-7.200A5 5 0 0 1 15 9a3 3 0 0 1-.5 6z" fill="#fff"/></svg>';
const rain = '<svg viewBox="0 0 20 20"><path d="M6 12a3.400 3.400 0 0 1-.3-6.800A4.800 4.800 0 0 1 15 6a3 3 0 0 1-.5 6z" fill="#fff"/><path d="M7 14l-1 3M11 14l-1 3M15 14l-1 3" stroke="#8fd0ff" stroke-width="1.500" stroke-linecap="round"/></svg>';

const widgets = `<div class="wgs">
 <div class="wgw"><div class="wg wg-w"><span class="wgh">Home</span><span class="wgt">21°</span>${cloud}<span class="wgs2">Partly cloudy</span><span class="wgs2">H:24° L:15°</span></div><span class="lb">Weather</span></div>
 <div class="wgw"><div class="wg wg-c"><span class="wgd">THURSDAY</span><span class="wgt">25</span><span class="ev"><b>Design review</b>10:00 – 11:00</span><span class="ev two"><b>Call home</b>18:30</span></div><span class="lb">Calendar</span></div>
</div>`;
const pageOne = `<div class="pg first">${widgets}${P1.map(a => app(a)).join('')}</div>`;
const pageTwo = `<div class="pg">${P2.map((a, i) => app(a, i === TAPPED)).join('')}</div>`;

const STATUS = '<div class="sb"><span>9:41</span><span class="sbr"><svg width="17" height="11" viewBox="0 0 17 11"><rect x="0" y="7" width="3" height="4" rx="1"/><rect x="4.7" y="5" width="3" height="6" rx="1"/><rect x="9.4" y="2.5" width="3" height="8.5" rx="1"/><rect x="14" y="0" width="3" height="11" rx="1"/></svg><svg width="15" height="11" viewBox="0 0 15 11" fill="none" stroke="#fff" stroke-width="1.8" stroke-linecap="round"><path d="M1.5 4a8.5 8.5 0 0 1 12 0M3.7 6.3a5.4 5.4 0 0 1 7.6 0"/><circle cx="7.5" cy="9" r="1" fill="#fff" stroke="none"/></svg><svg width="25" height="12" viewBox="0 0 25 12"><rect x=".5" y=".5" width="21" height="11" rx="3.2" fill="none" stroke="#fff" opacity=".5"/><rect x="2" y="2" width="18" height="8" rx="2"/><path d="M23 4v4" stroke="#fff" opacity=".5" stroke-linecap="round" stroke-width="1.5"/></svg></span></div>';

const hours = [['Now', cloud, 21], ['11', sun, 22], ['12', sun, 23], ['13', cloud, 24], ['14', cloud, 23], ['15', rain, 20]];
const days = [['Today', cloud, 15, 24, 18, 72], ['Fri', sun, 16, 26, 26, 92], ['Sat', sun, 17, 25, 34, 84], ['Sun', rain, 14, 20, 6, 50], ['Mon', cloud, 13, 21, 0, 58]];
const weatherApp = `<div class="wx"><div class="wxc">Home</div><div class="wxt">21°</div><div class="wxs">Partly cloudy<br>H:24° L:15°</div>
 <div class="gl hrs">${hours.map(([h, i, t]) => `<div><span>${h}</span>${i}<span>${t}°</span></div>`).join('')}</div>
 <div class="gl dys">${days.map(([d, i, lo, hi, a, b]) => `<div><span>${d}</span>${i}<span class="lo">${lo}°</span><span class="rg"><i style="left:${a}%;right:${100 - b}%"></i></span><span>${hi}°</span></div>`).join('')}</div></div>`;

const search = '<div class="srch"><svg viewBox="0 0 12 12"><circle cx="5" cy="5" r="3.5" fill="none" stroke="#fff" stroke-width="1.5"/><path d="M7.7 7.7L11 11" stroke="#fff" stroke-width="1.5" stroke-linecap="round"/></svg>Search</div>';
const homeScreen = touch => `<div class="wp"></div><div class="track">${pageOne}${pageTwo}</div>${search}<div class="dots"><i class="da"></i><i class="db"></i></div>
<div class="dock">${DOCK.map(icon).join('')}</div>
<div class="ov"><div class="ovin">${weatherApp}</div></div>
${STATUS}<div class="hi"></div>${touch ? '<div class="touch"></div>' : ''}`;
const phoneShell = (inner, k) => `<div class="phw" style="--k:${k}"><div class="ph"><i class="bt b1"></i><i class="bt b2"></i><i class="bt b3"></i><i class="bt b4"></i><div class="bz"><div class="sc">${inner}<div class="di"></div></div></div></div></div>`;

// ------------------------------------------------------------------ laptop

// The keyboard deck is seen from above and in front, so it widens towards the viewer.
function deck() {
  const CX = 327, TOP = 430, BOTTOM = 468, H = 68;
  const x = (u, v) => (CX + (u - .5) * (TOP + (BOTTOM - TOP) * v)).toFixed(1);
  const quad = (u0, u1, v0, v1, cls) => `<path class="${cls}" d="M${x(u0, v0)} ${(v0 * H).toFixed(1)}L${x(u1, v0)} ${(v0 * H).toFixed(1)}L${x(u1, v1)} ${(v1 * H).toFixed(1)}L${x(u0, v1)} ${(v1 * H).toFixed(1)}Z"/>`;
  const rows = [
    [.055, .11, Array(15).fill(1)],
    [.135, .225, [...Array(13).fill(1), 1.8]],
    [.245, .335, [1.5, ...Array(12).fill(1), 1.3]],
    [.355, .445, [1.8, ...Array(11).fill(1), 2]],
    [.465, .555, [2.3, ...Array(10).fill(1), 2.5]],
    [.575, .655, [1.3, 1.1, 1.1, 1.2, 5.6, 1.1, 1.1, 1, 1, 1]]
  ];
  const keys = rows.map(([v0, v1, widths]) => {
    const gap = .006, total = widths.reduce((a, b) => a + b, 0), room = .86 - gap * (widths.length - 1);
    let u = .07;
    return widths.map(w => { const u0 = u, u1 = u + room * w / total; u = u1 + gap; return quad(u0, u1, v0, v1, 'key'); }).join('');
  }).join('');
  return `<svg class="deck" viewBox="0 0 560 86" aria-hidden="true">
   <defs><linearGradient id="deck-top" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#a9acb3"/><stop offset="1" stop-color="#cdcfd4"/></linearGradient>
   <linearGradient id="deck-lip" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#e8eaed"/><stop offset="1" stop-color="#7b7f87"/></linearGradient></defs>
   ${quad(0, 1, 0, 1, 'plate')}${keys}${quad(.355, .645, .7, .95, 'pad')}
   <path d="M${x(0, 1)} ${H}H${x(1, 1)}v2.500c0 4-4 7-10 7H${+x(0, 1) + 10}c-6 0-10-3-10-7z" fill="url(#deck-lip)"/>
   <path d="M${CX - 34} ${H}h68c0 3-3 4.500-8 4.500h-52c-5 0-8-1.500-8-4.500z" fill="#8c9098"/>
  </svg>`;
}

const wall = `<svg class="ribbons" viewBox="0 0 414 276" preserveAspectRatio="none" aria-hidden="true">
 <defs><linearGradient id="rb-a" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#7fd6ff"/><stop offset="1" stop-color="#1f5fd6"/></linearGradient>
 <linearGradient id="rb-b" x1="1" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#4fb2ff"/><stop offset="1" stop-color="#233a9e"/></linearGradient></defs>
 <path d="M-20 250C70 250 80 90 190 80s120 70 250 -20v80C330 230 290 150 210 175S110 300 -20 300z" fill="url(#rb-b)" opacity=".75"/>
 <path d="M-20 210C60 220 110 140 200 132s130 40 240 -40v50C330 215 260 170 190 205S80 290 -20 270z" fill="url(#rb-a)" opacity=".6"/>
 <path d="M60 300C130 250 150 190 250 195s120 40 190 -5v110z" fill="url(#rb-a)" opacity=".35"/></svg>`;

const start = `<span class="tbi start">${Array(9).fill('<i></i>').join('')}</span>`;
const taskbar = `<div class="tb"><div class="tbc">${start}<span class="tbs"><svg viewBox="0 0 12 12"><circle cx="5" cy="5" r="3.5"/><path d="M7.7 7.7L11 11"/></svg>Search</span>
  <span class="tbi"><svg viewBox="0 0 16 16"><path d="M1.500 3.500a1 1 0 0 1 1-1h4l1.500 2h5.500a1 1 0 0 1 1 1v1h-13z" fill="#e0a526"/><rect x="1.500" y="5.500" width="13" height="8" rx="1.200" fill="#ffd257"/></svg></span>
  <span class="tbi"><svg viewBox="0 0 16 16"><circle cx="8" cy="8" r="6.500" fill="#1f86d9"/><path d="M1.500 8h13M8 1.500c-4 3.500-4 9.500 0 13 4-3.500 4-9.500 0-13" fill="none" stroke="#fff" stroke-width="1"/></svg></span>
  <span class="tbi"><svg viewBox="0 0 16 16"><path d="M2.500 5.500h11l-.8 7.200a1 1 0 0 1-1 .8H4.300a1 1 0 0 1-1-.8z" fill="#2a86f5"/><path d="M5.500 6V4.500a2.500 2.500 0 0 1 5 0V6" fill="none" stroke="#8fc3ff" stroke-width="1.300"/></svg></span>
  <span class="tbi on"><svg viewBox="0 0 16 16"><rect x="4.500" y="1.500" width="7" height="13" rx="2" fill="#0b0b0c" stroke="#fff" stroke-width="1.200"/><path d="M6.800 3.300h2.400" stroke="#fff" stroke-width="1" stroke-linecap="round"/></svg></span></div>
 <div class="tray"><svg viewBox="0 0 10 10"><path d="M2 6l3-3 3 3"/></svg><svg viewBox="0 0 10 10"><path d="M1 4a6 6 0 0 1 8 0M2.500 6a3.800 3.800 0 0 1 5 0"/><circle cx="5" cy="8" r=".8"/></svg><svg viewBox="0 0 10 10"><path d="M1.500 4h1.500L5.500 2v6L3 6H1.500zM7 3.500a2.500 2.500 0 0 1 0 3"/></svg><svg viewBox="0 0 12 10"><rect x=".5" y="2.500" width="9" height="5" rx="1.200"/><path d="M11 4v2M2 4h5v2H2z"/></svg><span class="clk">9:41<br>12/25/2026</span></div></div>`;

const winButtons = '<span class="wc"><svg viewBox="0 0 8 8"><path d="M1 4h6"/></svg><svg viewBox="0 0 8 8"><rect x="1.3" y="1.3" width="5.4" height="5.4" rx=".8"/></svg><svg viewBox="0 0 8 8"><path d="M1.5 1.5l5 5M6.5 1.5l-5 5"/></svg></span>';
const laptop = `<div class="lap"><div class="lid"><div class="bz2"><i class="cam"></i><div class="dsp">${wall}
 <div class="mwrap"><div class="win"><div class="wt"><span>Air Mirror</span>${winButtons}</div><div class="mw"><div class="mwi">${homeScreen(false)}</div></div></div></div>
 ${taskbar}
</div></div></div>${deck()}</div>`;

const host = document.getElementById('hero');
if (host) host.innerHTML = laptop + phoneShell(homeScreen(true), .6);
})();
