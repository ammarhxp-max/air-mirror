/* iPhone + laptop illustration. Decorative only: it is not a live connection. */
(() => {
const GL = {
 photo:'<rect x="3.5" y="4.5" width="17" height="15" rx="3"/><circle cx="9" cy="10" r="1.6"/><path d="M4 17l5-4.5 4 3.5 3-2.5 4 3.5"/>',
 camera:'<path d="M4 8.5h3l1.5-2.5h7L17 8.5h3a1 1 0 0 1 1 1V18a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V9.5a1 1 0 0 1 1-1z"/><circle cx="12" cy="13.2" r="3.4"/>',
 clock:'<circle cx="12" cy="12" r="8.5"/><path d="M12 7.5V12l3 2"/>',
 music:'<path d="M9 17.5V6.5l10-2v11"/><circle cx="6.8" cy="17.5" r="2.2"/><circle cx="16.8" cy="15.5" r="2.2"/>',
 map:'<path d="M12 21s6.5-5.6 6.5-11a6.5 6.5 0 0 0-13 0C5.5 15.4 12 21 12 21z"/><circle cx="12" cy="10" r="2.3"/>',
 mail:'<rect x="3.5" y="5.5" width="17" height="13" rx="2.5"/><path d="M4 7.5l8 6 8-6"/>',
 chat:'<path d="M4 6.5A2.5 2.5 0 0 1 6.5 4h11A2.5 2.5 0 0 1 20 6.5v7a2.5 2.5 0 0 1-2.5 2.5H11l-4.5 3.5V16A2.5 2.5 0 0 1 4 13.5z"/>',
 cloud:'<path d="M7 18.5a4 4 0 0 1-.5-8 5.5 5.5 0 0 1 10.6 1.2A3.4 3.4 0 0 1 17 18.5z"/>',
 heart:'<path d="M12 20s-7.5-4.6-7.5-10A4.2 4.2 0 0 1 12 7.6 4.2 4.2 0 0 1 19.5 10C19.5 15.4 12 20 12 20z"/>',
 gear:'<circle cx="12" cy="12" r="3"/><path d="M12 3.5v2.5M12 18v2.5M3.5 12H6M18 12h2.5M6 6l1.8 1.8M16.2 16.2L18 18M18 6l-1.8 1.8M7.8 16.2L6 18"/>',
 cal:'<rect x="4" y="5.5" width="16" height="14" rx="2.5"/><path d="M4 10h16M8.5 3.5v3.5M15.5 3.5v3.5"/>',
 book:'<path d="M5 5.5A1.5 1.5 0 0 1 6.5 4H19v14.5H6.5A1.5 1.5 0 0 0 5 20z"/><path d="M5 20V5.5"/>',
 play:'<path d="M8 5.5v13l11-6.5z"/>',
 folder:'<path d="M3.5 7a1.5 1.5 0 0 1 1.5-1.5h4l2 2.5h8A1.5 1.5 0 0 1 20.5 9.5V17a1.5 1.5 0 0 1-1.5 1.5H5A1.5 1.5 0 0 1 3.5 17z"/>',
 chart:'<path d="M4 19V5M4 19h16"/><path d="M8 15l3-4 3 2 4-6"/>',
 bulb:'<path d="M9 17.5h6M10 20.5h4"/><path d="M12 3.5a5.5 5.5 0 0 0-3 10.1V15h6v-1.4A5.5 5.5 0 0 0 12 3.5z"/>',
 card:'<rect x="3.5" y="6" width="17" height="12" rx="2.5"/><path d="M3.5 10.5h17"/>',
 bolt:'<path d="M13 3.5L6 13.5h5.5L10.5 20.5 18 10.5h-5.5z"/>',
 home:'<path d="M4 11l8-6.5 8 6.5v8a1 1 0 0 1-1 1h-4.5v-5.5h-5V20H5a1 1 0 0 1-1-1z"/>',
 note:'<path d="M6.5 3.5h8.5l4 4V19a1.5 1.5 0 0 1-1.5 1.5h-11A1.5 1.5 0 0 1 5 19V5a1.5 1.5 0 0 1 1.5-1.5z"/><path d="M8.5 11h7M8.5 14.5h7M8.5 8h3"/>',
 phone:'<path d="M6.5 4h3l1.5 4-2 1.2a10 10 0 0 0 5.8 5.8L16 13l4 1.5v3a2 2 0 0 1-2 2A14.5 14.5 0 0 1 4.5 6a2 2 0 0 1 2-2z"/>',
 globe:'<circle cx="12" cy="12" r="8.5"/><path d="M3.5 12h17M12 3.5c2.6 2.4 3.8 5.2 3.8 8.5s-1.2 6.1-3.8 8.5c-2.6-2.4-3.8-5.2-3.8-8.5S9.4 5.9 12 3.5z"/>'
};
const svg = k => `<svg viewBox="0 0 24 24" aria-hidden="true">${GL[k]}</svg>`;
const P1 = [['Photos','photo'],['Camera','camera'],['Clock','clock'],['Music','music'],['Maps','map'],['Mail','mail'],['Messages','chat'],['Weather','cloud'],['Health','heart'],['Settings','gear'],['Calendar','cal'],['Books','book'],['Podcasts','play'],['Files','folder'],['Stocks','chart'],['Tips','bulb'],['Wallet','card'],['Fitness','bolt'],['Home','home'],['Find','map']];
const P2 = [['Journal','book'],['Recipes','note'],['Travel','map'],['Radio','music'],['Sleep','clock'],['Focus','bolt'],['Notes','note'],['Measure','chart'],['Translate','chat'],['Compass','map'],['Games','play'],['News','book'],['Sport','bolt'],['Shop','card'],['Learn','bulb'],['Kids','heart'],['Art','photo'],['Docs','folder'],['Voice','music'],['Web','cloud']];
const DOCK = [['phone',1],['globe',2],['chat',1],['music',8]];
const page = (list, two) => `<div class="pg">${list.map(([n,g],i)=>`<div class="ap${two&&i===6?' tap':''}"><span class="ic g${i%10}">${svg(g)}</span><span class="lb">${n}</span></div>`).join('')}</div>`;
const STATUS = '<div class="sb"><span>9:41</span><span class="sbr"><svg width="17" height="11" viewBox="0 0 17 11"><rect x="0" y="7" width="3" height="4" rx="1"/><rect x="4.7" y="5" width="3" height="6" rx="1"/><rect x="9.4" y="2.5" width="3" height="8.5" rx="1"/><rect x="14" y="0" width="3" height="11" rx="1"/></svg><svg width="15" height="11" viewBox="0 0 15 11" fill="none" stroke="#fff" stroke-width="1.8" stroke-linecap="round"><path d="M1.5 4a8.5 8.5 0 0 1 12 0M3.7 6.3a5.4 5.4 0 0 1 7.6 0"/><circle cx="7.5" cy="9" r="1" fill="#fff" stroke="none"/></svg><svg width="25" height="12" viewBox="0 0 25 12"><rect x=".5" y=".5" width="21" height="11" rx="3.2" fill="none" stroke="#fff" opacity=".5"/><rect x="2" y="2" width="18" height="8" rx="2"/><path d="M23 4v4" stroke="#fff" opacity=".5" stroke-linecap="round" stroke-width="1.5"/></svg></span></div>';
const homeScreen = touch => `<div class="wp"></div><div class="track">${page(P1,false)}${page(P2,true)}</div><div class="dots"><i class="da"></i><i class="db"></i></div>
<div class="dock">${DOCK.map(([g,c])=>`<span class="ic g${c}">${svg(g)}</span>`).join('')}</div>
<div class="ov"><div class="ovin"><div class="ovh">Notes</div><div class="nt">Groceries<span>Milk, eggs, bread</span></div><div class="nt">Trip ideas<span>Coast road, lighthouse</span></div><div class="nt">Meeting notes<span>Send the summary</span></div><div class="nt">Book list<span>Three to read this month</span></div></div></div>
${STATUS}<div class="hi"></div>${touch?'<div class="touch"></div>':''}`;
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

