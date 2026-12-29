export function connectGrasshopper(loadGcode, { maxBytes, captureThumbnail, orbit } = {}) {
  const host = window.chrome?.webview;
  if (!host || new URLSearchParams(window.location.search).get('grasshopper') !== '1') return false;

  const protocol = 'clay-visualizer/grasshopper/1';
  const reply = (type, details) => host.postMessage({ protocol, type, ...details });
  if (!loadGcode) {
    reply('unavailable', { message: 'The preview needs WebGL 2.' });
    return false;
  }

  let thumbnails = false;
  let thumbnailSize;
  function setThumbnailSize({ width, height }) {
    if (!Number.isSafeInteger(width) || width < 1 || !Number.isSafeInteger(height) || height < 1) return;
    const scale = Math.min(1, 1600 / width, 1200 / height);
    thumbnailSize = { width: Math.max(1, Math.round(width * scale)), height: Math.max(1, Math.round(height * scale)) };
  }

  function publishThumbnail() {
    if (!thumbnails) return;
    let thumbnail;
    try {
      thumbnail = captureThumbnail(thumbnailSize);
    } catch {
      // The interactive preview stays available if the renderer cannot read back pixels.
    }
    if (thumbnail) reply('thumbnail', { thumbnail });
  }

  const encoder = new TextEncoder();
  const decoder = new TextDecoder('utf-8', { fatal: true });
  const sharedBuffer = typeof host.releaseBuffer === 'function';
  const isGcode = data => data?.protocol === protocol && data.type === 'gcode' && Number.isSafeInteger(data.id);
  const tooLarge = 'Send up to 64 MB of G-code.';

  function receiveGcode(data, gcode, byteLength, error) {
    thumbnails ||= data.thumbnail === true;
    setThumbnailSize(data);
    const respond = (state, message) => {
      reply('result', { id: data.id, state, message });
      if (state === 'rendered') publishThumbnail();
    };
    if (error) {
      respond('error', error);
    } else if (typeof gcode !== 'string' || !gcode.trim()) {
      respond('error', 'Connect a panel containing G-code.');
    } else if (gcode.length > maxBytes || (byteLength ?? encoder.encode(gcode).length) > maxBytes) {
      respond('error', tooLarge);
    } else {
      loadGcode(gcode, respond);
    }
  }

  host.addEventListener('message', ({ data }) => {
    if (data?.protocol !== protocol) return;
    if (isGcode(data)) receiveGcode(data, data.gcode);
    else if (data.type === 'thumbnail') {
      thumbnails = true;
      setThumbnailSize(data);
      publishThumbnail();
    } else if (data.type === 'orbit' && Number.isFinite(data.turn) && Number.isFinite(data.tilt)) {
      orbit(data.turn, data.tilt);
      publishThumbnail();
    }
  });

  if (sharedBuffer) host.addEventListener('sharedbufferreceived', (event) => {
    const data = event.additionalData;
    const bytes = event.getBuffer();
    let gcode;
    let error;
    const byteLength = bytes.byteLength;
    try {
      if (isGcode(data)) {
        if (byteLength > maxBytes) error = tooLarge;
        else gcode = decoder.decode(bytes);
      }
    } catch {
      error = 'Could not read the G-code text from Grasshopper.';
    } finally {
      host.releaseBuffer(bytes);
    }
    if (isGcode(data)) receiveGcode(data, gcode, byteLength, error);
  });
  reply('ready', { sharedBuffer });
  return publishThumbnail;
}
