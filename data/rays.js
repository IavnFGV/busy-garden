// The same as RayLines.cs and Flower.cs in src/Palisadnik.Motion/Data: rays of a drawing from its file.
(() => {
  const TAU = Math.PI * 2, FIRST = .625 - .5 / 24;
  const radial = (a, inner, outer, width, more) => ({ x: Math.sin(a) * (inner + outer) / 2, y: -Math.cos(a) * (inner + outer) / 2,
    angle: a - Math.PI / 2, half: (outer - inner) / 2, width, bend: 0, ...more });
  const ringWidth = (widths, n) => {
    if (n <= widths[0][0]) return widths[0][1];
    for (let i = 1; i < widths.length; i++) {
      const [a, b] = [widths[i - 1], widths[i]];
      if (n <= b[0]) return a[1] + (b[1] - a[1]) * ((n - a[0]) / (b[0] - a[0]));
    }
    const last = widths.at(-1);
    return last[1] * last[0] / n;
  };
  const curve = (points, box, width, hero) => {
    const p = points.map(q => q.map((v, k) => (v - box.center[k]) / box.radius)), end = p.at(-1);
    return { p: [p[0], p[2] ? p[1] : p[0].map((v, k) => (v + end[k]) / 2), end], width: width / box.radius, hero: !!hero };
  };
  const at = (p, s, t) => [0, 1].map(k => (1 - s) * (1 - t) * p[0][k] + ((1 - s) * t + s * (1 - t)) * p[1][k] + s * t * p[2][k]);
  const chord = ({ p }) => Math.sqrt((p[2][0] - p[0][0]) ** 2 + (p[2][1] - p[0][1]) ** 2);
  const ray = (c, part = 'petal') => {
    const [a, m, b] = c.p, x = (a[0] + b[0]) / 2, y = (a[1] + b[1]) / 2, angle = Math.atan2(b[1] - a[1], b[0] - a[0]);
    return { x, y, angle, half: chord(c) / 2, width: c.width, bend: (-(m[0] - x) * Math.sin(angle) + (m[1] - y) * Math.cos(angle)) / 2, part, hero: c.hero };
  };
  const unfold = (lines, box, width) => lines.flatMap(l =>
    [l.points, ...(l.mirror ? [l.points.map(([x, y]) => [2 * box.center[0] - x, y])] : [])].map(p => curve(p, box, width, l.hero)));
  const place = r => { const t = Math.atan2(r.x, -r.y) / TAU - FIRST; return +(t - Math.floor(t)).toFixed(9); };
  // Lines of any drawing, a flower or letters, as the number of rays asked for.
  window.cutLines = (lines, box, width, count) => {
    const curves = unfold(lines, box, width), n = curves.map(() => 1);
    for (let spare = count - curves.length; spare > 0; spare--) {
      let best = 0, length = 0;
      curves.forEach((c, k) => { const own = c.hero ? 0 : chord(c) / n[k]; if (own > length + 1e-9) [best, length] = [k, own]; });
      n[best]++;
    }
    return curves.flatMap((c, k) => Array.from({ length: n[k] }, (_, j) => {
      const [s, t] = [j / n[k], (j + 1) / n[k]];
      return ray({ ...c, p: [at(c.p, s, s), at(c.p, s, t), at(c.p, t, t)] });
    })).sort((a, b) => place(a) - place(b) || a.x ** 2 + a.y ** 2 - b.x ** 2 - b.y ** 2);
  };
  window.flowerRays = (f, count) => {
    const g = f.ring, s = f.stem, hero = f.hero === 'stem';
    const petals = g ? Array.from({ length: count }, (_, i) => {
      const a = TAU * g.turn + TAU * ((i + .5) / count - .5 / g.slots), crest = (.5 + .5 * Math.cos(g.crests * a)) ** g.crestPower;
      return radial(a, g.outer - (g.depth + g.crestDepth * crest), g.outer, ringWidth(g.widths, count), { part: 'petal', hero: false });
    }) : cutLines(f.lines, f.box, f.width, count);
    return [...petals, s.points ? ray(curve(s.points, f.box, s.width ?? f.width, hero), 'stem') : radial(TAU * s.turn, s.from, s.to, s.width, { part: 'stem', hero })];
  };
  window.flowerIcon = (f, size) => { const i = f.icons.find(x => size <= x.upTo) ?? f.icons.at(-1); return unfold(i.lines, i.box, i.width).map(c => ray(c)); };
  // The same as Letters.cs: the lines of a word, its box and length. Hero is [letter, stroke] from 0.
  window.letterWord = (L, text, hero) => {
    const by = {}, lines = []; let x = 0, before = null;
    for (const k of L.kerning) for (const c of k.second) by[k.first + c] = k.by;
    [...text].forEach((c, i) => {
      if (c === ' ') { x += L.space; before = null; return; }
      c = L.same[c] ?? c;
      const g = L.glyphs[c] ?? (() => { throw Error(`letters.json: ${c}`); })();
      x += (by[before + c] ?? 0) + g.sides[0];
      let stroke = -1, end = null;
      for (const l of g.lines) {
        if (!end || end[0] !== l.points[0][0] || end[1] !== l.points[0][1]) stroke++;
        end = l.points.at(-1);
        lines.push({ points: l.points.map(p => [p[0] + x, p[1]]), hero: !!hero && hero[0] === i && hero[1] === stroke });
      }
      x += g.width + g.sides[1]; before = c;
    });
    const half = (L.base - L.cap + L.stroke) / 2;
    return { lines, length: x / half, box: { center: [x / 2, (L.cap + L.base) / 2], radius: half }, width: L.stroke };
  };
  window.wordRays = (w, count) => count ? cutLines(w.lines, w.box, w.width, count) : unfold(w.lines, w.box, w.width).map(c => ray(c));
  // The same as Icons.cs: 48 rays of an icon and its hero.
  window.iconRays = (set, icon) => {
    const box = icon.box ?? set.box, k = box.radius, width = set.width / set.box.radius;
    const pen = hero => ({ width: hero ? width * set.heroScale : width, bend: 0, part: hero ? 'stem' : 'petal', hero });
    if (icon.rays) return icon.rays.map(([x, y, a, half], i) => ({ x: (x - box.center[0]) / k, y: (y - box.center[1]) / k, angle: a - Math.PI / 2, half: half / k, ...pen(i === 48) }));
    const straight = p => p.length === 2 ? [p] : Array.from({ length: 8 }, (_, i) => [i / 8, (i + 1) / 8].map(t => [0, 1].map(j => (1 - t) ** 2 * p[0][j] + 2 * t * (1 - t) * p[1][j] + t * t * p[2][j])));
    const long = ([a, b]) => Math.hypot(b[0] - a[0], b[1] - a[1]);
    const one = ([a, b], t, half, hero) => ({ x: (a[0] + (b[0] - a[0]) * t - box.center[0]) / k, y: (a[1] + (b[1] - a[1]) * t - box.center[1]) / k,
      angle: Math.atan2(b[1] - a[1], b[0] - a[0]), half, ...pen(hero) });
    const pieces = icon.lines.filter(l => !l.hero).flatMap(l => [l.points, ...(l.mirror ? [l.points.map(([x, y]) => [2 * box.center[0] - x, y])] : [])]).flatMap(straight);
    const total = pieces.reduce((sum, p) => sum + long(p), 0), hero = icon.lines.find(l => l.hero).points;
    return [...Array.from({ length: 48 }, (_, i) => {
      let at = (i + .5) / 48 * total, n = 0;
      while (n < pieces.length - 1 && at > long(pieces[n])) at -= long(pieces[n++]);
      return one(pieces[n], Math.min(1, at / long(pieces[n])), (icon.dash ?? set.dash) / set.box.radius, false);
    }), one(hero, .5, long(hero) / 2 / k, true)];
  };
  // An SVG path of one ray.
  window.rayPath = r => {
    const c = Math.cos(r.angle), s = Math.sin(r.angle), f = v => v.toFixed(4);
    return `M${f(r.x - c * r.half)} ${f(r.y - s * r.half)}Q${f(r.x - 2 * r.bend * s)} ${f(r.y + 2 * r.bend * c)} ${f(r.x + c * r.half)} ${f(r.y + s * r.half)}`;
  };
  // A ray on its way. It has no head, so it turns a quarter at most; turned over, it bends to the other side.
  window.rayBlend = (a, b, p) => {
    const d = b.angle - a.angle, turn = ((d + Math.PI / 2) % Math.PI + Math.PI) % Math.PI - Math.PI / 2;
    const side = Math.cos(d - turn) < 0 ? -1 : 1, mix = (u, v) => u + (v - u) * p, out = { ...b, angle: a.angle + turn * p, bend: mix(a.bend, side * b.bend) };
    for (const k of ['x', 'y', 'half', 'width']) out[k] = mix(a[k], b[k]);
    return out;
  };
})();
