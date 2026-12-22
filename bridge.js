// Jalan di dalam halaman YouTube Music: melaporkan lagu yang diputar dan menerima perintah tombol.
(() => {
  if (window.top !== window || location.hostname !== 'music.youtube.com') return;
  const player = () => document.getElementById('movie_player');
  const video = () => document.querySelector('video');
  let last = '';

  // Jendela sempit: sidebar ikon disembunyikan, menu tetap bisa dibuka lewat tombol garis tiga
  const style = new CSSStyleSheet();
  style.replaceSync(`@media (max-width: 935px) {
    ytmusic-app-layout { --ytmusic-guide-width: 0px !important; }
    ytmusic-app-layout #mini-guide, ytmusic-app-layout #mini-guide-background { display: none !important; }
  }`);
  document.adoptedStyleSheets = [...document.adoptedStyleSheets, style];

  // Tombol jendela di baris atas halaman, pengganti bar judul Windows
  const tell = (command) => window.chrome.webview.postMessage({ window: command });
  const controls = document.createElement('div');
  controls.id = 'mini-window-controls';
  const buttons = {};
  for (const [command, icon, label] of [['minimize', '\uE921', 'Kecilkan ke taskbar'], ['maximize', '\uE922', 'Besarkan'], ['close', '\uE8BB', 'Tutup']]) {
    const b = buttons[command] = document.createElement('button');
    b.textContent = icon;
    b.title = label;
    b.setAttribute('aria-label', label);
    b.addEventListener('click', () => tell(command));
    controls.append(b);
  }
  // Tombol player kecil di ujung kanan bar pemutar lagu
  const shrink = document.createElement('button');
  shrink.id = 'mini-shrink';
  shrink.textContent = '\uE73F';
  shrink.title = 'Player kecil (Ctrl+M)';
  shrink.setAttribute('aria-label', 'Player kecil');
  shrink.addEventListener('click', () => tell('mini'));
  function placeShrink() {
    const bar = document.querySelector('ytmusic-player-bar')?.getBoundingClientRect();
    const shown = !!bar && bar.height > 0 && bar.top < innerHeight - 10;
    shrink.style.display = shown ? 'block' : 'none';
    if (shown) shrink.style.top = bar.top + (bar.height - 36) / 2 + 'px';
  }
  window.addEventListener('resize', placeShrink);
  const look = new CSSStyleSheet();
  look.replaceSync(`
    #mini-window-controls { position: fixed; top: 14px; right: 14px; z-index: 2147483647; display: flex; gap: 2px; }
    #mini-window-controls button { width: 36px; height: 36px; padding: 0; border: 0; border-radius: 18px; background: transparent; color: #fff; font: 10px "Segoe MDL2 Assets"; cursor: default; }
    #mini-window-controls button:hover, #mini-window-controls button:focus-visible { background: #3a3a3a; }
    #mini-window-controls button:last-child:hover { background: #c42b1c; }
    #mini-shrink { position: fixed; right: 14px; z-index: 2147483647; width: 36px; height: 36px; padding: 0; border: 0; border-radius: 18px; background: transparent; color: #fff; font: 14px "Segoe MDL2 Assets"; cursor: pointer; }
    #mini-shrink:hover, #mini-shrink:focus-visible { background: #3a3a3a; }
    ytmusic-player-bar { box-sizing: border-box !important; padding-right: 56px !important; }
    ytmusic-nav-bar { box-sizing: border-box !important; padding-right: 124px !important; }
  `);
  document.adoptedStyleSheets = [...document.adoptedStyleSheets, look];
  function placeControls() {
    if (controls.isConnected || !document.body) return;
    document.body.append(controls, shrink);
    tell('ready');
  }
  document.addEventListener('DOMContentLoaded', placeControls);

  // Bagian kosong di baris atas dipakai untuk menggeser jendela
  document.addEventListener('mousedown', (e) => {
    if (e.button !== 0 || !e.target.closest('ytmusic-nav-bar') || controls.contains(e.target)) return;
    if (e.target.closest('a, button, input, ytmusic-search-box, ytmusic-settings-button, yt-icon-button, tp-yt-paper-icon-button')
      || ['pointer', 'text'].includes(getComputedStyle(e.target).cursor)) return;
    e.preventDefault();
    tell(e.detail === 2 ? 'maximize' : 'drag');
  }, true);

  function report() {
    const meta = navigator.mediaSession.metadata, v = video(), p = player();
    const art = meta && meta.artwork.length ? meta.artwork[meta.artwork.length - 1].src : '';
    const state = {
      title: meta ? meta.title : '',
      artist: meta ? meta.artist : '',
      cover: art,
      playing: !!v && !v.paused && !v.ended,
      position: Math.floor((p && p.getCurrentTime ? p.getCurrentTime() : v && v.currentTime) || 0),
      duration: Math.floor((p && p.getDuration ? p.getDuration() : v && v.duration) || 0),
    };
    const text = JSON.stringify(state);
    if (text !== last) { last = text; window.chrome.webview.postMessage(state); }
  }
  for (const e of ['play', 'pause', 'timeupdate', 'loadedmetadata', 'ended', 'seeked']) document.addEventListener(e, report, true);
  setInterval(() => { placeControls(); placeShrink(); report(); }, 1000);

  const press = (selector, method) => {
    const button = document.querySelector(`ytmusic-player-bar ${selector}`), p = player();
    if (button) button.click(); else if (p && p[method]) p[method]();
  };
  window.chrome.webview.addEventListener('message', ({ data }) => {
    const v = video(), p = player();
    if (data.command === 'maximized') {
      buttons.maximize.textContent = data.value ? '\uE923' : '\uE922';
      buttons.maximize.title = data.value ? 'Kembalikan ukuran' : 'Besarkan';
      return;
    }
    if (data.command === 'previous') press('.previous-button', 'previousVideo');
    if (data.command === 'next') press('.next-button', 'nextVideo');
    if (data.command === 'toggle' && v) {
      if (p && p.playVideo) { if (v.paused) p.playVideo(); else p.pauseVideo(); }
      else if (v.paused) v.play(); else v.pause();
    }
    if (data.command === 'seek' && p && p.seekTo) p.seekTo(data.value, true);
    setTimeout(report, 150);
  });
})();
