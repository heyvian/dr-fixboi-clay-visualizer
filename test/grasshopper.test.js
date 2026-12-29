import assert from 'node:assert/strict';
import test from 'node:test';
import { connectGrasshopper } from '../src/grasshopper.js';

test('Grasshopper thumbnails follow the requested size across resize and orbit messages', (context) => {
  const host = new EventTarget();
  host.postMessage = () => {};
  globalThis.window = { chrome: { webview: host }, location: { search: '?grasshopper=1' } };
  context.after(() => delete globalThis.window);
  const sizes = [];
  const send = data => host.dispatchEvent(new MessageEvent('message', {
    data: { protocol: 'clay-visualizer/grasshopper/1', ...data },
  }));

  connectGrasshopper((_gcode, respond) => respond('rendered'), {
    maxBytes: 1024,
    captureThumbnail: size => sizes.push(size),
    orbit: () => {},
  });

  send({ type: 'gcode', gcode: 'G21', id: 1, thumbnail: true });
  send({ type: 'thumbnail', width: 1280, height: 960 });
  send({ type: 'orbit', turn: 0.2, tilt: 0.1 });
  send({ type: 'thumbnail', width: 4800, height: 1600 });
  send({ type: 'thumbnail', width: -1, height: 0 });
  send({ type: 'thumbnail', width: 480, height: 2400 });

  assert.deepEqual(sizes, [
    undefined,
    { width: 1280, height: 960 },
    { width: 1280, height: 960 },
    { width: 1600, height: 533 },
    { width: 1600, height: 533 },
    { width: 240, height: 1200 },
  ]);
});
