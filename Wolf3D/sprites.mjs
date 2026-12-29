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
// 站在地上的點後面，尾巴翹高
const up = (t = 0) => [[0, 0.98, -0.84], [0, 1.16, -1.10], [0.10 * t, 1.46, -1.22], [0.22 * t, 1.76, -1.16]];
const stand = (t = 0) => ({ ...STAND, stand: false, soft: 0.12, legs: STAND.legs.map(l => ({ ...l })), tail: up(t), head: H([0, 1.10, 0.05], 0.4, 0.10) });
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
  tail: [[0, 1.02, -0.84], [0, 1.26, -1.04], [0, 1.56, -1.08], [-0.08, 1.86, -0.96]], head: H([0, 0.90, 0.16], 0.4, 0.16, 0.05 * (L - R)) });
const sleep = {
  th: -0.04, hip: [0.10, 0.36, -0.86], ground: true, soft: 0.12,
  legs: [...both(s => ({ H: [s * 0.25, 0.30, -0.15], A: [s * 0.30, 0.14, 0.42], r: 0.15 })), { H: [0.40, 0.26, -0.90], A: [0.55, 0.14, -0.50], r: 0.16 }, { H: [-0.30, 0.26, -0.90], A: [-0.45, 0.14, -0.55], r: 0.16 }],
  thighs: [{ c: [0.42, 0.34, -0.88], r: [0.20, 0.30, 0.33] }],
  tail: [[0.25, 0.32, -1.25], [0.75, 0.10, -1.60], [1.10, 0.19, -0.95], [0.98, 0.18, -0.20]], head: H([-0.02, 0.20, 0.02], 0.5, 0.10, -0.10),
};
const ball = {
  th: 0, hip: [0, 0.66, -0.12], ball: [0.62, 0.60, 0.62], ground: false, soft: 0.12,
  legs: [...both(s => ({ H: [s * 0.28, 0.45, 0.10], A: [s * 0.24, 0.24, 0.52], r: 0.15, ph: -0.2 })), ...both(s => ({ H: [s * 0.32, 0.30, -0.15], A: [s * 0.30, 0.06, 0.18], r: 0.16, ph: 0.3 }))],
  thighs: [], tail: [[0, 0.62, -0.60], [0, 0.08, -0.72], [0.05, -0.16, -0.10], [0.08, 0.02, 0.44]], head: H([0, 0.55, 0.02], 0, 0.42, 0),
};

// ---------- 影格：取景以 200x200 畫布為準，k 為 1 單位的大小，(x,y) 為原點落點 ----------
const seq = n => [...Array(n).keys()], swing = (i, n) => -1 + 2 * i / (n - 1);
const bodies = [], frames = [], acts = {};
const body = P => bodies.push(P) - 1, act = (name, list) => { acts[name] = { start: frames.length, count: list.length }; frames.push(...list); };
// 方向：0 = 朝向觀眾，DIRS-1 = 背對觀眾，中間是面向左；右邊由程式左右翻轉
const DIRS = 9, SIDE = 0.86, base = i => ({ body: i, head: bodies[i].head, eye: 'open', k: 50, x: 100, y: 153, yaw: SIDE, mid: 0.3 });
const around = (name, list) => { // 同一組動作拍完一個方向再拍下一個
  act(name, seq(DIRS).flatMap(d => { const yaw = d / (DIRS - 1) * PI; return list.map(f => ({ ...f, yaw, head: { ...f.head, yaw: (yaw > PI / 2 ? 0.55 : 0.36) * sin(yaw), pitch: f.head.pitch - 0.10 - 0.14 * max(0, cos(yaw)) } })); }));
  acts[name].count = list.length; acts[name].dirs = DIRS;
};
const sits = seq(5).map(i => body(sit(swing(i, 5))));
around('Sit', sits.map(base)); around('Blink', [{ ...base(sits[2]), eye: 'closed' }]);
const stands = [-1, 0, 1].map(t => body(stand(t)));
around('Stand', stands.map(base)); around('StandBlink', [{ ...base(stands[1]), eye: 'closed' }]);
around('Walk', seq(8).map(i => base(body(walk(i / 8 * 2 * PI)))));
for (const [n, l, r] of [['SwatL', 1, 0], ['SwatR', 0, 1], ['SwatB', 1, 1]]) around(n, [lift, raise, press].map(f => base(body(f(l, r)))));
act('Dizzy', seq(8).map(i => { const a = i / 8 * 2 * PI, b = base(sits[2]); return { ...b, eye: 'dizzy', head: { ...b.head, roll: 0.16 * cos(a), pitch: 0.13 * sin(a) - 0.1 } }; }));
act('Sleep', [{ ...base(body(sleep)), eye: 'closed', x: 100, y: 151 }]);
const round = body(ball); act('Roll', seq(12).map(i => ({ ...base(round), eye: 'closed', k: 48, y: 158, mid: 0, spin: i / 12 * 2 * PI, about: [0, 0.80, 0.02] })));

if (!isMainThread) {
  for (const i of workerData) { const S = pose(bodies[i]); parentPort.postMessage({ i, m: mesh(S.body, [-1.0, -0.6, -2.0], [1.45, 2.15, 1.85], S.paint, S, CELL) }); }
} else {
  const t0 = Date.now(), only = process.env.ONLY?.split(','), use = new Set(frames.filter((_, i) => !only || only.some(n => i >= acts[n].start && i < acts[n].start + acts[n].count * (acts[n].dirs || 1))).map(f => f.body));
  const src = fs.readFileSync('shape.mjs'), name = i => 'tmp/cache/' + createHash('md5').update(src).update(JSON.stringify([bodies[i], CELL])).digest('hex'), W = 8, made = {};
  fs.mkdirSync('tmp/cache', { recursive: true });
  const jobs = [...use].filter(i => !fs.existsSync(name(i)) || !(made[i] = JSON.parse(fs.readFileSync(name(i)))));
  await Promise.all(seq(W).map(w => new Promise((ok, no) => { const part = jobs.filter((_, i) => i % W === w); if (!part.length) return ok(); new Worker(new URL(import.meta.url), { workerData: part, env: process.env }).on('message', ({ i, m }) => { made[i] = m; fs.writeFileSync(name(i), JSON.stringify(m)); }).on('error', no).on('exit', ok); })));
  const st = pose(STAND), solo = { scene: head, toes: () => 0 }; void st;
  const parts = { head: mesh(head, ...HEADBOX, headPaint, solo, CELL * 0.85), nose: mesh(noseF, ...NOSEBOX, [['black', () => 1]], solo, 0.025), open: join(...eyes), lights: join(...lights), closed, dizzy: crossed };
  const bufs = [], index = {}; let off = 0;
  const put = (name, m) => { const o = {}; for (const k of 'PNCI') { const a = k === 'I' ? Uint32Array.from(m.I) : Float32Array.from(m[k]), b = Buffer.from(a.buffer); o[k] = [off, a.length]; off += b.length; bufs.push(b); } index[name] = o; };
  for (const [n, m] of Object.entries(parts)) put(n, m); for (const [i, m] of Object.entries(made)) put('b' + i, m);
  fs.mkdirSync('tmp', { recursive: true });
  fs.writeFileSync('tmp/scene.bin', Buffer.concat(bufs)); fs.writeFileSync('tmp/scene.json', JSON.stringify({ index, frames: frames.map(f => use.has(f.body) ? f : null), acts }));
  console.log('new bodies', jobs.length, 'frames', frames.length, 'mesh', Date.now() - t0, 'ms', (off / 1048576).toFixed(1), 'MB');
}
