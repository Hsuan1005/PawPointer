// 溫尼(灰狼)的外形：身體用幼犬體型(pup.mjs)，這裡只有圓立耳、腮毛、垂尾、清晰的色塊與五官
import { COLOR, smin, smax, cone, abs, clamp, curve, limb, rig, mesh, join, len, step, eyeKit } from './lib.mjs';
import { neckShade, uprightEar, animal, PHI, skull, PUP, faceZ } from './pup.mjs';
Object.assign(COLOR, { fur: '#a08d7f', dark: '#6f5549', cream: '#eae2d3', black: '#0f0e0e', nose: '#302f2e', white: '#ffffff', lid: '#3b2c28' });

const EAR = uprightEar({ top: 2.492, bottom: 1.785, face: 0.60, floor: 0.375, cap: 0.478,
  rows: [[2.435, 0.415, 0.618, 0.065, 0.255], [2.405, 0.372, 0.632, 0.045, 0.275], [2.345, 0.302, 0.660, 0.005, 0.290], [2.285, 0.247, 0.678, -0.030, 0.310], [2.225, 0.21, 0.688, -0.055, 0.335], [2.075, 0.19, 0.694, -0.095, 0.320], [1.985, 0.21, 0.688, -0.105, 0.21], [1.925, 0.25, 0.68, -0.095, 0.165], [1.865, 0.32, 0.662, -0.080, 0.140], [1.825, 0.37, 0.635, -0.05, 0.115]],
  hole: [[0.320, 2.35], [0.205, 2.30], [0.120, 2.17], [0.15, 2.00], [0.375, 1.90], [0.425, 2.11], [0.385, 2.265]] });
const face = p => smin(smin(skull(p), cone(p, [0.52, 1.56, 0.03], [0.782, 1.482, 0.0], 0.17, 0.028), 0.10), cone(p, [0.50, 1.29, 0.06], [0.742, 1.322, 0.04], 0.20, 0.034), 0.09); // 臉與兩撮腮毛
const head = p0 => { const p = abs(p0); return smin(face(p), EAR.d(p), 0.03); };
const headPaint = [
  ['cream', p => { const x = Math.abs(p[0]), eye = 1 - len((x - 0.31) / (x < 0.31 ? 0.166 : 0.225), (p[1] - 1.642) / 0.25), cheek = 1 - len(Math.min(0, p[2] - 0.56) / 0.25, (p[1] - 1.215) / (p[1] > 1.215 ? 0.20 + 0.10 * step(0.09, 0.20, x) : 0.26)); // 眼睛周圍與臉頰連成一片
    return Math.min(smax(eye * 0.2, cheek * 0.28, 0.03), p[2] - 0.05); }],
  ['dark', p0 => { const p = abs(p0); return EAR.far(p) > 0.1 ? -0.1 : face(p) - EAR.d(p); }],
  ['cream', p0 => { const p = abs(p0); return Math.min(0.020 - EAR.edge(p), EAR.front(p) + 0.05, face(p) - 0.006, 0.1 - EAR.far(p)); }],
];

// 垂下的尾巴，尾尖是奶油色的花邊
const TAIL = [[0, 0.98, -0.86], [0, 0.99, -1.12], [0, 0.66, -1.09], [0, 0.38, -1.33]];
const CHEST = [[0.29, 0], [0.33, 0.07], [0.38, 0.165], [0.46, 0.215], [0.55, 0.265], [0.70, 0.335], [0.85, 0.32], [1.0, 0.27], [1.3, 0.25]];
const paint = (P, X) => {
  const tip = p => { const { t } = X.tail(p), c = X.TC(t), e = X.TC(t + 0.01), dy = e[1] - c[1], dz = e[2] - c[2], a = Math.atan2(p[0] - c[0], ((p[1] - c[1]) * -dz + (p[2] - c[2]) * dy) / (len(dy, dz) || 1)); return t - 0.86 + 0.05 * Math.abs(Math.cos(a * 2.5)); };
  const legs = p => X.legs(p) - 0.03, list = [
    ['cream', p => { const o = X.local(p); return Math.min((curve(CHEST, o[1]) - Math.abs(o[0])) * 0.8, o[2] - 0.08 - 1.6 * Math.max(0, o[1] - 0.93), P.stand ? 1 : legs(p)); }],
    ['cream', p => { const o = X.local(p); return Math.min(0.42 - o[1] - 0.25 * (o[2] + 0.33) ** 2, 0.33 - Math.abs(o[0]), o[2] + 0.56, 0.12 - o[2], legs(p)); }],
  ];
  if (!P.stand) list.push(['fur', p => 0.02 - X.tail(p).d]);
  for (const L of P.legs) { const v = L.H.map((h, i) => h - L.A[i]), l = len(...v); list.push(['cream', p => Math.min(0.065 - v.reduce((n, q, i) => n + q * (p[i] - L.A[i]), 0) / l, 0.05 - limb(p, L))]); } // 襪子
  list.push(['cream', p => Math.min(0.03 - X.tail(p).d, tip(p))]);
  return list;
};
const pose = rig({ head, paint, blend: { tail: 0.03 }, ...PUP, carve: (p, P) => 0.4 * PUP.carve(p, P), tailR: t => 0.105 + 0.062 * step(0.1, 0.7, t) - 0.050 * clamp((t - 0.75) / 0.25) ** 2, tailW: () => 0.78 });

// ---------- 五官 ----------
const EX = 0.308, EY = 1.590, E = eyeKit({ x: EX, y: EY, z: faceZ(EX, EY), phi: PHI, skull, edge: 0.03, dome: 0.03, span2: 0.014, rate: 0.7, ink: 'lid' });
const flat = eyeKit({ x: EX, y: EY, z: faceZ(EX, EY), phi: PHI, skull: p => (p[0] - EX) * Math.sin(PHI) + (p[2] - faceZ(EX, EY)) * Math.cos(PHI), edge: 0.06, dome: 0.03, span2: 0.014, rate: 1 }); // 鏡片貼在平面上，輪廓才會是正圓
const eyes = () => join(...[1, -1].map(s => flat.decal(s, 0, 0, 0.104, 0.113, 0.006, 'black')));
const lights = () => join(...[1, -1].map(s => flat.decal(s, -0.030, 0.050, 0.025, 0.026, 0.010, 'white', 0.004)));

export default animal({ title: '溫尼 3D 模型', head, tail: TAIL, eyes, lights, E, shape: { hang: 1, chase: true },
  bodyOf: (P, cell, box) => { const S = pose(P); return neckShade(mesh(S.body, ...box, S.paint, S, cell), S, P); }, headOf: (cell, occ, box) => mesh(head, ...box, headPaint, occ, cell),
  mats: [['Clay', 0.5, 0, 0.8], ['Glossy', 0.2, 0, 0.25], ['Light', 0.5, 0.8, 1], ['Body', 0.5, 0, 0.8], ['Line', 0.5, 0, 0.5]], look: { soft: 0.12, dim: [0.74, 0.96], boxes: [[-2.5, 7.5, 8, 6, 6, 5.5], [9, 5, -3, 2, 8, 1.6], [-9, 5, -3, 2, 8, 1.6]], sun: 2.36, key: '#f8fbff', side: 0.85, high: 2.4, env: 0.25, hemi: ['#fbf8f6', '#fff4ea', 1.0] } });
