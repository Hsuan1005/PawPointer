// 公版動作：四腳動物共用。actions(身材表) → { bodies 姿勢, frames 影格, acts 各動作的範圍 }
// 所有數字都以骨架的標準身材為準，換動物時由 fit 依身材表換算；外形由各動物的檔案負責
import { STAND, bendAt } from './lib.mjs';
const { sin, cos, PI, max } = Math;

const mix2 = (a, b, t) => typeof a === 'number' ? a + (b - a) * t : Array.isArray(a) ? a.map((v, i) => mix2(v, b[i], t)) : a && typeof a === 'object' ? Object.fromEntries(Object.keys(a).map(k => [k, mix2(a[k], b[k], t)])) : a;

/* 身材表(都可省略，省略 = 標準身材)
   width 左右腳距、height 腿長、length 前後腳距：相對標準身材的倍率
   front / hind 前後腿粗細(半徑)、thigh 大腿的倍率 [寬, 高, 長]、tail 尾巴長度倍率
   head [上下, 前後] 頭的位移、hang 尾巴垂下的程度(0 翹高、1 完全垂下)、coil 為 true 時尾巴往背上捲、chase 會不會追尾巴 */
const fit = (P, { width = 1, height = 1, length = 1, front, hind, thigh = [1, 1, 1], tail = 1, head = [0, 0] }) => {
  const CZ = -0.3125, FOOT = 0.14, y1 = y => height === 1 ? y : y > FOOT ? FOOT + (y - FOOT) * height : y, z1 = z => length === 1 ? z : CZ + (z - CZ) * length;
  const at = p => [p[0] * width, y1(p[1]), z1(p[2])], t0 = P.tail[0], root = at(t0);
  return { ...P, hip: at(P.hip), head: { ...P.head, at: [P.head.at[0], y1(P.head.at[1]) + head[0], z1(P.head.at[2]) + head[1]] },
    legs: P.legs.map((L, i) => { const r = i < 2 ? front : hind; return { ...L, H: at(L.H), A: at(L.A), ...(r && { r: r * (L.r || 0.17) / 0.17 }) }; }),
    thighs: P.thighs.map(t => ({ ...t, c: at(t.c), r: t.r.map((v, i) => v * thigh[i]) })),
    tail: tail === 1 && length === 1 && height === 1 ? P.tail : P.tail.map(p => p.map((v, i) => root[i] + (v - t0[i]) * tail)) };
};

export default function actions(shape = {}) {
  // 垂尾的動物：w 為左右搖擺(-1..1)，k 為往後飄的程度，dy 為身體起伏；依身材表的 hang 和翹尾的動作混合
  const coil = (w, k, dy) => [[0, 0.98 + dy, -0.88], [0.02 * w, 1.04 + dy, -1.18 - 0.05 * k], [0.12 * w, 1.54 - 0.10 * k + dy, -1.34 - 0.10 * k], [0.26 * w, 1.60 - 0.12 * k + dy, -0.86 - 0.22 * k]]; // 捲尾
  const hang = (w, k = 0, dy = 0) => shape.coil ? coil(w, k, dy) : [[0, 0.95 + dy, -0.88], [0, 0.90 + 0.05 * k + dy, -1.12 - 0.1 * k], [0.22 * w, 0.50 + 0.6 * k + dy, -1.20 - 0.4 * k], [0.46 * w, 0.40 + 0.9 * k + dy, -1.46 - 0.4 * k]];
  const droop = (up, down) => shape.coil ? down : shape.hang ? mix2(up, down, shape.hang) : up;
  const H = (at, yaw = 0.4, pitch = 0, roll = 0) => ({ at, yaw, pitch, roll });
  const both = f => [f(1), f(-1)];

  const wave = t => droop([[0, 0.30, -0.80], [0, 0.16, -1.22], [0.22 * t, 0.52, -1.50], [0.42 * t, 0.98, -1.34]], [[0, 0.32, -0.80], [0, 0.12, -1.10], [0.30 * t, 0.12, -1.34], [0.62 * t, 0.14, -1.46]]); // 坐著搖尾巴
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
      tail: droop([[0, 0.98, -0.84], [0, 1.12, -1.12], [0.10 * sin(q), 1.30, -1.36], [0.24 * sin(q), 1.60, -1.50]], hang(sin(q))),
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
      tail: droop([[0, m(0.98, 0.95) + dy, -0.84], [0, m(1.12, 1.08) + dy, m(-1.12, -1.18)], [m(0.10 * sin(q), 0), m(1.30, 1.06 + 0.08 * sin(q + 0.6)) + dy, m(-1.36, -1.50)], [m(0.24 * sin(q), 0.05 * sin(q)), m(1.60, 1.10 + 0.17 * sin(q)) + dy, m(-1.50, -1.76)]], hang(sin(q), 0.4 * t, dy)),
      head: H([0, m(1.12, 1.05) + bob * 1.5 + dy * 0.8 + t * 0.05 * cos(q), m(0.05, 0.13)], 0.4, m(0.03 * sin(2 * q), -0.02 - 0.05 * cos(q)), m(0.03 * sin(q), 0)) };
  };
  // 站在地上的點後面，尾巴翹高
  const up = (t = 0) => droop([[0, 0.98, -0.84], [0, 1.16, -1.10], [0.10 * t, 1.46, -1.22], [0.22 * t, 1.76, -1.16]], hang(t));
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
    tail: droop([[0, 1.02, -0.84], [0, 1.26, -1.04], [0, 1.56, -1.08], [-0.08, 1.86, -0.96]], hang(-0.4, 0.5, 0.05)), head: H([0, 0.90, 0.16], 0.4, 0.10, 0.05 * (L - R)) });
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

  // 被抱起來：身體直立懸空，前腳往前垂、後腳往下晃，尾巴自然下垂。q 為輕輕踢腳的週期
  const carried = (q = 0) => ({
    th: 1.18, hip: [0, 0.40, -0.27], ground: false, soft: 0.11,
    legs: [...both(s => { const f = sin(q + (s > 0 ? 0 : PI)); return { H: [s * 0.29, 0.86, 0.10], A: [s * 0.35, 0.64 + 0.04 * f, 0.40 + 0.02 * f], r: 0.16, ph: -0.45 + 0.15 * f }; }),
      ...both(s => { const f = sin(q + (s > 0 ? PI : 0)); return { H: [s * 0.26, 0.26, -0.16], A: [s * 0.28, -0.12 + 0.03 * f, 0.05 + 0.09 * f], r: 0.165, ph: -0.35 + 0.25 * f }; })],
    thighs: both(s => ({ c: [s * 0.27, 0.31, -0.22], r: [0.19, 0.27, 0.27] })),
    tail: [[0, 0.30, -0.56], [0, 0.10, -0.80], [0.08 * sin(q), -0.16, -0.80], [0.20 * sin(q), -0.36, -0.66]], head: H([0, 1.17 + 0.01 * sin(2 * q), 0.0], 0.4, -0.02, 0.03 * sin(q)),
  });
  // 從站著抱起來的中途：前半身先離地，後腳還踩著
  const rear = { ...carried(), th: 0.62, hip: [0, 0.62, -0.44], ground: true,
    legs: [...both(s => ({ H: [s * 0.29, 0.86, 0.09], A: [s * 0.33, 0.52, 0.30], r: 0.165, ph: -0.35 })), ...both(s => ({ H: [s * 0.30, 0.42, -0.50], A: [s * 0.31, 0.14, -0.48], r: 0.17 }))],
    thighs: both(s => ({ c: [s * 0.28, 0.46, -0.50], r: [0.20, 0.31, 0.26] })),
    tail: [[0, 0.62, -0.84], [0, 0.46, -1.12], [0, 0.10, -1.14], [0, 0.02, -1.02]], head: H([0, 1.20, 0.0], 0.4, 0) };

  // 兩個姿勢之間的過程
  const full = P => ({ ...P, soft: P.soft || 0.13, legs: P.legs.map(l => ({ H: l.H, A: l.A, r: l.r || 0.17, ph: l.ph || 0 })), thighs: P.thighs.map(t => ({ c: t.c, r: t.r, ph: t.ph || 0 })) });
  const between = (a, b, t) => mix2(full(a), full(b), t);

  // ---------- 影格：取景以 200x200 畫布為準，k 為 1 單位的大小，(x,y) 為原點落點 ----------
  const seq = n => [...Array(n).keys()], swing = (i, n) => -1 + 2 * i / (n - 1);
  const bodies = [], frames = [], acts = {};
  const body = P => { const F = fit(P, shape); if (F.bend) { const { p, a } = bendAt(F.head.at, F.bend); F.head = { ...F.head, at: p, yaw: F.head.yaw + a }; } return bodies.push(F) - 1; }, act = (name, list) => { acts[name] = { start: frames.length, count: list.length }; frames.push(...list); };
  // 方向：0 = 朝向觀眾，DIRS-1 = 背對觀眾，中間是面向左；右邊由程式左右翻轉
  const DIRS = 13, SIDE = 0.86, base = i => ({ body: i, head: bodies[i].head, eye: 'open', k: 50, x: 100, y: 153, yaw: SIDE, mid: 0.3 });
  const around = (name, list, dirs = DIRS, step = PI / (DIRS - 1)) => { // 同一組動作拍完一個方向再拍下一個；頭微微低下看著地上的點，正面少低一些才看得到臉
    act(name, seq(dirs).flatMap(d => { const yaw = d * step; return list.map(f => { const free = (1 - (f.curl || 0)) * (1 - (f.aim || 0)); return { ...f, yaw, head: { ...f.head, yaw: (yaw > PI / 2 ? 0.55 : 0.36) * sin(yaw) * free, pitch: f.head.pitch + (0.20 - 0.12 * max(0, cos(yaw))) * (1 - (f.lie || 0)) * free } }; }); })); // aim：頭對準正前方的東西，不轉向觀眾
    acts[name].count = list.length; acts[name].dirs = dirs;
  };
  const WAG = 25, MID = 12, near = [MID - 1, MID, MID + 1]; // 尾巴從一邊擺到另一邊的張數；眨眼在尾巴經過中間時，尾巴照樣在動
  const sits = seq(WAG).map(i => body(sit(swing(i, WAG))));
  around('Sit', sits.map(base)); around('Blink', near.map(i => ({ ...base(sits[i]), eye: 'closed' })));
  const stands = seq(WAG).map(i => body(stand(swing(i, WAG))));
  around('Stand', stands.map(base)); around('StandBlink', near.map(i => ({ ...base(stands[i]), eye: 'closed' })));
  around('SitDown', seq(16).map(i => base(body(between(stand(0), sit(0), (i + 1) / 17)))), 25, PI / 24); // 起身時常常同時轉身，方向加密一倍才不會一頓一頓
  around('Walk', seq(16).map(i => base(body(walk(i / 16 * 2 * PI)))));
  around('Jog1', seq(12).map(i => base(body(gait(i / 12 * 2 * PI, 0.33)))));
  around('Jog2', seq(12).map(i => base(body(gait(i / 12 * 2 * PI, 0.67)))));
  around('Run', seq(16).map(i => base(body(gait(i / 16 * 2 * PI, 1)))));
  for (const [n, l, r] of [['SwatL', 1, 0], ['SwatR', 0, 1], ['SwatB', 1, 1]]) {
    const S = stand(0), A = lift(l, r), B = raise(l, r), C = press(l, r); // 抬手 → 舉高 → 拍下 → 收回
    around(n, [[S, A, 0.6], [A, B, 0.25], [A, B, 0.65], [A, B, 1], [B, C, 0.35], [B, C, 0.75], [B, C, 1], [C, S, 0.25], [C, S, 0.5], [C, S, 0.75]].map(([a, b, t]) => base(body(between(a, b, t)))));
  }
  act('Dizzy', seq(16).map(i => { const a = i / 16 * 2 * PI, b = base(sits[MID]), yaw = 3 / (DIRS - 1) * PI; return { ...b, yaw, eye: 'dizzy', head: { ...b.head, yaw: 0.36 * sin(yaw), roll: 0.16 * cos(a), pitch: 0.10 * sin(a) + 0.015 } }; })); // 角度和坐姿的第 3 個方向相同，頭晃到最低時正好接得上
  const ease = t => t * t * (3 - 2 * t);
  around('LieDown', seq(14).map(i => { // 坐 → 趴低 → 側躺，後半段閉上眼睛
    const t = (i + 1) / 15, P = t < 0.5 ? between(sit(0), crouch, ease(t * 2)) : between(crouch, sleep, ease(t * 2 - 1));
    return { ...base(body(P)), lie: ease(t), eye: t < 0.62 ? 'open' : 'closed' };
  }));
  around('Sleep', [{ ...base(body(sleep)), lie: 1, eye: 'closed' }]);
  const round = body(ball); around('Roll', seq(24).map(i => ({ ...base(round), curl: 1, eye: 'closed', k: 48, y: 158, mid: 0, spin: i / 24 * 2 * PI, about: [0, 0.80, 0.02] })));
  // 一邊捲一邊滾：低頭往前栽，轉到 135 度時剛好縮成球，接上翻滾；RollOut 是反方向那一半，倒著播就是滾完展開站好
  // 兩組都能正播倒播，所以往前、往後滾都用得到。land：還沒縮成球時，最低的地方要貼著地面
  for (const [name, side] of [['RollIn', 1], ['RollOut', -1]]) around(name, seq(14).map(i => {
    const u = (i + 1) / 15, t = Math.min(1, u * 1.15), c = ease(t), P = { ...(t < 0.5 ? between(stand(0), tuck, t * 2) : between(tuck, ball, t * 2 - 1)), ball: ball.ball, curl: c, ground: t < 0.15 };
    return { ...base(body(P)), curl: c, eye: t < 0.5 ? 'open' : 'closed', k: 50 - 2 * c, y: 153 + 5 * c, mid: 0.3 * (1 - c), spin: side * 0.75 * PI * u * u, about: [0, 0.80, 0.02], land: 1 - c };
  }));
  // 抱起來：從站著、從坐著各有一段過程，最後都接到懸空踢腳的循環；放下時倒著播
  const hold = (P, t) => ({ ...base(body({ ...P, air: true })), lie: 0.75 * t });
  around('LiftStand', seq(11).map(i => { const t = (i + 1) / 12; return hold(t < 0.5 ? between(stand(0), rear, t * 2) : { ...between(rear, carried(), t * 2 - 1), ground: false }, ease(t)); }));
  around('LiftSit', seq(9).map(i => { const t = (i + 1) / 10; return hold({ ...between(sit(0), carried(), t), ground: t < 0.3 }, ease(t)); }));
  around('Carry', seq(16).map(i => hold(carried(i / 16 * 2 * PI), 1)));
  // 抱著搖太久：眼睛打轉、頭跟著晃。這時會轉到第 3 個方向，所以只需要拍一個方向；踢腳踢到中間時和平常的圖完全接得上
  const woozy = (f, q = 0) => { const yaw = 3 / (DIRS - 1) * PI, h = f.head; return { ...f, yaw, eye: 'dizzy', head: { ...h, yaw: 0.36 * sin(yaw), roll: h.roll + 0.13 * sin(q), pitch: h.pitch + (0.20 - 0.12 * cos(yaw)) * (1 - f.lie) + 0.06 * sin(2 * q) } }; };
  act('CarryDizzy', seq(16).map(i => { const q = i / 16 * 2 * PI; return woozy(hold(carried(q), 1), q); }));
  act('SitDownShut', seq(8).map(i => ({ ...woozy({ ...base(body(between(stand(0), sit(0), (i + 1) / 9))), lie: 0 }), eye: 'closed' }))); // 腿軟跌坐，閉著眼睛
  act('HeadShake', seq(17).map(i => { const s = swing(i, 17), f = woozy({ ...base(sits[MID]), lie: 0 }), h = f.head; return { ...f, eye: 'closed', head: { ...h, yaw: h.yaw + 0.62 * s, roll: h.roll - 0.24 * s, pitch: h.pitch + 0.05 * s * s } }; })); // 坐著甩頭：從一邊到另一邊，正中間和坐著閉眼時相同
  act('LiftSitDizzy', seq(9).map(i => { const t = (i + 1) / 10; return woozy(hold({ ...between(sit(0), carried(), t), ground: t < 0.3 }, ease(t))); }));
  // ---------- 閒著時的小動作：都從站姿開始、回到站姿 ----------
  const upTail = (t, y = 0) => droop([[0, 1.02 + y, -0.86], [0, 1.26 + y, -1.06], [0.14 * t, 1.54 + y, -1.12], [0.30 * t, 1.82 + y, -1.02]], hang(t, 0.5, 0.05 + y));
  // 打噴嚏：慢慢仰頭吸氣 → 猛然往前低頭 → 站好
  const inhale = { ...stand(0), th: 0.09, hip: [0, 0.75, -0.57], head: H([0, 1.17, -0.05], 0.4, -0.40), tail: up(0.3) };
  const achoo = { ...stand(0), th: -0.20, hip: [0, 0.80, -0.53], head: H([0, 0.80, 0.24], 0.4, 0.42), tail: upTail(-0.3), // 前腳往前撐住
    legs: [...both(s => ({ H: [s * 0.31, 0.46, 0.10], A: [s * 0.34, 0.14, 0.24] })), ...STAND.legs.slice(2)] };
  around('Sneeze', [...seq(6).map(i => [stand(0), inhale, ease((i + 1) / 6), i > 3]), ...[0.4, 0.8, 1].map(t => [inhale, achoo, t, true]), ...seq(5).map(i => [achoo, stand(0), ease((i + 1) / 6), i < 2])].map(([a, b, t, shut]) => ({ ...base(body(between(a, b, t))), eye: shut ? 'closed' : 'open' })));
  // 刨地：前半身壓低，兩隻前腳輪流往後扒，屁股翹高
  const dig = q => { const paw = (s, o) => { const a = q + o, up = max(0, sin(a)); return { H: [s * 0.27, 0.44, 0.12], A: [s * 0.17, 0.14 + 0.20 * up, 0.27 - 0.27 * cos(a)], r: 0.16, ph: -0.35 * cos(a) - 0.3 * up }; }; // 往前伸時抬起，往後扒時貼地
    return { ...stand(0), th: -0.27 + 0.02 * sin(2 * q), hip: [0.02 * sin(q), 0.80 + 0.015 * sin(2 * q), -0.55], legs: [paw(1, 0), paw(-1, PI), ...both(s => ({ H: [s * 0.32, 0.56, -0.76], A: [s * 0.36, 0.14, -0.76] }))],
      tail: upTail(sin(q)), head: H([0.03 * sin(q), 0.74 + 0.02 * cos(2 * q), 0.20], 0.4, 0.34, 0.05 * sin(q)) }; };
  around('DigIn', seq(5).map(i => base(body(between(stand(0), dig(0), ease((i + 1) / 6))))));
  around('Dig', seq(14).map(i => base(body(dig(i / 14 * 2 * PI)))));
  // 咬住地上的東西往後拖：嘴固定在同一點(GRIP)，身體往後坐，後腳一直打滑。鼠標在正後方時會先繞到旁邊，所以只需要前面的方向
  const GRIP = [0, 0.24, 1.16], MOUTH = [0.15, 0.89]; // 嘴在頭部模型裡的位置，從頭的轉軸量起 [高, 前]
  const bite = (pitch, roll) => { const y = MOUTH[0] * cos(roll), z = MOUTH[1], hz = GRIP[2] - (y * sin(pitch) + z * cos(pitch)), { length = 1, head = [0, 0] } = shape; // 先扣掉身材表會加上的位移
    return H([MOUTH[0] * sin(roll), GRIP[1] - (y * cos(pitch) - z * sin(pitch)) - head[0], -0.3125 + (hz - head[1] + 0.3125) / length], 0, pitch, roll); };
  const tug = q => { const h = 0.5 - 0.5 * cos(q), slip = (s, o) => { const a = 2 * q + o; return { H: [s * 0.32, 0.50 - 0.11 * h, -0.74 - 0.20 * h], A: [s * 0.37, 0.14 + 0.08 * max(0, cos(a)), -0.70 - 0.08 * h + 0.15 * sin(a)] }; };
    return { ...stand(0), th: -0.24 + 0.06 * h, hip: [0, 0.75 - 0.13 * h, -0.54 - 0.22 * h], legs: [...both(s => ({ H: [s * 0.29, 0.42 - 0.03 * h, 0.12 - 0.13 * h], A: [s * 0.33, 0.14, 0.40], r: 0.165 })), slip(1, 0), slip(-1, PI)],
      thighs: STAND.thighs.map(t => ({ ...t, c: [t.c[0], t.c[1] - 0.12 * h, t.c[2] - 0.21 * h] })), tail: upTail(sin(q), -0.10 * h).map(p => [p[0], p[1], p[2] - 0.21 * h]), head: bite(0.30 - 0.07 * h, 0.09 * sin(2 * q)) }; };
  around('BiteIn', seq(5).map(i => { const t = ease((i + 1) / 6); return { ...base(body(between(stand(0), tug(0), t))), aim: t }; }), 9);
  around('Bite', seq(16).map(i => ({ ...base(body(tug(i / 16 * 2 * PI))), aim: 1, eye: i > 4 && i < 12 ? 'closed' : 'open' })), 9);
  // 追尾巴：身體彎向自己的左邊繞圈，頭轉去看尾巴。原地繞一圈踏四步，腳步直接跟著面向走，所以只要換面向就會踏步
  // 右轉由程式左右翻轉。ChaseIn 是 48 個面向各自從站直到彎身的過程，任何方向都能開始或停下
  if (shape.chase) {
    const hunt = q => { const w = walk(q); return { ...w, th: -0.06, hip: [0, w.hip[1], w.hip[2]],
      tail: [[0, 0.95, -0.86], [0.02, 0.98, -1.16], [0.10 + 0.05 * sin(q), 0.88, -1.44], [0.20 + 0.12 * sin(q), 0.86 + 0.05 * cos(q), -1.74]], head: H([0.02, 1.04 + 0.02 * cos(2 * q), 0.08], 1.05, 0.16, 0.10 + 0.03 * sin(q)) }; };
    const made = {}, at = (j, n, t) => { // 第 j 個面向(共 n 個)、彎到 t
      const yaw = j / n * 2 * PI, step = 48 / n * j % 12, key = step + '_' + t, P = hunt(-step / 12 * 2 * PI);
      const i = made[key] ??= body({ ...between(stand(0), P, t), bend: 1.45 * t }), s = Math.abs(sin(yaw)) * (cos(yaw) < 0 ? 0.55 : 0.36) * (sin(yaw) < 0 ? -1 : 1), f = base(i), h = f.head;
      return { ...f, yaw, head: { ...h, yaw: h.yaw - (1 - t) * 0.4 + (1 - t) * s, pitch: h.pitch + (1 - t) * (0.20 - 0.12 * max(0, cos(yaw))) } };
    };
    act('ChaseIn', seq(48).flatMap(j => seq(7).map(l => at(j, 48, (l + 1) / 8)))); Object.assign(acts.ChaseIn, { count: 7, dirs: 48 });
    act('Chase', seq(48).map(j => at(j, 48, 1)));
  }
  return { bodies, frames, acts };
}
