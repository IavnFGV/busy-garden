// Writes fan-shapes.json from data/rays.js: node tests/BusyGarden.Tests/Reference/fan-shapes.mjs
import { readFileSync, writeFileSync } from 'node:fs';
globalThis.window = globalThis;
const read = name => readFileSync(new URL('../../../data/' + name, import.meta.url), 'utf8');
for (const name of ['data.js', 'rays.js']) (0, eval)(read(name));
const flower = window.DATA.flowers['forget-me-not'], set = window.DATA.icons, frames = [];
const points = r => rayShape(r, .01).map(figure => figure.flat().map(v => +v.toFixed(7)));
for (const count of [48, 120]) frames.push({ count, shapes: flowerRays(flower, count).map(points) });
// The hero on its way to icons and back: a line, a tick with a corner, and a line that is turned over.
for (const icon of ['settings', 'update', 'write', 'look']) for (const p of [.2, .5, .9]) for (const back of [false, true]) {
  const [a, b] = [iconRays(set, set.icons.find(i => i.id === icon)).at(-1), flowerRays(flower, 48).at(-1)];
  frames.push({ icon, p, back, shapes: [points(back ? rayBlend(b, a, p) : rayBlend(a, b, p))] });
}
writeFileSync(new URL('fan-shapes.json', import.meta.url), '[\n' + frames.map(f => JSON.stringify(f)).join(',\n') + '\n]\n');
