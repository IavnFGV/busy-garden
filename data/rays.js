// The same as RayLines.cs and Flower.cs in src/BusyGarden.Motion/Data: rays of a drawing from its file.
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
  const curve = (points, box, width, hero, corner) => {
    const p = points.map(q => q.map((v, k) => (v - box.center[k]) / box.radius)), end = p.at(-1);
    return { p: [p[0], p[2] ? p[1] : p[0].map((v, k) => (v + end[k]) / 2), end], width: width / box.radius, hero: !!hero, corner };
  };
  const at = (p, s, t) => [0, 1].map(k => (1 - s) * (1 - t) * p[0][k] + ((1 - s) * t + s * (1 - t)) * p[1][k] + s * t * p[2][k]);
  const chord = ({ p }) => Math.sqrt((p[2][0] - p[0][0]) ** 2 + (p[2][1] - p[0][1]) ** 2);
  const ray = (c, part = 'petal') => {
    const [a, m, b] = c.p, x = (a[0] + b[0]) / 2, y = (a[1] + b[1]) / 2, angle = Math.atan2(b[1] - a[1], b[0] - a[0]);
    const across = -(m[0] - x) * Math.sin(angle) + (m[1] - y) * Math.cos(angle), one = { x, y, angle, half: chord(c) / 2, width: c.width, bend: c.corner ? 0 : across / 2, part, hero: c.hero };
    return c.corner ? { ...one, along: (m[0] - x) * Math.cos(angle) + (m[1] - y) * Math.sin(angle), across } : one;
  };
  const unfold = (lines, box, width) => lines.flatMap(l =>
    [l.points, ...(l.mirror ? [l.points.map(([x, y]) => [2 * box.center[0] - x, y])] : [])].map(p => curve(p, box, l.width ?? width, l.hero, l.corner)));
  const place = r => { const t = Math.atan2(r.x, -r.y) / TAU - FIRST; return +(t - Math.floor(t)).toFixed(9); };
  // Lines of any drawing, a flower or an icon, as the number of rays asked for.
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
  // Petals of veins, the same as Petals.cs. A pose is { open, swing, lean }: open 0 is the bud, 1 the flower.
  const smooth = t => { t = Math.min(1, Math.max(0, t)); return t * t * (3 - 2 * t); }, blend = (a, b, p) => a + (b - a) * p, REST = { open: 1 };
  const quad = p => p.length === 2 ? t => [0, 1].map(k => blend(p[0][k], p[1][k], t)) : t => [0, 1].map(k => (1 - t) ** 2 * p[0][k] + 2 * (1 - t) * t * p[1][k] + t * t * p[2][k]);
  const between = (keys, u) => {
    const x = u * (keys.length - 1), i = Math.min(Math.max(Math.trunc(x), 0), keys.length - 2), t = x - i, b = keys[i], c = keys[i + 1];
    return b.map((v, k) => {
      const a = i > 0 ? keys[i - 1][k] : 2 * v - c[k], d = i + 2 < keys.length ? keys[i + 2][k] : 2 * c[k] - v;
      return .5 * (2 * v + (c[k] - a) * t + (2 * a - 5 * v + 4 * c[k] - d) * t * t + (3 * v - a - 3 * c[k] + d) * t ** 3);
    });
  };
  const turned = (way, box, side) => side < 0 ? way : t => { const [x, y] = way(t); return [2 * box.center[0] - x, y]; };
  const drawn = (lines, box, width) => lines.flatMap(l => (l.mirror ? [-1, 1] : [-1]).map(side => {
    const open = turned(quad(l.points), box, side);
    return { open, shut: l.bud ? turned(quad(l.bud), box, side) : open, part: l.part ?? 'dome', side, hero: !!l.hero, still: !l.bud, width: width(l), folded: 1 };
  }));
  const veins = (f, count) => {
    const step = f.steps.findLast(s => s.rays <= count) ?? f.steps[0], o = f.opens;
    return [...f.petals.flatMap((petal, k) => {
      const n = step.veins[k], first = petal.middle ? 0 : 1;
      return Array.from({ length: n + 1 - first }, (_, i) => i + first).flatMap(j => {
        const u = petal.middle ? j / n : n === 1 ? 0 : (j - 1) / (n - 1);
        const p = between(petal.veins.map(v => v.flat()), u), bud = between(petal.bud, u);
        const open = t => [0, 1].map(k => (1 - t) ** 3 * p[k] + 3 * (1 - t) ** 2 * t * p[2 + k] + 3 * (1 - t) * t * t * p[4 + k] + t ** 3 * p[6 + k]);
        const shut = t => { const v = blend(bud[1], bud[2], t); return [o.bud[0] - bud[0] * Math.sin(Math.PI * v ** .8), o.bud[1] - o.height * v]; };
        return (petal.middle && j === 0 ? [-1] : [-1, 1]).map(side => ({ open: turned(open, f.box, side), shut: turned(shut, f.box, side), part: petal.part, side, hero: false, still: false, width: step.width, folded: step.folded }));
      });
    }), ...drawn(f.lines ?? [], f.box, l => l.hero ? step.heroWidth : step.width)];
  };
  const posed = ({ line: l, s, t }, o, box, pose) => {
    const p = pose.open, share = p >= 1 ? 1 : smooth(l.part === 'side' ? p / .82 : l.part === 'front' ? (p - .12) / .8 : (p - .2) / .8);
    const spot = t => {
      const to = l.open(t), lean = l.hero ? 0 : (pose.lean ?? 0) * t, swing = l.part === 'side' && !l.hero ? (pose.swing ?? 0) * l.side : 0;
      if (l.still || share >= 1 && !lean && !swing) return to;
      const from = l.shut(t), [bx, by, fx, fy] = [from[0] - o.bud[0], from[1] - o.bud[1], to[0] - o.throat[0], to[1] - o.throat[1]];
      const [tx, ty] = [0, 1].map(k => blend(o.bud[k], o.throat[k], smooth(p)));
      if (l.hero || l.part === 'front') return [tx + blend(bx, fx, share) - lean * .175 * box.radius, ty + blend(by, fy, share)];
      const turn = blend(Math.atan2(bx, -by), Math.atan2(fx, -fy), share) + swing + lean, far = blend(Math.hypot(bx, by), Math.hypot(fx, fy), share);
      return [tx + far * Math.sin(turn), ty - far * Math.cos(turn)];
    };
    const [a, m, b] = [s, (s + t) / 2, t].map(q => spot(q).map((v, k) => (v - box.center[k]) / box.radius)), x = (a[0] + b[0]) / 2, y = (a[1] + b[1]) / 2, angle = Math.atan2(b[1] - a[1], b[0] - a[0]);
    return { x, y, angle, half: Math.hypot(b[0] - a[0], b[1] - a[1]) / 2, width: l.width / box.radius * blend(l.folded, 1, share),
      bend: -(m[0] - x) * Math.sin(angle) + (m[1] - y) * Math.cos(angle), part: 'petal', hero: l.hero, side: l.part === 'side' && !l.hero ? l.side : 0 };
  };
  const petalRays = (f, count, pose) => {
    const lines = veins(f, count), cuts = lines.map(() => 1);
    const own = k => { const [a, b] = [lines[k].open(0), lines[k].open(1)]; return lines[k].hero ? 0 : Math.hypot(b[0] - a[0], b[1] - a[1]) / cuts[k]; };
    for (let spare = count - lines.length; spare > 0; spare--) {
      let best = 0;
      for (let k = 1; k < cuts.length; k++) if (own(k) > own(best) + 1e-9) best = k;
      cuts[best]++;
    }
    return lines.flatMap((line, k) => Array.from({ length: cuts[k] }, (_, j) => ({ line, s: j / cuts[k], t: (j + 1) / cuts[k] }))).map(piece => [piece, posed(piece, f.opens, f.box, REST)])
      .sort(([, a], [, b]) => place(a) - place(b) || a.x ** 2 + a.y ** 2 - b.x ** 2 - b.y ** 2).map(([piece]) => posed(piece, f.opens, f.box, pose));
  };
  // Petals of wedges, the same as FlowerFan.cs. The petal that is the hero is one ray, its wedges are blades told in its half lengths.
  const fanRays = (f, count) => {
    const fan = f.fan, step = fan.steps.findLast(s => s.rays <= count) ?? fan.steps[0], length = step.to - step.from;
    const wedge = (turn, k) => {
      const side = 2 * k / (step.lines - 1) - 1, from = step.from + (k % 2 ? length * fan.late : 0), to = step.to - length * fan.short * Math.abs(side) ** fan.round;
      return t => { const r = from + (to - from) * t, u = (r - step.from) / length, spread = (1 - u) ** 2 * fan.spread[0] + 2 * u * (1 - u) * fan.spread[1] + u * u * fan.spread[2], a = turn + side * spread;
        return [Math.sin(a) * r, -Math.cos(a) * r, 2 * r * spread / (step.lines - 1) * fan.ink]; };
    };
    const plain = r => t => { const l = (2 * t - 1) * r.half, h = 4 * t * (1 - t) * r.bend; return [r.x + Math.cos(r.angle) * l - Math.sin(r.angle) * h, r.y + Math.sin(r.angle) * l + Math.cos(r.angle) * h, r.width]; };
    const piece = (at, s, t) => { const [a, m, b] = [s, (s + t) / 2, t].map(at), x = (a[0] + b[0]) / 2, y = (a[1] + b[1]) / 2, angle = Math.atan2(b[1] - a[1], b[0] - a[0]);
      return { x, y, angle, half: Math.hypot(b[0] - a[0], b[1] - a[1]) / 2, width: (a[2] + b[2]) / 2, bend: -(m[0] - x) * Math.sin(angle) + (m[1] - y) * Math.cos(angle), part: 'petal', hero: false, taper: b[2] - a[2] }; };
    const each = Array.from({ length: step.lines }, (_, k) => k), turn = i => TAU * i / fan.petals;
    const lines = [...Array.from({ length: fan.petals }, (_, i) => i).filter(i => i !== fan.hero).flatMap(i => each.map(k => wedge(turn(i), k))), ...unfold(f.lines ?? [], f.box, f.width).map(c => plain(ray(c)))];
    const cuts = lines.map(() => 1), long = lines.map(at => { const [a, b] = [at(0), at(1)]; return Math.hypot(b[0] - a[0], b[1] - a[1]); });
    for (let spare = count - lines.length; spare > 0; spare--) {
      let best = 0;
      for (let k = 1; k < cuts.length; k++) if (long[k] / cuts[k] > long[best] / cuts[best] + 1e-9) best = k;
      cuts[best]++;
    }
    const petals = lines.flatMap((at, k) => Array.from({ length: cuts[k] }, (_, j) => piece(at, j / cuts[k], (j + 1) / cuts[k]))).sort((a, b) => place(a) - place(b) || a.x ** 2 + a.y ** 2 - b.x ** 2 - b.y ** 2);
    const a = turn(fan.hero), middle = (step.from + step.to) / 2, half = length / 2;
    const blades = each.map(k => wedge(Math.PI / 2, k)).map(at => piece(t => { const [x, y, w] = at(t); return [(x - middle) / half, y / half, w / half]; }, 0, 1));
    return [...petals, { x: Math.sin(a) * middle, y: -Math.cos(a) * middle, angle: a - Math.PI / 2, half, width: blades[Math.floor(step.lines / 2)].width * half, bend: 0, part: 'stem', hero: true, taper: 0, fan: 1, blades }];
  };
  // A head of seeds with petals of rays, the same as FlowerSeeds.cs. All the seeds are one ray, the hero, and each is its blade.
  const seedRays = (f, count) => {
    const h = f.seeds, step = h.steps.findLast(s => s.rays <= count) ?? h.steps[0], [x, y] = h.center.map((v, k) => (v - f.box.center[k]) / f.box.radius), r = h.radius / f.box.radius;
    const spot = ([a, q]) => [x + Math.sin(a) * q * r, y - Math.cos(a) * q * r], n = step.petals, wide = h.spread * Math.PI / n, width = step.width * f.box.radius * r;
    const way = (from, pull, to) => { const p = [from, pull, to].filter(Boolean).map(spot); return curve(p, { center: [0, 0], radius: 1 }, step.width * r); }, each = Array.from({ length: n }, (_, i) => i);
    const lines = [...(step.back ? each.map(i => way([(i + .5) * TAU / n, h.behind[0]], null, [(i + .5) * TAU / n, h.behind[1]])) : []),
      ...each.flatMap(i => Array.from({ length: step.lines }, (_, k) => { const side = 2 * k / (step.lines - 1) - 1, a = i * TAU / n, far = Math.abs(side) ** 1.5;
        return way([a + side * wide * .66, h.from + .04 * far], [a + side * wide * 1.25, (h.from + h.to) / 2], [a + side * wide * .62, h.to - .2 * far]); })), ...unfold(f.lines ?? [], f.box, f.width)];
    const cuts = lines.map(() => 1), long = lines.map(chord);
    for (let spare = count - lines.length; spare > 0; spare--) {
      let best = 0;
      for (let k = 1; k < cuts.length; k++) if (long[k] / cuts[k] > long[best] / cuts[best] + 1e-9) best = k;
      cuts[best]++;
    }
    const petals = lines.flatMap((c, k) => Array.from({ length: cuts[k] }, (_, j) => { const [s, t] = [j / cuts[k], (j + 1) / cuts[k]]; return ray({ ...c, p: [at(c.p, s, s), at(c.p, s, t), at(c.p, t, t)] }); }))
      .sort((a, b) => place(a) - place(b) || a.x ** 2 + a.y ** 2 - b.x ** 2 - b.y ** 2);
    const one = 1 / Math.sqrt(step.seeds), blades = Array.from({ length: step.seeds }, (_, k) => { const far = Math.sqrt((k + .5) / step.seeds), a = k * Math.PI * (3 - Math.sqrt(5)), lies = a - Math.PI / 2;
      return { x: Math.sin(a) * far, y: -Math.cos(a) * far, angle: lies - Math.PI * Math.round(lies / Math.PI), half: h.long * one, width: h.thick * one, bend: 0, taper: 0 }; });
    return [...petals, { x, y, angle: 0, half: h.disk * r, width: h.thick * one * h.disk * r, bend: 0, part: 'stem', hero: true, taper: 0, fan: 1, blades }];
  };
  window.flowerCount = (f, size) => f.seeds ? (f.seeds.steps.find(s => size <= s.upTo) ?? f.seeds.steps.at(-1)).rays : f.fan ? (f.fan.steps.find(s => size <= s.upTo) ?? f.fan.steps.at(-1)).rays : f.steps ? (f.steps.find(s => size <= s.upTo) ?? f.steps.at(-1)).rays : 48;
  window.flowerRays = (f, count, pose = REST) => {
    if (f.fan) return fanRays(f, count);
    if (f.seeds) return seedRays(f, count);
    const g = f.ring, s = f.stem, hero = f.hero === 'stem';
    const petals = g ? Array.from({ length: count }, (_, i) => {
      const a = TAU * g.turn + TAU * ((i + .5) / count - .5 / g.slots), crest = (.5 + .5 * Math.cos(g.crests * a)) ** g.crestPower;
      return radial(a, g.outer - (g.depth + g.crestDepth * crest), g.outer, ringWidth(g.widths, count), { part: 'petal', hero: false });
    }) : f.petals ? petalRays(f, count, pose) : cutLines(f.lines, f.box, f.width, count);
    return [...petals, s.points ? ray(curve(s.points, f.box, s.width ?? f.width, hero), 'stem') : radial(TAU * s.turn, s.from, s.to, s.width, { part: 'stem', hero })];
  };
  // A flower with a fan or seeds has its own drawing for every size, so its icons are only for the smallest ones.
  window.flowerIcon = (f, size, pose = REST) => { if ((f.fan || f.seeds) && size > f.icons.at(-1).upTo) return flowerRays(f, flowerCount(f, size)); const i = f.icons.find(x => size <= x.upTo) ?? f.icons.at(-1);
    if (i.opens && pose !== REST) return drawn(i.lines, i.box, () => i.width).map(line => posed({ line, s: 0, t: 1 }, i.opens, i.box, pose));
    return unfold(i.lines, i.box, i.width).map(c => ray(c)); };
  // The same as Icons.cs: the rays of an icon and its hero. The flower says how many: f.iconRays ?? 48.
  window.iconRays = (set, icon, count = 48) => {
    const box = icon.box ?? set.box, k = box.radius, width = set.width / set.box.radius;
    const pen = hero => ({ width: hero ? width * set.heroScale : width, bend: 0, part: hero ? 'stem' : 'petal', hero });
    if (count > 48) {
      const all = cutLines(icon.lines, box, set.width * k / set.box.radius, count + 1), hero = all.find(r => r.hero);
      return [...all.filter(r => !r.hero), { ...hero, width: hero.width * set.heroScale, part: 'stem' }];
    }
    if (icon.rays) return icon.rays.map(([x, y, a, half], i) => ({ x: (x - box.center[0]) / k, y: (y - box.center[1]) / k, angle: a - Math.PI / 2, half: half / k, ...pen(i === 48) }));
    const straight = p => p.length === 2 ? [p] : Array.from({ length: 8 }, (_, i) => [i / 8, (i + 1) / 8].map(t => [0, 1].map(j => (1 - t) ** 2 * p[0][j] + 2 * t * (1 - t) * p[1][j] + t * t * p[2][j])));
    const long = ([a, b]) => Math.hypot(b[0] - a[0], b[1] - a[1]);
    const one = ([a, b, w], t, half, hero) => ({ x: (a[0] + (b[0] - a[0]) * t - box.center[0]) / k, y: (a[1] + (b[1] - a[1]) * t - box.center[1]) / k,
      angle: Math.atan2(b[1] - a[1], b[0] - a[0]), half, ...pen(hero), ...(w && { width: w / k }) });
    const pieces = icon.lines.filter(l => !l.hero).flatMap(l => [l.points, ...(l.mirror ? [l.points.map(([x, y]) => [2 * box.center[0] - x, y])] : [])].flatMap(straight).map(p => [...p, l.width]));
    const total = pieces.reduce((sum, p) => sum + long(p), 0), hero = cutLines(icon.lines.filter(l => l.hero), box, width * k, 1)[0];
    return [...Array.from({ length: 48 }, (_, i) => {
      let at = (i + .5) / 48 * total, n = 0;
      while (n < pieces.length - 1 && at > long(pieces[n])) at -= long(pieces[n++]);
      return one(pieces[n], Math.min(1, at / long(pieces[n])), (icon.dash ?? set.dash) / set.box.radius, false);
    }), { ...hero, width: hero.width * set.heroScale, part: 'stem' }];
  };
  // An SVG path of one ray.
  window.rayPath = r => {
    const c = Math.cos(r.angle), s = Math.sin(r.angle), f = v => v.toFixed(4);
    if (r.across) return `M${f(r.x - c * r.half)} ${f(r.y - s * r.half)}L${f(r.x + c * r.along - s * r.across)} ${f(r.y + s * r.along + c * r.across)} ${f(r.x + c * r.half)} ${f(r.y + s * r.half)}`;
    return `M${f(r.x - c * r.half)} ${f(r.y - s * r.half)}Q${f(r.x - 2 * r.bend * s)} ${f(r.y + 2 * r.bend * c)} ${f(r.x + c * r.half)} ${f(r.y + s * r.half)}`;
  };
  // The outlines of a wedge or a fan, the same as RayShape.cs: all of them are one shape, filled where any of them is.
  const ribbon = (way, angle) => {
    const last = way.length - 1, to = i => { const a = way[Math.max(0, i - 1)], b = way[Math.min(last, i + 1)], x = b[0] - a[0], y = b[1] - a[1]; return Math.abs(x) + Math.abs(y) < 1e-12 ? angle : Math.atan2(y, x); };
    const side = (i, turn) => [way[i][0] + Math.cos(to(i) + turn) * way[i][2] / 2, way[i][1] + Math.sin(to(i) + turn) * way[i][2] / 2], cap = (i, turn) => [1, 2, 3, 4, 5].map(j => side(i, Math.PI * j / 6 + turn));
    return [...way.map((_, i) => side(i, -Math.PI / 2)), ...cap(last, -Math.PI / 2), ...way.map((_, i) => side(last - i, Math.PI / 2)), ...cap(0, Math.PI / 2)];
  };
  const ribbons = (r, least) => {
    const c = Math.cos(r.angle), s = Math.sin(r.angle), at = (t, l, h) => [r.x + c * l - s * h, r.y + s * l + c * h, Math.max(least, r.width + (r.taper ?? 0) * (t - .5))];
    if (r.along || r.across) { const m = at(.5, r.along ?? 0, r.across ?? 0); return [ribbon([at(0, -r.half, 0), m], r.angle), ribbon([m, at(1, r.half, 0)], r.angle)]; }
    return [ribbon(Array.from({ length: 9 }, (_, i) => i / 8).map(t => at(t, (2 * t - 1) * r.half, 4 * t * (1 - t) * r.bend)), r.angle)];
  };
  window.rayShape = (r, least = 0) => {
    if (!r.fan) return ribbons(r, least);
    const open = Math.abs(r.fan), side = r.fan < 0 ? -1 : 1, k = r.half, c = Math.cos(r.angle), s = Math.sin(r.angle), mix = (line, own) => line + (own * k - line) * open;
    return r.blades.flatMap(b => { const x = open * side * b.x * k, y = open * side * b.y * k;
      return ribbons({ x: r.x + c * x - s * y, y: r.y + s * x + c * y, angle: r.angle + b.angle * open, half: mix(r.half, b.half), width: mix(r.width, b.width), bend: mix(r.bend, side * b.bend),
        along: (r.along ?? 0) * (1 - open), across: (r.across ?? 0) * (1 - open), taper: mix(r.taper ?? 0, side * b.taper) }, least); });
  };
  // Any ray as SVG: a line of one width is a stroke, a wedge or a fan is a filled shape.
  window.raySvg = (r, paint) => r.taper || r.fan ? `<path d="${rayShape(r).map(p => 'M' + p.map(q => q.map(v => v.toFixed(4)).join(' ')).join('L') + 'Z').join('')}" fill="${paint}"/>`
    : `<path d="${rayPath(r)}" fill="none" stroke="${paint}" stroke-width="${r.width}" stroke-linecap="round"/>`;
  // A ray on its way. It has no head, so it turns a quarter at most; turned over, it bends to the other side.
  window.rayBlend = (a, b, p) => {
    const d = b.angle - a.angle, turn = ((d + Math.PI / 2) % Math.PI + Math.PI) % Math.PI - Math.PI / 2;
    const side = Math.cos(d - turn) < 0 ? -1 : 1, mix = (u, v) => u + (v - u) * p, out = { ...b, angle: a.angle + turn * p, bend: mix(a.bend, side * b.bend) };
    for (const k of ['x', 'y', 'half', 'width']) out[k] = mix(a[k], b[k]);
    for (const k of ['along', 'across']) out[k] = mix(a[k] ?? 0, side * (b[k] ?? 0));
    if (a.taper || b.taper || a.fan || b.fan) {
      for (const k of ['taper', 'fan']) out[k] = mix(a[k] ?? 0, side * (b[k] ?? 0));
      out.blades = b.blades ?? a.blades;
    }
    return out;
  };
  // The same as Eye.cs: a flower with two heroes, a yellow eye and one lid over it. A pose is { open, x, y }: open 1 is the eye at rest, x and y from -1 to 1 are where it looks.
  // A picture is chains of points in the units of the flower; reach is half of the side of its square.
  const CALM = { open: 1, x: 0, y: 0 }, STEPS = 16, PIECES = 13, mixed = (a, b, p) => a.map((v, k) => blend(v, b[k], p));
  const far = (a, b) => Math.sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1])), clamp = v => Math.min(1, Math.max(0, v));
  const sampled = (q, n) => { const at = quad(q); return Array.from({ length: n + 1 }, (_, i) => at(i / n)); };
  const chop = (q, n) => { const p = sampled(q, n); return p.slice(1).map((b, i) => [p[i], b]); };
  const along = chain => Array.from({ length: STEPS + 1 }, (_, i) => { const t = i / STEPS * chain.length, k = Math.min(chain.length - 1, Math.floor(t)); return quad(chain[k])(t - k); });
  const eyeShape = (f, at, { open: lids, x, y }) => {
    const all = f.eye.drowsy, low = at.drowsy ?? all, open = low === all ? lids : lids <= all ? lids * low / all : low + (lids - all) * (1 - low) / (1 - all);
    const k = 1 / f.box.radius, peak = blend(at.spot + 1, 3 - at.top, open), edge = 36 * open * (1 - open), more = at.spot - at.pupil - 3;
    const lid = sampled([[-at.half * k, (at.y + edge) * k], [0, (at.y + 2 * peak - edge) * k], [at.half * k, (at.y + edge) * k]], STEPS);
    return { spot: [x * 3 * k, (at.y + y * 3) * k, at.spot * k], pupil: [x * (3 + more) * k, (at.y + y * (3 + more * .8)) * k, at.pupil * k], lid };
  };
  // The eye is seen only below the lid. On the way to an icon this edge goes up and lets the eye out.
  const veil = (lid, up) => [[-3, lid[0][1] - up], ...lid.map(([x, y]) => [x, y - up]), [3, lid.at(-1)[1] - up], [3, 3], [-3, 3]];
  const rim = f => { const c = f.box.center, own = f.lines.filter(l => !l.hero).map(l => l.points), other = own.toReversed().map(l => l.toReversed().map(([x, y]) => [2 * c[0] - x, y]));
    return [...own, ...other].flatMap(l => chop(l.map(q => q.map((v, k) => (v - c[k]) / f.box.radius)), PIECES)); };
  const chains = pieces => { const all = []; for (const [a, b] of pieces) { if (!all.length || far(a, all.at(-1).at(-1)) > .002) all.push([a]); all.at(-1).push(b); } return all; };
  const pen = (f, at, size) => f.eye.pen * at.reach * 2 / size;
  window.eyePicture = (f, size, pose = CALM) => {
    const at = f.eye.sizes.find(s => size <= s.upTo) ?? f.eye.sizes.at(-1), e = eyeShape(f, at, pose);
    const thick = at.drawing === 'rim' ? Math.max(at.width / f.box.radius, pen(f, at, size)) : at.width / f.box.radius, one = r => sampled([[-1, 0], [0, 2 * r.bend], [1, 0]].map(([a, b]) =>
      [r.x + Math.cos(r.angle) * a * r.half - Math.sin(r.angle) * b, r.y + Math.sin(r.angle) * a * r.half + Math.cos(r.angle) * b]), 2);
    const icon = f.icons.find(i => size <= i.upTo) ?? f.icons.at(-1);
    const lines = at.drawing === 'rim' ? chains(rim(f)).map(points => ({ points, width: thick })) : at.drawing === 'veins' ? flowerRays(f, f.steps.at(-1).rays).filter(r => !r.hero && r.part !== 'stem').map(r => ({ points: one(r), width: r.width }))
      : icon.lines.filter(l => !l.hero).flatMap(l => [l.points, ...(l.mirror ? [l.points.map(([x, y]) => [2 * icon.box.center[0] - x, y])] : [])])
        .map(l => ({ points: sampled(l.map(q => q.map((v, k) => (v - icon.box.center[k]) / icon.box.radius)), STEPS), width: icon.width / icon.box.radius }));
    return { reach: at.reach, share: 1, lines, gold: { spot: e.spot, hole: [...e.pupil.slice(0, 2), 0] }, pupil: e.pupil, dark: 1, lid: { points: e.lid, width: thick }, veil: veil(e.lid, 0) };
  };
  // How an icon falls apart: the ring or the hero of the icon is the eye, one line is the lid, the rest becomes the edge of the petals.
  const parts = (f, set, icon) => {
    const box = icon.box ?? set.box, c = box.center, to = q => q.map((v, k) => (v - c[k]) / box.radius), edge = rim(f), hero = icon.lines.find(l => l.hero);
    const all = icon.lines.filter(l => !l.hero).flatMap(l => [l.points, ...(l.mirror ? [l.points.map(([x, y]) => [2 * c[0] - x, y])] : [])]);
    const long = l => far(l[0], l.at(-1)), straight = all.filter(l => l.length === 2);
    const own = f.eye.icons[icon.id] ?? { lid: [(straight.length ? straight : all).reduce((a, b) => long(b) > long(a) + 1e-9 ? b : a)] }, lid = along(own.lid), ring = own.ring;
    const beside = q => lid.slice(1).some((b, i) => { const a = lid[i], d = far(a, b), t = d ? clamp(((q[0] - a[0]) * (b[0] - a[0]) + (q[1] - a[1]) * (b[1] - a[1])) / (d * d)) : 0; return far(q, mixed(a, b, t)) < .01; });
    const taken = l => { const p = sampled(l, 4); return p.every(beside) || !!ring && p.every(q => far(q, ring) < ring[2] + .01); };
    const left = own.lines ?? [...all, ...(ring ? [hero.points] : [])].filter(l => !taken(l)), hidden = !left.length, middle = ring ?? [...mixed(hero.points[0], hero.points.at(-1), .5), .02];
    const around = Array.from({ length: STEPS + 1 }, (_, i) => [middle[0] + middle[2] * Math.cos(i * TAU / STEPS), middle[1] + middle[2] * Math.sin(i * TAU / STEPS)]);
    const lines = (hidden ? around.slice(1).map((b, i) => [around[i], b]) : left).map(l => l.map(to)), total = lines.reduce((sum, l) => sum + long(l), 0);
    let done = 0, given = 0, best = Infinity, body;
    const thread = lines.flatMap(l => { done += long(l); const upTo = Math.floor(done / total * edge.length + .5), n = upTo - given; given = upTo; return n ? chop(l, n) : []; });
    // The start and the direction are those of the shortest way to the petals.
    for (const way of [thread, thread.toReversed().map(([a, b]) => [b, a])]) for (let shift = 0; shift < edge.length; shift++) {
      let sum = 0;
      for (let i = 0; i < edge.length; i += 2) { const a = way[(i + shift) % edge.length][0], b = edge[i][0]; sum += (a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]); }
      if (sum < best - 1e-9) [best, body] = [sum, edge.map((_, i) => way[(i + shift) % edge.length])];
    }
    const dashes = (own.dashes ?? []).map(l => { const from = l.map(to), near = edge.map(q => q[0]).reduce((a, b) => far(b, from[0]) < far(a, from[0]) - 1e-9 ? b : a); return [from, [near, near]]; });
    const thick = icon.lines.find(l => !l.hero && l.width)?.width;
    return { edge, body, hidden, dashes, ring: ring && [...to(ring.slice(0, 2)), ring[2] / box.radius], line: iconRays(set, icon, 216).at(-1), lid: lid.map(to), width: thick ? thick / box.radius : set.width / set.box.radius, thick: !!thick };
  };
  const known = new WeakMap();
  // From the icon at 0 to the flower at 1, already through an ease.
  window.eyeIcon = (f, set, icon, p, size, pose = CALM) => {
    if (!known.has(icon)) known.set(icon, parts(f, set, icon));
    const own = known.get(icon), at = f.eye.sizes.find(s => s.drawing === 'rim'), e = eyeShape(f, at, pose), least = pen(f, at, size);
    const thin = Math.max(own.width, least), full = Math.max(at.width / f.box.radius, least), width = blend(thin, full, p), gold = own.thick ? Math.max(own.line.width, least) : thin * f.eye.heroScale;
    const between = ([a, b], [c, d], p) => [mixed(a, c, p), mixed(b, d, p)], out = { reach: at.reach, share: p, dark: 1 };
    out.lines = [...(own.hidden && p <= 0 ? [] : chains(own.body.map((q, i) => between(q, own.edge[i], p))).map(points => ({ points, width }))),
      ...(p < .8 ? own.dashes.map(([a, b]) => ({ points: between(a, b, p / .8), width: thin })) : [])];
    if (own.ring) {
      const [x, y, r] = own.ring, hole = [blend(x, e.pupil[0], p), blend(y, e.pupil[1], p), blend(Math.max(0, r - gold / 2), e.pupil[2], p)];
      out.gold = { spot: [blend(x, e.spot[0], p), blend(y, e.spot[1], p), blend(r + gold / 2, e.spot[2], p)], hole };
      out.pupil = [hole[0], hole[1], Math.min(hole[2], e.pupil[2] * Math.min(1, p / .6) + (p > .6 ? hole[2] * (p - .6) : 0))];
      out.dark = clamp(p * 2 - .8);
    } else {
      const h = rayBlend({ ...own.line, width: gold }, { x: e.spot[0], y: e.spot[1], angle: own.line.angle, half: .0005, width: e.spot[2] * 2, bend: 0 }, p), seen = Math.max(0, (p - .4) / .6);
      const spot = (a, b) => [h.x + Math.cos(h.angle) * a - Math.sin(h.angle) * b, h.y + Math.sin(h.angle) * a + Math.cos(h.angle) * b];
      out.gold = { line: { points: [spot(-h.half, 0), spot(h.along, h.across), spot(h.half, 0)], width: h.width } };
      out.pupil = [blend(h.x, e.pupil[0], seen), blend(h.y, e.pupil[1], seen), Math.min(h.width / 2, e.pupil[2]) * seen];
    }
    out.lid = { points: own.lid.map((q, i) => mixed(q, e.lid[i], p)), width };
    out.veil = veil(e.lid, 4 * (1 - p));
    return out;
  };
  // Keys of a life: [share of the time, open, x, y].
  window.eyeLife = (keys, t) => {
    let i = 0;
    while (i < keys.length - 2 && t > keys[i + 1][0]) i++;
    const [a, b] = [keys[i], keys[i + 1]], [open, x, y] = mixed(a.slice(1), b.slice(1), smooth((t - a[0]) / (b[0] - a[0])));
    return { open, x, y };
  };
  let clips = 0;
  // Colors: first and second of the program, hero, ink of the text, pupil; turn is in degrees.
  window.eyeSvg = (picture, size, colors, turn = 0) => {
    const { reach: r, share, lines, gold, pupil, dark, lid } = picture, id = 'eye' + clips++, f = v => v.toFixed(4), way = p => 'M' + p.map(q => q.map(f).join(' ')).join('L');
    const parse = c => [1, 3, 5].map(i => parseInt(c.slice(i, i + 2), 16)), tint = (a, b, p) => `rgb(${mixed(parse(a), parse(b), p).map(Math.round).join()})`;
    const line = (l, paint) => `<path d="${way(l.points)}" fill="none" stroke="${paint}" stroke-width="${f(l.width)}" stroke-linecap="round" stroke-linejoin="round"/>`;
    const round = ([x, y, r]) => r > 0 ? `M${f(x - r)} ${f(y)}a${f(r)} ${f(r)} 0 1 0 ${f(2 * r)} 0a${f(r)} ${f(r)} 0 1 0 ${f(-2 * r)} 0Z` : '';
    return `<svg aria-hidden="true" width="${size}" height="${size}" viewBox="${-r} ${-r} ${2 * r} ${2 * r}"><defs><linearGradient id="${id}" gradientUnits="userSpaceOnUse" x1="-1" y1="0" x2="1" y2="0"><stop stop-color="${tint(colors.ink, colors.first, share)}"/><stop offset="1" stop-color="${tint(colors.ink, colors.second, share)}"/></linearGradient>` +
      `<clipPath id="${id}c"><path d="${way(picture.veil)}Z"/></clipPath></defs><g transform="rotate(${f(turn)})">${lines.map(l => line(l, `url(#${id})`)).join('')}<g clip-path="url(#${id}c)">` +
      (gold.line ? line(gold.line, colors.hero) : `<path fill-rule="evenodd" fill="${colors.hero}" d="${round(gold.spot)}${round(gold.hole)}"/>`) +
      (pupil[2] > 0 ? `<path fill="${tint(colors.ink, colors.pupil, dark)}" d="${round(pupil)}"/>` : '') + `</g>${line(lid, `url(#${id})`)}</g></svg>`;
  };
})();
