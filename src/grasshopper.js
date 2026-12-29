export function connectGrasshopper(loadGcode, maxBytes) {
  const host = window.chrome?.webview;
  if (!host || new URLSearchParams(window.location.search).get('grasshopper') !== '1') return false;

  const protocol = 'clay-visualizer/grasshopper/1';
  const reply = (type, details) => host.postMessage({ protocol, type, ...details });
  if (!loadGcode) {
    reply('unavailable', { message: 'The preview needs WebGL 2.' });
    return true;
  }

  const encoder = new TextEncoder();
  host.addEventListener('message', ({ data }) => {
    if (data?.protocol !== protocol || data.type !== 'gcode' || !Number.isSafeInteger(data.id)) return;
    const respond = (state, message) => reply('result', { id: data.id, state, message });
    if (typeof data.gcode !== 'string' || !data.gcode.trim()) {
      respond('error', 'Connect a panel containing G-code.');
    } else if (data.gcode.length > maxBytes || encoder.encode(data.gcode).length > maxBytes) {
      respond('error', 'Send up to 25 MB of G-code.');
    } else {
      loadGcode(data.gcode, respond);
    }
  });
  reply('ready');
  return true;
}
