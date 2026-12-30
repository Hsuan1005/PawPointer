// 貝莉(黑狗)的外形。動作在 actions.mjs，骨架與工具在 lib.mjs；數值照三視圖量，只有耳朵改得比草圖服貼
import { spline, round, poly, EX, EY, PHI, EYEZ, skull, nose, puppy, PUP, SHAPE, faceZ, smile, line, upright, blob } from './pup.mjs';
import { COLOR, smin, smax, ell, cone, sweep, bez3, clamp, abs, norm3, lin, limb, paw, rig, STAND, headPivot, mesh, join, pack, len, mix, step, eyeKit } from './lib.mjs';
Object.assign(COLOR, { fur: '#ffffff', chin: '#8f857b', gold: '#eaa246', black: '#060606', nose: '#26282a', line: '#1a1512', white: '#ffffff', lid: '#b98a5e' });

// ---------- 頭 ----------
// 折耳：正面輪廓照草圖描，往外的同時往後斜；上緣捲過來蓋住耳窩
const EAR = round([[0.30, 2.09], [0.40, 2.185], [0.50, 2.200], [0.60, 2.180], [0.715, 2.130], [0.83, 2.050], [0.955, 1.975], [1.030, 1.925], [1.032, 1.880], [0.955, 1.852], [0.835, 1.842], [0.765, 1.800], [0.69, 1.735], [0.60, 1.700], [0.45, 1.75]]);
const HOLE = round([[0.875, 1.893], [0.80, 1.950], [0.70, 2.015], [0.60, 2.045], [0.50, 2.040], [0.50, 1.93], [0.58, 1.835], [0.66, 1.815], [0.735, 1.835], [0.81, 1.868]]);
const SWEEP = 0.60, CS = Math.cos(SWEEP), earZ = p => (p[2] - 0.115 + (p[0] - 0.45) * Math.tan(SWEEP) + 1.6 * (p[1] - 1.96) ** 2) * CS; // 到耳朵中央曲面的距離
const earThick = p => mix(0.150, 0.050, clamp((p[0] - 0.50) / 0.5) ** 1.4) * mix(0.5, 1, step(1.76, 2.02, p[1]));
const near = (p, m) => Math.max(0.28 - p[0], p[0] - 1.05, 1.66 - p[1], p[1] - 2.22) > m;
const ear = p => {
  if (near(p, 0.2)) return Math.max(0.28 - p[0], p[0] - 1.05, 1.66 - p[1], p[1] - 2.22);
  const h = earThick(p), e = h * 0.96, a = poly(p[0], p[1], EAR) + e, b = Math.abs(earZ(p)) - h + e;
  return Math.min(Math.max(a, b), 0) + len(Math.max(a, 0), Math.max(b, 0)) - e;
};
// 上緣往前捲的厚邊
const RIM = t => [bez3(0.41, 0.58, 0.80, 0.975, t), bez3(2.085, 2.155, 2.022, 1.914, t), bez3(0.185, 0.185, 0.08, -0.29, t)], rim = p => sweep(p, RIM, t => 0.082 - 0.047 * t).d, LOBE = t => [bez3(0.60, 0.66, 0.73, 0.83, t), bez3(1.815, 1.775, 1.825, 1.895, t), bez3(-0.04, -0.05, -0.09, -0.16, t)], lobe = p => sweep(p, LOBE, t => 0.050 - 0.016 * t).d;
const holeIn = p => near(p, 0.05) ? 0.05 : poly(p[0], p[1], HOLE), holeFloor = p => -earThick(p) * 0.30 - earZ(p); // 耳窩的範圍與底面
// 耳朵先照草圖張開的樣子做，再順著頭側垂下來：DROOP 往下垂、TWIST 耳窩朝頭蓋(弧度)，HX, HY 為耳根
const DROOP = 0.7, TWIST = 0.4, HX = 0.44, HY = 2.03;
const toEar = p => { // 把垂下的耳朵轉回張開的位置
  let x = p[0] - HX, y = p[1] - HY, z = p[2]; const r = len(x, y), k = step(-0.1, 0.42, r), a = DROOP * (0.35 + 0.65 * k), c = Math.cos(a), n = Math.sin(a);
  [x, y] = [x * c - y * n + HX, x * n + y * c + HY];
  const zc = 0.115 - (x - 0.45) * Math.tan(SWEEP), b = TWIST * k, cb = Math.cos(b), sb = Math.sin(b), Y = y - 1.98, Z = z - zc;
  return [x, Y * cb + Z * sb + 1.98, -Y * sb + Z * cb + zc];
};
const head = p0 => { const p = abs(p0), e = p[1] > 1.2 && p[0] > 0.2 ? toEar(p) : p; return smin(skull(p), smin(smax(ear(e), -smax(holeIn(e), holeFloor(e), 0.05), 0.035), near(e, 0.3) ? 9 : smin(rim(e), lobe(e), 0.02), 0.075), 0.03); };

// ---------- 身體 ----------
const POSE = puppy([[0, 0.95, -0.90], [0, 0.90, -1.13], [0, 0.46, -1.13], [0, 0.360, -1.385]]); // 三視圖的站姿
const pose = rig({ head, paint: () => [], toes: false, soft: 0.11, blend: { tail: 0.03 },
  ...PUP,
  tailR: t => 0.095 + 0.060 * step(0, 0.45, t) - 0.100 * clamp((t - 0.62) / 0.38) ** 2, tailW: () => 0.80,
});

// ---------- 顏色：深炭色為底，胸口、腳、口鼻柔和地染上暖棕 ----------
const FUR = lin('#332f2a'), BROWN = lin('#59382b'), INNER = lin('#3f2e2d'), CHIN = lin('#d0c4b4'), TAN = lin('#7c5642');
const tint = (p, S, P) => { // S、P 為身體的形體與姿勢，沒有給就是頭
  const a = abs(p), o = S ? S.local(p) : p; let k = 0, inner = 0, c = 0;
  if (S) {
    const chest = 0.85 * (1 - step(0.55, 1.2, len(o[0] / 0.37, (o[1] - 0.66) / 0.33))) * step(0.02, 0.26, o[2]) * (P.stand ? 1 : step(-0.01, 0.05, S.legs(p)));
    const belly = upright(P) * (1 - step(0.24, 0.44, o[1])) * (1 - step(0.30, 0.42, Math.abs(o[0]))) * step(-0.80, -0.62, o[2]);
    k = Math.max(chest, belly);
    for (const L of P.legs) { // 腳：沿著腿往上漸漸變回黑色
      const v = L.H.map((h, i) => h - L.A[i]), s = v.reduce((n, x, i) => n + x * (p[i] - L.A[i]), 0) / len(...v);
      k = Math.max(k, (1 - step(0.08, 0.26, s)) * (1 - step(0.04, 0.10, limb(p, L))));
    }
    k *= 1 - step(-0.02, 0.03, 0.03 - S.tail(p).d);
  } else {
    k = Math.max(0.58 * (1 - step(0.25, 1.15, blob(p, [0, 1.18, 0.78], [0.52, 0.29, 0.42]))), 0.2 * (1 - step(0, 1, blob(a, [0.28, 1.865, 0.70], [0.17, 0.13, 0.3]))));
    c = step(-0.004, 0.022, chin(p));
    const e = toEar(a); if (!near(e, 0)) inner = step(0.0, 0.03, -holeIn(e)) * step(-0.015, 0.03, earThick(e) * 0.45 - earZ(e)) * step(-0.62, -0.5, earZ(e) / earThick(e));
  }
  return FUR.map((v, i) => mix(mix(v, (S ? mix(BROWN[i], TAN[i], 0.6 * step(0.28, 0.6, o[1])) : TAN[i]), k), INNER[i], inner)).map((v, i) => mix(v, CHIN[i], c));
};
// 大面積的明暗：耳背較亮，背脊與尾巴上緣較暗
const bodyShade = (p, S, P) => {
  const o = S.local(p), x = Math.abs(o[0]), up = upright(P); // 坐下、趴著或前掌往前拍時，腿內側不用再加深
  return (1 - 0.35 * step(0.86, 1.0, -o[2]) * step(0.25, 0.4, o[1]) * step(0.12, 0.2, x)) * (1 - 0.6 * step(0.88, 1.08, o[1]) * step(0.1, 0.35, o[2]))
    * (1 - 0.22 * step(0.8, 1.10, o[1]) * step(0, 0.3, -o[2]) - 0.22 * step(0.8, 1.05, -o[2]) * step(0.45, 0.75, o[1]))
    * (1 - 0.55 * (1 - step(0, 0.55, skull(S.inHead(p)))) * (1 - step(0.1, 0.35, o[2]))) // 頭擋住的光
    * (1 - (P.stand ? 0.85 : 0.4) * up * (1 - step(0.18, p[2] < -0.4 ? 0.37 : 0.32, Math.abs(p[0]))) * (1 - step(0.3, 0.42, p[1]))); // 兩腿內側；動起來時淡一點，腳掌才不會變成全黑
};
const headShade = p => {
  const a = abs(p), e = toEar(a);
  return (1 - 0.28 * step(-0.05, 0.4, -p[2]) * (1 - step(0.55, 0.65, a[0]))) * (1 - 0.15 * (1 - step(0.4, 1, blob(a, [0.63, 1.90, 0.16], [0.20, 0.27, 0.26])))) + 0.6 * (1 - step(0.3, 1.1, blob(a, [0.335, 1.80, 0.66], [0.25, 0.15, 0.3]))) + 0.7 * step(0.55, 0.75, e[0]) * (near(e, 0) ? 0 : step(0, 0.06, -earZ(e)));
};
// 網格先算好凹處的陰影(存在頂點顏色)，這裡再乘上毛色；A 為遮蔽程度，讓暗處的反光也變弱
const dye = (m, S, P) => {
  m.A = [];
  for (let i = 0; i < m.C.length; i += 3) {
    const p = m.P.slice(i, i + 3), c = tint(p, S, P), ao = m.C[i];
    const lift = S ? 0 : Math.max(0.7 * step(-0.004, 0.022, chin(p)), 0.95 * (p[2] < 0.3 ? 0 : 1 - step(1.3, 2.4, len(Math.abs(p[0]) - EX, p[1] - EY) / 0.165))); // 下巴與眼睛周圍不要太暗
    const k = S ? bodyShade(p, S, P) * ao : headShade(p) * mix(ao, 1, lift);
    m.A.push(Math.min(1, k) ** 1.2); for (let j = 0; j < 3; j++) m.C[i + j] = c[j] * k;
  }
  return m;
};

// ---------- 五官 ----------
const E = eyeKit({ x: EX, y: EY, z: EYEZ, phi: PHI, skull, edge: 0.03, dome: 0.035, rate: 0.7, ink: 'lid' });
const eyes = () => join(...[1, -1].flatMap(s => [
  E.decal(s, 0, 0, 0.170, 0.160, 0.012, 'line'), E.decal(s, 0, 0, 0.164, 0.154, 0.016, 'gold'), E.decal(s, s * -0.026, 0.002, 0.139, 0.139, 0.020, 'black'),
]));
const lights = () => join(...[1, -1].map(s => E.decal(s, s * -0.026 - (s > 0 ? 0.064 : 0.036), 0.068, 0.037, 0.037, 0.024, 'white', 0.004)));
const mouth = () => join(line(t => { const x = mix(-0.285, 0.285, t); return [x, smile(x)]; }, 0.0050, 90), line(t => [0, mix(1.330, 1.235, t)], 0.0055, 12));
const chin = p => p[2] < 0.5 ? -1 : Math.min(smile(p[0]) - p[1], 0.1 * (1 - len(p[0] / 0.142, (p[1] - 1.155) / (p[1] > 1.155 ? 0.13 : 0.078))));

// ---------- 交給公版的介面 ----------
const solo = { scene: head, toes: () => 0 }, HEADBOX = [[-1.15, 0.88, -0.62], [1.15, 2.36, 1.1]];
const headMesh = (cell, occ = solo) => dye(mesh(head, ...HEADBOX, [], occ, cell)), noseMesh = (cell, occ = solo) => mesh(nose, [-0.2, 1.22, 0.78], [0.2, 1.55, 1.1], [['nose', () => 1]], occ, cell);
const bodyMesh = (P, cell, box) => { const S = pose(P); return dye(mesh(S.body, ...box, [], S, cell), S, P); };
export default {
  title: '貝莉 3D 模型',
  shape: { ...SHAPE, hang: 1, chase: true }, // 身材表，說明在 actions.mjs
  mats: [['Clay', 0.48, 0, 0.95], ['Glossy', 0.26, 0, 0.32], ['Light', 0.5, 0.8, 1], ['Body', 0.47, 0, 0.8], ['Line', 0.5, 0, 0.5]], bodyMat: 3,
  look: { soft: 0.12, side: 0.9, dim: [0.38, 0.47], sun: 1.2, env: 1.08, boxes: [[-5, 8, 7, 11, 6, 6], [9, 4, -4, 3, 9, 1.5], [-9, 4, -4, 3, 9, 1.5]] },
  view: [[0, 245.5, 541], [82 * Math.PI / 180, 650, 542], [Math.PI, 1099.5, 541]],
  body: bodyMesh,
  parts: () => ({ // mat 為材質編號，eye 表示只在那種眼神出現
    head: { m: headMesh(0.02), mat: 0 }, nose: { m: noseMesh(0.02), mat: 1 }, mouth: { m: mouth(), mat: 4 },
    open: { m: eyes(), mat: 1, eye: 'open' }, lights: { m: lights(), mat: 2, eye: 'open' }, closed: { m: E.closed(), mat: 4, eye: 'closed' }, dizzy: { m: E.dizzy(), mat: 4, eye: 'dizzy' },
  }),
  nodes: cell => { // 站姿的完整模型(GLB)
    const S = pose(POSE);
    return [
      { name: 'Body', m: bodyMesh(POSE, cell, [[-0.72, -0.08, -1.62], [0.72, 1.35, 0.65]]), mat: 3 },
      { name: 'Head', m: headMesh(cell * 0.72, S), mat: 0, pivot: headPivot },
      { name: 'Nose', m: noseMesh(cell * 0.7, S), mat: 1, parent: 'Head' },
      { name: 'Eyes', m: eyes(), mat: 1, parent: 'Head' },
      { name: 'Mouth', m: mouth(), mat: 4, parent: 'Head' },
      { name: 'EyeLights', m: lights(), mat: 2, parent: 'Head' },
    ];
  },
};
