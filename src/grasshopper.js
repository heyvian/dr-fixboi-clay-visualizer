export function connectGrasshopper(loadGcode, maxBytes, captureThumbnail) {
  const host = window.chrome?.webview;
  if (!host || new URLSearchParams(window.location.search).get('grasshopper') !== '1') return false;

  const protocol = 'clay-visualizer/grasshopper/1';
  const reply = (type, details) => host.postMessage({ protocol, type, ...details });
  if (!loadGcode) {
    reply('unavailable', { message: 'The preview needs WebGL 2.' });
    return false;
  }

  let thumbnails = false;
  function publishThumbnail() {
    if (!thumbnails) return;
    let thumbnail;
    try {
      thumbnail = captureThumbnail();
    } catch {
      // The interactive preview stays available if the renderer cannot read back pixels.
    }
    if (thumbnail) reply('thumbnail', { thumbnail });
  }

  const encoder = new TextEncoder();
  host.addEventListener('message', ({ data }) => {
    if (data?.protocol !== protocol) return;
    if (data.type === 'thumbnail') {
      thumbnails = true;
      publishThumbnail();
      return;
    }
    if (data.type !== 'gcode' || !Number.isSafeInteger(data.id)) return;
    thumbnails ||= data.thumbnail === true;
    const respond = (state, message) => {
      reply('result', { id: data.id, state, message });
      if (state === 'rendered') publishThumbnail();
    };
    if (typeof data.gcode !== 'string' || !data.gcode.trim()) {
      respond('error', 'Connect a panel containing G-code.');
    } else if (data.gcode.length > maxBytes || encoder.encode(data.gcode).length > maxBytes) {
      respond('error', 'Send up to 25 MB of G-code.');
    } else {
      loadGcode(data.gcode, respond);
    }
  });
  reply('ready');
  return publishThumbnail;
}
