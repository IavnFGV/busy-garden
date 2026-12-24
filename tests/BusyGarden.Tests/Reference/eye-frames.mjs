// Writes eye-frames.json from data/rays.js: node tests/BusyGarden.Tests/Reference/eye-frames.mjs
import { readFileSync, writeFileSync } from 'node:fs';
globalThis.window = globalThis;
const read = name => readFileSync(new URL('../../../data/' + name, import.meta.url), 'utf8');
for (const name of ['data.js', 'rays.js']) (0, eval)(read(name));
const flower = window.DATA.flowers.eyebright, set = window.DATA.icons, frames = [];
// Of every line its ends and the middle point: there are thousands of points.
const line = l => [l.points[0], l.points[l.points.length >> 1], l.points.at(-1)].flat().concat(l.points.length, l.width);
const pack = p => [...p.lines, p.lid, ...(p.gold.line ? [p.gold.line] : [])].flatMap(line).concat(p.gold.line ? [] : [...p.gold.spot, ...p.gold.hole], p.pupil, p.dark, p.share, p.reach, p.veil.flat()).map(v => +v.toFixed(7));
const poses = [{ open: 1, x: 0, y: 0 }, { open: .62, x: 0, y: 0 }, { open: .3, x: -.6, y: .8 }, { open: 0, x: 1, y: 0 }];
for (const size of [16, 20, 24, 72, 180]) for (const pose of poses) frames.push({ size, ...pose, values: pack(eyePicture(flower, size, pose)) });
for (const icon of set.icons) for (const p of [0, .3, .7, 1]) frames.push({ icon: icon.id, p, size: 36, ...poses[0], values: pack(eyeIcon(flower, set, icon, p, 36)) });
frames.push({ icon: 'settings', p: .9, size: 36, ...poses[2], values: pack(eyeIcon(flower, set, set.icons[0], .9, 36, poses[2])) });
writeFileSync(new URL('eye-frames.json', import.meta.url), '[\n' + frames.map(f => JSON.stringify(f)).join(',\n') + '\n]\n');
