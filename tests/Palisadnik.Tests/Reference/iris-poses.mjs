// Writes iris-poses.json from data/rays.js: node tests/Palisadnik.Tests/Reference/iris-poses.mjs
import { readFileSync, writeFileSync } from 'node:fs';
globalThis.window = globalThis;
const read = name => readFileSync(new URL('../../../data/' + name, import.meta.url), 'utf8');
for (const name of ['data.js', 'rays.js']) (0, eval)(read(name));
const iris = window.DATA.flowers.iris, poses = [];
const pack = rays => rays.map(r => [r.x, r.y, Math.sin(r.angle), Math.cos(r.angle), r.half, r.width, r.bend].map(v => +v.toFixed(8)));
for (const [open, swing, lean] of [[1, 0, 0], [0, 0, 0], [.4, 0, 0], [1, .1, .08]]) {
  for (const count of [24, 48, 144]) poses.push({ count, open, swing, lean, rays: pack(flowerRays(iris, count, { open, swing, lean })) });
  for (const icon of [16, 24]) poses.push({ icon, open, swing, lean, rays: pack(flowerIcon(iris, icon, { open, swing, lean })) });
}
writeFileSync(new URL('iris-poses.json', import.meta.url), '[\n' + poses.map(p => JSON.stringify(p)).join(',\n') + '\n]\n');
