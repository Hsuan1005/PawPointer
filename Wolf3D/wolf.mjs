// 波萬(小狼)的外形。動作在 actions.mjs，骨架與工具在 lib.mjs
import { COLOR, len, mix, clamp, step, smin, smax, ell, cone, sweep, bez2, abs, tri, curve, paw, limb, STAND, headPivot, rig, inEll, mesh, join, eyeKit } from './lib.mjs';
Object.assign(COLOR, { fur: '#7a4d56', dark: '#49362f', cream: '#e2d2bf', ear: '#b48d8a', gold: '#e0a03a', black: '#030303', white: '#ffffff', line: '#2a1a1c' });

// ---------- 頭 ----------
const EC = Math.cos(0.471), ES = Math.sin(0.471), earUV = p => [p[0] * EC - p[2] * ES, p[1], p[0] * ES + p[2] * EC]; // 耳朵朝外側轉 27 度
const EARIN = [[0.468, 1.970], [0.396, 2.340], [0.226, 2.165]]; // 耳窩的形狀，照草圖正面與側面描
const earIn = q => tri(q[0], q[1], EARIN) - 0.034, earFloor = q => 0.360 - q[2];
const earCut = q => smax(earIn(q), earFloor(q), 0.10);
const ear = p => { const q = earUV(p); return sweep([q[0], q[1], q[2] * 1.3], t => [bez2(0.354, 0.346, 0.413, t), bez2(1.95, 2.20, 2.385, t), 1.3 * mix(0.290, 0.376, t)], t => 0.254 - 0.02 * t - 0.134 * t ** 2.2).d; };
const EX = 0.334, EY = 1.608, PHI = 0.41, HC = Math.cos(PHI), HS = Math.sin(PHI); // 眼睛的位置與朝向
const skull = p => {
  let d = ell([p[0], p[1], p[2] + 0.052 * Math.exp(-(((Math.abs(p[0]) - 0.38) / 0.23) ** 2) - ((p[1] - 1.58) / 0.24) ** 2) * step(0.1, 0.6, p[2])], [0, 1.65, 0.17], [0.675, 0.605, 0.595]); // 眼窩略往後退，額頭中央維持飽滿
  d = smin(d, ell(p, [0, 1.36, 0.15], [0.695, 0.335, 0.48]), 0.12);
  const x = Math.abs(p[0]) - EX, r = len(x / 0.165, (p[1] - EY) / 0.17); // 眼窩：眼睛底下的臉是朝外側轉的平面
  d = smax(d, x * HS + (p[2] - 0.620) * HC - 0.14 * Math.max(0, r - 0.95), 0.03);
  d = smin(d, ell(p, [0, 1.305, 0.525], [0.40, 0.245, 0.415]), 0.12);
  return smin(d, cone(p, [0, 1.520, 0.66], [0, 1.448, 0.878], 0.095, 0.068), 0.08); // 鼻樑：窄而挺
};
const head = p0 => {
  const p = abs(p0); let d = skull(p);
  d = smin(d, cone(p, [0.47, 1.68, 0.02], [0.750, 1.522, -0.04], 0.17, 0.055), 0.10);
  d = smin(d, cone(p, [0.44, 1.32, 0.04], [0.735, 1.362, -0.02], 0.228, 0.055), 0.10);
  return smax(smin(d, ear(p), 0.13), -earCut(earUV(p)), 0.03);
};
const LIP = [[0, 1.47], [0.15, 1.464], [0.23, 1.436], [0.31, 1.402], [0.385, 1.388], [0.45, 1.402], [0.53, 1.434], [0.60, 1.444], [0.9, 1.43]];
const headPaint = [
  ['dark', p => { const x = Math.abs(p[0]); return Math.min((p[1] - 2.15) - (0.69 - x) * 0.57, x - 0.2); }],
  ['ear', p => { const q = abs(p); const w = earUV(q); return Math.min(0.004 - earIn(w), 0.075 - earFloor(w)); }],
  ['cream', p => smin(curve(LIP, Math.abs(p[0])) - p[1], (p[2] - 0.32 - 2.2 * (p[1] - 1.28) ** 2) * 0.9, 0.13)],
];

// ---------- 身體 ----------
const paint = (P, X) => {
  const tailTip = p => { // 尾尖的花邊：繞著尾巴一圈的小波浪
    const { t } = X.tail(p), c = X.TC(t), e = X.TC(t + 0.01), dy = e[1] - c[1], dz = e[2] - c[2], a = Math.atan2((p[0] - c[0]) * 0.8, ((p[1] - c[1]) * -dz + (p[2] - c[2]) * dy) / (len(dy, dz) || 1));
    return t - 0.80 + 0.045 * Math.cos(a) + 0.032 * Math.abs(Math.cos(a * 3));
  };
  const chest = o => { const y = o[1], w = curve([[0.30, 0.10], [0.42, 0.24], [0.55, 0.305], [0.74, 0.335], [0.92, 0.305], [1.04, 0.27], [1.3, 0.25]], y); return Math.min((w - Math.abs(o[0])) * 0.8, o[2] - 0.1, y - 0.25); };
  const paint = P.stand ? [
    ['cream', p => chest(X.local(p))],
    ['cream', p => { const o = X.local(p); return Math.min(0.415 - o[1] - 0.25 * (o[2] + 0.33) ** 2, 0.29 - Math.abs(o[0]), o[2] + 0.66, o[1] - 0.27, X.legs(p) - 0.05); }],
  ] : [
    ['cream', p => { const o = X.local(p); return Math.min((0.30 - Math.abs(o[0])) * 0.8, smax(o[2] - 0.12, 0.50 - o[1], 0.1), o[2] + 0.72, P.air ? 0.92 - o[1] : 1); }], // 被抱起來時看得到後頸，那裡是背毛的顏色
    ['fur', p => 0.022 - X.legs(p)],
  ];
  paint.push(['dark', p => inEll(X.local(p), [0, 1.19, -0.50], [0.47, 0.27, 0.34])]);
  if (!P.stand) paint.push(['fur', p => 0.02 - X.tail(p).d]);
  for (const L of P.legs) paint.push(['dark', p => Math.min(0.07 - paw(p, L)[1], 0.03 - limb(p, L))]);
  paint.push(['dark', p => Math.min(0.03 - X.tail(p).d, tailTip(p))]);
  return paint;
};
const pose = rig({ head, paint,
  torso: (o, a) => {
    let d = cone([a[0] / 1.2, a[1], a[2]], [0, 0.775, 0.045], [0, 0.77, -0.55], 0.425, 0.42);
    d = smin(d, ell(a, [0, 1.0, 0.09], [0.41, 0.26, 0.375]), 0.10); // 脖子
    return smin(d, ell(a, [0, 0.60, -0.33], [0.36, 0.28, 0.42]), 0.10); // 肚子微微下垂
  },
  tailR: t => 0.09 + 0.078 * step(0, 0.62, t) - 0.036 * clamp((t - 0.6) / 0.4) ** 2, tailW: t => 0.8 + 0.2 * step(0.6, 1, t),
});

// ---------- 五官 ----------
const face = (x, y) => { let z = 1.3; for (let i = 0; i < 60; i++) { const d = skull([Math.abs(x), y, z]); if (d < 1e-4) break; z -= d * 0.9; } return z; };
const E = eyeKit({ x: EX, y: EY, z: face(EX, EY), phi: PHI, skull });
const eyes = () => join(...[1, -1].flatMap(s => [
  E.decal(s, 0, 0, 0.164, 0.163, 0.003, 'black'), // 深色眼線
  E.decal(s, 0, 0, 0.157, 0.156, 0.008, 'gold'),
  E.decal(s, s * -0.024, -0.016, 0.128, 0.132, 0.013, 'black'), // 瞳孔偏下，看著地上的點
]));
const lights = () => join(...[1, -1].map(s => E.decal(s, s * -0.027 - 0.046, 0.058, 0.036, 0.038, 0.018, 'white', 0.004)));
const noseF = p => smin(ell(p, [0, 1.424, 0.944], [0.127, 0.066, 0.074]), ell(p, [0, 1.388, 0.938], [0.078, 0.057, 0.066]), 0.05);

// ---------- 交給公版的介面 ----------
const HEADBOX = [[-0.9, 0.85, -0.55], [0.9, 2.6, 1.1]], NOSEBOX = [[-0.2, 1.25, 0.75], [0.2, 1.55, 1.1]];
const solo = { scene: head, toes: () => 0 };
export default {
  title: '波萬 3D 模型', shape: {}, // 身材表：空白 = 骨架的標準身材
  mats: [['Clay', 0.46, 0, 1], ['Glossy', 0.2, 0, 0.4], ['Light', 1, 1, 1]], look: {}, view: {}, bodyMat: 0,
  body: (P, cell, box) => { const S = pose(P); return mesh(S.body, ...box, S.paint, S, cell); },
  parts: cell => ({ // mat 為材質編號，eye 表示只在那種眼神出現
    head: { m: mesh(head, ...HEADBOX, headPaint, solo, cell * 0.85), mat: 0 }, nose: { m: mesh(noseF, ...NOSEBOX, [['black', () => 1]], solo, 0.025), mat: 1 },
    open: { m: eyes(), mat: 1, eye: 'open' }, lights: { m: lights(), mat: 2, eye: 'open' }, closed: { m: E.closed(), mat: 0, eye: 'closed' }, dizzy: { m: E.dizzy(), mat: 0, eye: 'dizzy' },
  }),
  nodes: cell => { // 站姿的完整模型(GLB)
    const S = pose(STAND);
    return [
      { name: 'Body', m: mesh(S.body, [-0.7, -0.08, -1.55], [0.7, 1.35, 0.65], S.paint, S, cell), mat: 0 },
      { name: 'Head', m: mesh(head, ...HEADBOX, headPaint, S, cell), mat: 0, pivot: headPivot },
      { name: 'Nose', m: mesh(noseF, ...NOSEBOX, [['black', () => 1]], S, cell), mat: 1, parent: 'Head' },
      { name: 'Eyes', m: eyes(), mat: 1, parent: 'Head' },
      { name: 'EyeLights', m: lights(), mat: 2, parent: 'Head' },
    ];
  },
};
