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
  setInterval(report, 1000);

  const press = (selector, method) => {
    const button = document.querySelector(`ytmusic-player-bar ${selector}`), p = player();
    if (button) button.click(); else if (p && p[method]) p[method]();
  };
  window.chrome.webview.addEventListener('message', ({ data }) => {
    const v = video(), p = player();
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
