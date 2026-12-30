// 動作圖產生器：node sprites.mjs → dist/wolf.sprites（給爪爪鼠標用）與 dist/actions.png（總覽）
// 每個姿勢重新生成身體，頭部共用；再用無視窗的 Edge 拍成透明小圖。
import fs from 'node:fs';
import { createHash } from 'node:crypto';
import { Worker, isMainThread, parentPort, workerData } from 'node:worker_threads';
import { STAND, pose, head, headPaint, noseF, mesh, join, eyes, lights, closed, crossed, HEADBOX, NOSEBOX } from './shape.mjs';

const CELL = +process.env.CELL || 0.036, { sin, cos, PI, max } = Math;
const H = (at, yaw = 0.4, pitch = 0, roll = 0) => ({ at, yaw, pitch, roll });
const both = f => [f(1), f(-1)];

// ---------- 姿勢 ----------
const wave = t => [[0, 0.30, -0.80], [0, 0.16, -1.22], [0.22 * t, 0.52, -1.50], [0.42 * t, 0.98, -1.34]]; // 坐著搖尾巴
const sit = (tail = 0, more = {}) => ({
  th: 0.82, hip: [0, 0.44, -0.45], ground: true, soft: 0.10,
  legs: [...both(s => ({ H: [s * 0.27, 0.68, 0.06], A: [s * 0.235, 0.14, 0.17], r: 0.165 })), ...both(s => ({ H: [s * 0.36, 0.24, -0.28], A: [s * 0.41, 0.14, 0.02], r: 0.17 }))],
  thighs: both(s => ({ c: [s * 0.33, 0.33, -0.33], r: [0.19, 0.30, 0.31] })),
  tail: wave(tail), head: H([0, 1.12, -0.02]), ...more,
});
const walk = q => {
  const leg = (s, z, o) => { const a = q + o, f = sin(a), up = max(0, cos(a)); return { H: [s * 0.30, 0.56, z - 0.02], A: [s * 0.30, 0.14 + 0.13 * up, z + 0.23 * f], ph: 0.35 * f * (up > 0 ? 1 : 0.35) - 0.25 * up }; };
  const bob = 0.02 * cos(2 * q);
  return { ...STAND, stand: false, hip: [0, 0.79 + bob, -0.55], th: 0.02 * sin(2 * q), soft: 0.12,
    legs: [leg(1, 0.115, 0), leg(-1, 0.115, PI), leg(1, -0.74, PI), leg(-1, -0.74, 0)],
    tail: [[0, 0.98, -0.84], [0, 1.12, -1.12], [0.10 * sin(q), 1.30, -1.36], [0.24 * sin(q), 1.60, -1.50]],
    head: H([0, 1.12 + bob * 1.5, 0.05], 0.4, 0.03 * sin(2 * q), 0.03 * sin(q)) };
};
// 走(t=0)到跑(t=1)：腳的先後順序、步幅、抬腳高度、身體起伏與尾巴一起變化，中間值就是加速的過程
const gait = (q, t) => {
  if (!t) return walk(q);
  const m = (a, b) => a + (b - a) * t, dy = t * 0.075 * (1 + sin(q - 0.3)), bob = m(0.02 * cos(2 * q), 0);
  const leg = (s, z, o, front) => { const a = q + o, f = sin(a), up = max(0, cos(a)); return {
    H: [s * m(0.30, 0.27), m(0.56, 0.54) + dy, z - 0.02 + t * 0.08 * f], A: [s * m(0.30, 0.25), 0.14 + m(0.13, 0.27) * up + dy, z + m(0.23, front ? 0.46 : 0.44) * f + t * (front ? 0.04 : 0.02)],
    ph: m(0.35 * f * (up > 0 ? 1 : 0.35) - 0.25 * up, front ? 0.55 * f - 0.25 * up : 0.6 * f - 0.3 * up) }; };
  return { ...STAND, stand: false, hip: [0, m(0.79, 0.75) + bob + dy, -0.55], th: m(0.02 * sin(2 * q), 0.12 * cos(q)), soft: 0.12,
    legs: [leg(1, 0.115, 0, true), leg(-1, 0.115, m(PI, 0.7), true), leg(1, -0.74, PI, false), leg(-1, -0.74, m(0, PI - 0.7), false)],
    thighs: STAND.thighs.map(h => ({ ...h, c: [h.c[0], h.c[1] + dy - 0.03 * t, h.c[2]] })),
    tail: [[0, m(0.98, 0.95) + dy, -0.84], [0, m(1.12, 1.08) + dy, m(-1.12, -1.18)], [m(0.10 * sin(q), 0), m(1.30, 1.06 + 0.08 * sin(q + 0.6)) + dy, m(-1.36, -1.50)], [m(0.24 * sin(q), 0.05 * sin(q)), m(1.60, 1.10 + 0.17 * sin(q)) + dy, m(-1.50, -1.76)]],
    head: H([0, m(1.12, 1.05) + bob * 1.5 + dy * 0.8 + t * 0.05 * cos(q), m(0.05, 0.13)], 0.4, m(0.03 * sin(2 * q), -0.02 - 0.05 * cos(q)), m(0.03 * sin(q), 0)) };
};
// 站在地上的點後面，尾巴翹高
const up = (t = 0) => [[0, 0.98, -0.84], [0, 1.16, -1.10], [0.10 * t, 1.46, -1.22], [0.22 * t, 1.76, -1.16]];
const stand = (t = 0) => ({ ...STAND, stand: false, soft: 0.12, legs: STAND.legs.map(l => ({ ...l })), tail: up(t), head: H([0, 1.10, 0.05], 0.4, 0.04) });
// 拍地：L/R 表示左右前掌是否出手(左掌在 +x)。先抬起、舉高，再壓低前半身拍在點上
const lift = (L, R) => ({ ...stand(0.5), th: 0.08,
  legs: [...both(s => (s > 0 ? L : R) ? { H: [s * 0.30, 0.62, 0.12], A: [s * 0.36, 0.52, 0.42], r: 0.16, ph: 0.5 } : { H: [s * 0.30, 0.58, 0.09], A: [s * 0.30, 0.14, 0.12] }), ...STAND.legs.slice(2)],
  head: H([0, 1.14, 0.04], 0.4, 0.04, 0.05 * (R - L)) });
const raise = (L, R) => L && R ? {
  th: 0.84, hip: [0, 0.48, -0.44], ground: true, soft: 0.10,
  legs: [...both(s => ({ H: [s * 0.28, 0.88, 0.02], A: [s * 0.74, 1.32, 0.38], r: 0.16, ph: 1.0 })), ...both(s => ({ H: [s * 0.32, 0.30, -0.36], A: [s * 0.36, 0.14, -0.10], r: 0.17 }))],
  thighs: both(s => ({ c: [s * 0.29, 0.36, -0.40], r: [0.20, 0.30, 0.28] })),
  tail: [[0, 0.44, -0.76], [0, 0.40, -1.06], [0.05, 0.70, -1.28], [0.12, 1.04, -1.26]], head: H([0, 1.13, -0.07], 0.4, 0.02),
} : { ...stand(0.8), th: 0.26, hip: [0, 0.76, -0.57],
  legs: [...both(s => (s > 0 ? L : R) ? { H: [s * 0.30, 0.80, 0.12], A: [s * 0.70, 1.24, 0.44], r: 0.16, ph: 1.0 } : { H: [s * 0.29, 0.66, 0.08], A: [s * 0.26, 0.14, 0.12] }), ...STAND.legs.slice(2)],
  head: H([0, 1.24, 0.00], 0.4, 0.04, 0.12 * (R - L)) };
const press = (L, R) => ({ ...stand(-0.4), th: -0.24, hip: [0, 0.80, -0.55],
  legs: [...both(s => (s > 0 ? L : R) ? { H: [s * 0.25, 0.44, 0.12], A: [s * (L && R ? 0.17 : 0.08), 0.14, 0.42], r: 0.16 } : { H: [s * 0.30, 0.44, 0.06], A: [s * 0.31, 0.14, 0.10] }), ...STAND.legs.slice(2)],
  tail: [[0, 1.02, -0.84], [0, 1.26, -1.04], [0, 1.56, -1.08], [-0.08, 1.86, -0.96]], head: H([0, 0.90, 0.16], 0.4, 0.10, 0.05 * (L - R)) });
const sleep = {
  th: -0.04, hip: [0.10, 0.36, -0.86], ground: true, soft: 0.12,
  legs: [...both(s => ({ H: [s * 0.25, 0.30, -0.15], A: [s * 0.30, 0.14, 0.42], r: 0.15 })), { H: [0.40, 0.26, -0.90], A: [0.55, 0.14, -0.50], r: 0.16 }, { H: [-0.30, 0.26, -0.90], A: [-0.45, 0.14, -0.55], r: 0.16 }],
  thighs: [{ c: [0.42, 0.34, -0.88], r: [0.20, 0.30, 0.33] }, { c: [-0.12, 0.36, -0.86], r: [0.15, 0.20, 0.22] }], // 第二個藏在身體裡，只為了和坐姿對得上
  tail: [[0.25, 0.32, -1.25], [0.75, 0.10, -1.60], [1.10, 0.19, -0.95], [0.98, 0.18, -0.20]], head: H([-0.02, 0.20, 0.02], 0.5, 0.10, -0.10),
};
// 躺下的中途：前半身先趴低，前腳往前伸
const crouch = {
  th: 0.22, hip: [0.02, 0.40, -0.62], ground: true, soft: 0.11,
  legs: [...both(s => ({ H: [s * 0.26, 0.42, -0.02], A: [s * 0.27, 0.14, 0.42], r: 0.155 })), { H: [0.37, 0.25, -0.52], A: [0.46, 0.14, -0.16], r: 0.165 }, { H: [-0.34, 0.25, -0.52], A: [-0.42, 0.14, -0.18], r: 0.165 }],
  thighs: [{ c: [0.36, 0.34, -0.56], r: [0.19, 0.30, 0.32] }, { c: [-0.28, 0.34, -0.56], r: [0.18, 0.28, 0.30] }],
  tail: [[0.06, 0.32, -1.00], [0.30, 0.14, -1.44], [0.66, 0.34, -1.36], [0.84, 0.46, -0.92]], head: H([0, 0.66, 0.10], 0.4, 0.06, -0.03),
};
const ball = {
  th: 0, hip: [0, 0.66, -0.12], ball: [0.62, 0.60, 0.62], ground: false, soft: 0.12,
  legs: [...both(s => ({ H: [s * 0.28, 0.45, 0.10], A: [s * 0.24, 0.24, 0.52], r: 0.15, ph: -0.2 })), ...both(s => ({ H: [s * 0.32, 0.30, -0.15], A: [s * 0.30, 0.06, 0.18], r: 0.16, ph: 0.3 }))],
  thighs: both(s => ({ c: [s * 0.2, 0.62, 0.10], r: [0.18, 0.24, 0.24] })), tail: [[0, 0.62, -0.60], [0, 0.08, -0.72], [0.05, -0.16, -0.10], [0.08, 0.02, 0.44]], head: H([0, 0.55, 0.02], 0, 0.42, 0),
};

// 縮成球的中途：蹲低、收腳、低頭，尾巴垂到後面再往下捲
const tuck = {
  th: 0.02, hip: [0, 0.70, -0.38], soft: 0.12,
  legs: [...both(s => ({ H: [s * 0.29, 0.50, 0.09], A: [s * 0.27, 0.16, 0.34], r: 0.16 })), ...both(s => ({ H: [s * 0.31, 0.42, -0.46], A: [s * 0.31, 0.14, -0.16], r: 0.165 }))],
  thighs: both(s => ({ c: [s * 0.26, 0.54, -0.32], r: [0.19, 0.27, 0.28] })),
  tail: [[0, 0.80, -0.76], [0, 0.62, -1.16], [0.03, 0.22, -1.20], [0.05, 0.06, -0.80]], head: H([0, 0.84, 0.08], 0.2, 0.26),
};

// 兩個姿勢之間的過程
const mix2 = (a, b, t) => typeof a === 'number' ? a + (b - a) * t : Array.isArray(a) ? a.map((v, i) => mix2(v, b[i], t)) : a && typeof a === 'object' ? Object.fromEntries(Object.keys(a).map(k => [k, mix2(a[k], b[k], t)])) : a;
const full = P => ({ ...P, soft: P.soft || 0.13, legs: P.legs.map(l => ({ H: l.H, A: l.A, r: l.r || 0.17, ph: l.ph || 0 })), thighs: P.thighs.map(t => ({ c: t.c, r: t.r, ph: t.ph || 0 })) });
const between = (a, b, t) => mix2(full(a), full(b), t);

// ---------- 影格：取景以 200x200 畫布為準，k 為 1 單位的大小，(x,y) 為原點落點 ----------
const seq = n => [...Array(n).keys()], swing = (i, n) => -1 + 2 * i / (n - 1);
const bodies = [], frames = [], acts = {};
const body = P => bodies.push(P) - 1, act = (name, list) => { acts[name] = { start: frames.length, count: list.length }; frames.push(...list); };
// 方向：0 = 朝向觀眾，DIRS-1 = 背對觀眾，中間是面向左；右邊由程式左右翻轉
const DIRS = 13, SIDE = 0.86, base = i => ({ body: i, head: bodies[i].head, eye: 'open', k: 50, x: 100, y: 153, yaw: SIDE, mid: 0.3 });
const around = (name, list) => { // 同一組動作拍完一個方向再拍下一個；頭微微低下看著地上的點，正面少低一些才看得到臉
  act(name, seq(DIRS).flatMap(d => { const yaw = d / (DIRS - 1) * PI; return list.map(f => ({ ...f, yaw, head: { ...f.head, yaw: (yaw > PI / 2 ? 0.55 : 0.36) * sin(yaw) * (1 - (f.curl || 0)), pitch: f.head.pitch + (0.20 - 0.12 * max(0, cos(yaw))) * (1 - (f.lie || 0)) * (1 - (f.curl || 0)) } })); }));
  acts[name].count = list.length; acts[name].dirs = DIRS;
};
const sits = seq(9).map(i => body(sit(swing(i, 9))));
around('Sit', sits.map(base)); around('Blink', [{ ...base(sits[4]), eye: 'closed' }]);
const stands = seq(9).map(i => body(stand(swing(i, 9))));
around('Stand', stands.map(base)); around('StandBlink', [{ ...base(stands[4]), eye: 'closed' }]);
around('SitDown', seq(5).map(i => base(body(between(stand(0), sit(0), (i + 1) / 6)))));
around('Walk', seq(16).map(i => base(body(walk(i / 16 * 2 * PI)))));
around('Jog1', seq(12).map(i => base(body(gait(i / 12 * 2 * PI, 0.33)))));
around('Jog2', seq(12).map(i => base(body(gait(i / 12 * 2 * PI, 0.67)))));
around('Run', seq(16).map(i => base(body(gait(i / 16 * 2 * PI, 1)))));
for (const [n, l, r] of [['SwatL', 1, 0], ['SwatR', 0, 1], ['SwatB', 1, 1]]) {
  const S = stand(0), A = lift(l, r), B = raise(l, r), C = press(l, r); // 抬手 → 舉高 → 拍下 → 收回
  around(n, [[S, A, 0.6], [A, B, 0.25], [A, B, 0.65], [A, B, 1], [B, C, 0.35], [B, C, 0.75], [B, C, 1], [C, S, 0.25], [C, S, 0.5], [C, S, 0.75]].map(([a, b, t]) => base(body(between(a, b, t)))));
}
act('Dizzy', seq(16).map(i => { const a = i / 16 * 2 * PI, b = base(sits[4]); return { ...b, eye: 'dizzy', head: { ...b.head, roll: 0.16 * cos(a), pitch: 0.13 * sin(a) + 0.05 } }; }));
const ease = t => t * t * (3 - 2 * t);
around('LieDown', seq(14).map(i => { // 坐 → 趴低 → 側躺，後半段閉上眼睛
  const t = (i + 1) / 15, P = t < 0.5 ? between(sit(0), crouch, ease(t * 2)) : between(crouch, sleep, ease(t * 2 - 1));
  return { ...base(body(P)), lie: ease(t), eye: t < 0.62 ? 'open' : 'closed' };
}));
around('Sleep', [{ ...base(body(sleep)), lie: 1, eye: 'closed' }]);
const round = body(ball); around('Roll', seq(24).map(i => ({ ...base(round), curl: 1, eye: 'closed', k: 48, y: 158, mid: 0, spin: i / 24 * 2 * PI, about: [0, 0.80, 0.02] })));
around('Curl', seq(8).map(i => { // 站 → 蹲低 → 縮成球
  const t = (i + 1) / 9, c = ease(t), P = { ...(t < 0.5 ? between(stand(0), tuck, t * 2) : between(tuck, ball, t * 2 - 1)), ball: ball.ball, curl: c };
  return { ...base(body(P)), curl: c, eye: t < 0.5 ? 'open' : 'closed', k: 50 - 2 * c, y: 153 + 5 * c, mid: 0.3 * (1 - c) };
}));

if (!isMainThread) {
  for (const i of workerData) { const S = pose(bodies[i]); parentPort.postMessage({ i, m: mesh(S.body, [-1.0, -0.6, -2.0], [1.45, 2.15, 1.85], S.paint, S, CELL) }); }
} else {
  const t0 = Date.now(), only = process.env.ONLY?.split(','), use = new Set(frames.filter((_, i) => !only || only.some(n => i >= acts[n].start && i < acts[n].start + acts[n].count * (acts[n].dirs || 1))).map(f => f.body));
  const src = fs.readFileSync('shape.mjs'), name = i => 'tmp/cache/' + createHash('md5').update(src).update(JSON.stringify([bodies[i], CELL])).digest('hex'), W = 10, made = {};
  fs.mkdirSync('tmp/cache', { recursive: true });
  const jobs = [...use].filter(i => !fs.existsSync(name(i)) || !(made[i] = JSON.parse(fs.readFileSync(name(i)))));
  await Promise.all(seq(W).map(w => new Promise((ok, no) => { const part = jobs.filter((_, i) => i % W === w); if (!part.length) return ok(); new Worker(new URL(import.meta.url), { workerData: part, env: process.env }).on('message', ({ i, m }) => { made[i] = m; fs.writeFileSync(name(i), JSON.stringify(m)); }).on('error', no).on('exit', ok); })));
  const st = pose(STAND), solo = { scene: head, toes: () => 0 }; void st;
  const parts = { head: mesh(head, ...HEADBOX, headPaint, solo, CELL * 0.85), nose: mesh(noseF, ...NOSEBOX, [['black', () => 1]], solo, 0.025), open: join(...eyes), lights: join(...lights), closed, dizzy: crossed };
  // 分成幾份，各自拍照與打包
  const parts_n = +process.env.PARTS || 6, size = Math.ceil(frames.length / parts_n);
  fs.writeFileSync('tmp/acts.json', JSON.stringify(acts));
  for (const k of seq(parts_n)) {
    const bufs = [], index = {}; let off = 0;
    const put = (name, m) => { const o = {}; for (const k of 'PNCI') { const a = k === 'I' ? Uint32Array.from(m.I) : Float32Array.from(m[k]), b = Buffer.from(a.buffer); o[k] = [off, a.length]; off += b.length; bufs.push(b); } index[name] = o; };
    const mine = frames.slice(k * size, (k + 1) * size).map(f => use.has(f.body) ? f : null);
    for (const [n, m] of Object.entries(parts)) put(n, m); for (const i of new Set(mine.filter(Boolean).map(f => f.body))) put('b' + i, made[i]);
    fs.mkdirSync('tmp/p' + k, { recursive: true });
    fs.writeFileSync(`tmp/p${k}/scene.bin`, Buffer.concat(bufs)); fs.writeFileSync(`tmp/p${k}/scene.json`, JSON.stringify({ index, frames: mine, first: k * size }));
  }
  console.log('new bodies', jobs.length, 'of', bodies.length, 'frames', frames.length, 'mesh', Date.now() - t0, 'ms');
}
