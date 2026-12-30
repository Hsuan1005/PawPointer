// 黑狗的外形。動作在 actions.mjs，骨架與工具在 lib.mjs；數值照三視圖量，只有耳朵改得比草圖服貼
import { COLOR, smin, smax, ell, cone, sweep, bez3, clamp, abs, norm3, lin, limb, paw, rig, STAND, headPivot, mesh, join, pack, len, mix, step, eyeKit } from './lib.mjs';
Object.assign(COLOR, { fur: '#ffffff', chin: '#8f857b', gold: '#eaa246', black: '#060606', nose: '#26282a', line: '#1a1512', white: '#ffffff', lid: '#b98a5e' });

// 平滑通過各點的曲線(自然三次樣條)，曲率連續，表面不會有折痕
const spline = pts => {
  const n = pts.length, x = pts.map(p => p[0]), y = pts.map(p => p[1]), m = Array(n).fill(0), u = Array(n).fill(0);
  for (let i = 1; i < n - 1; i++) { const s = (x[i] - x[i - 1]) / (x[i + 1] - x[i - 1]), p = s * m[i - 1] + 2; m[i] = (s - 1) / p; u[i] = (6 * ((y[i + 1] - y[i]) / (x[i + 1] - x[i]) - (y[i] - y[i - 1]) / (x[i] - x[i - 1])) / (x[i + 1] - x[i - 1]) - s * u[i - 1]) / p; }
  for (let i = n - 2; i >= 0; i--) m[i] = m[i] * m[i + 1] + u[i];
  return v => { v = clamp(v, x[0], x[n - 1]); let i = 0; while (i < n - 2 && v > x[i + 1]) i++; const h = x[i + 1] - x[i], a = (x[i + 1] - v) / h, b = 1 - a; return a * y[i] + b * y[i + 1] + ((a ** 3 - a) * m[i] + (b ** 3 - b) * m[i + 1]) * h * h / 6; };
};

// ---------- 頭 ----------
// 變形的橢球：每個高度的寬、深、前後位置各有一條曲線，正面與側面的輪廓才會和草圖一致
const YC = 1.61, RY = 0.638;
const HW = spline([[-1, 0.90], [-0.82, 0.845], [-0.57, 0.800], [-0.31, 0.756], [-0.063, 0.696], [0.126, 0.677], [0.45, 0.690], [0.85, 0.755], [1, 0.78]]);
const HD = spline([[-1, 0.42], [-0.85, 0.475], [-0.69, 0.588], [-0.3, 0.605], [0, 0.600], [0.25, 0.602], [0.5, 0.618], [0.8, 0.620], [1, 0.60]]);
const HZ = spline([[-1, 0.32], [-0.85, 0.245], [-0.69, 0.210], [-0.45, 0.175], [0, 0.170], [0.25, 0.178], [1, 0.160]]);
const EX = 0.337, EY = 1.590, PHI = 0.49, HC = Math.cos(PHI), HS = Math.sin(PHI), EYEZ = 0.628;
const skull = p => {
  const s = (p[1] - YC) / RY, c = clamp(s, -1, 1), w = HW(c), h = HD(c) * 0.985, z = p[2] - HZ(c), q = len(s, p[0] / w, z / h);
  let d = q < 1e-6 ? -0.5 : q * (q - 1) / len(s / RY, p[0] / w ** 2, z / h ** 2);
  const x = Math.abs(p[0]) - EX, r = len(x / 0.165, (p[1] - EY) / 0.165);
  d = smax(d, x * HS + (p[2] - EYEZ) * HC - 0.09 * Math.max(0, r - 0.80) ** 2, 0.05); // 眼睛底下的臉朝外側轉
  d = smin(d, cone([p[0] / 1.4, p[1], p[2]], [0, 1.205, 0.43], [0, 1.30, 0.785], 0.208, 0.156), 0.15); // 口鼻
  return smin(d, cone(p, [0, 1.475, 0.58], [0, 1.42, 0.84], 0.145, 0.085), 0.12); // 鼻樑
};
// 折耳：正面輪廓照草圖描，往外的同時往後斜；上緣捲過來蓋住耳窩
const round = (pts, k = 5) => pts.flatMap((p, i) => { const n = pts.length, a = pts[(i + n - 1) % n], c = pts[(i + 1) % n], d = pts[(i + 2) % n]; return [...Array(k).keys()].map(j => { const t = j / k; return [0, 1].map(q => 0.5 * (2 * p[q] + (c[q] - a[q]) * t + (2 * a[q] - 5 * p[q] + 4 * c[q] - d[q]) * t * t + (3 * p[q] - a[q] - 3 * c[q] + d[q]) * t ** 3)); }); });
const poly = (x, y, v) => { let d = 1e9, s = 1; for (let i = 0, j = v.length - 1; i < v.length; j = i++) { const ex = v[j][0] - v[i][0], ey = v[j][1] - v[i][1], wx = x - v[i][0], wy = y - v[i][1], t = clamp((wx * ex + wy * ey) / (ex * ex + ey * ey)); d = Math.min(d, (wx - ex * t) ** 2 + (wy - ey * t) ** 2); const a = y >= v[i][1], b = y < v[j][1], c = ex * wy > ey * wx; if (a && b && c || !a && !b && !c) s = -s; } return s * Math.sqrt(d); };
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
const nose = p => smin(ell(p, [0, 1.430, 0.930], [0.128, 0.070, 0.072]), ell(p, [0, 1.390, 0.925], [0.092, 0.066, 0.062]), 0.05);

// ---------- 身體 ----------
// 三視圖的站姿
const POSE = { ...STAND,
  legs: [...[1, -1].map(s => ({ H: [s * 0.342, 0.56, 0.105], A: [s * 0.313, 0.14, 0.100], r: 0.168 })), ...[1, -1].map(s => ({ H: [s * 0.325, 0.50, -0.740], A: [s * 0.304, 0.14, -0.722], r: 0.152 }))],
  thighs: [1, -1].map(s => ({ c: [s * 0.27, 0.60, -0.70], r: [0.235, 0.36, 0.25] })), tail: [[0, 0.95, -0.90], [0, 0.90, -1.13], [0, 0.46, -1.13], [0, 0.360, -1.385]] };
const pose = rig({ head, paint: () => [], toes: false, soft: 0.11, blend: { tail: 0.03 },
  torso: (o, a) => {
    const d = cone([a[0] / mix(1.15, 1.21, clamp(-o[2] / 0.6)), a[1], a[2]], [0, 0.76, 0.0], [0, 0.76, -0.55], 0.46, 0.425);
    return smin(d, ell(a, [0, 0.90, 0.13], [0.42, 0.24, 0.335]), 0.10); // 前胸
  },
  extra: (p, L, i) => i < 2 ? 9 : ell(p, [L.A[0] + Math.sign(L.A[0]) * 0.014, L.A[1] + 0.06, L.A[2] - 0.033], [0.142, 0.15, 0.130]), // 後腳跟
  carve: (p, P) => { let d = 0; for (const L of P.legs.slice(0, 2)) { const q = paw(p, L); if (q[1] < 0.02 && q[2] > 0 && Math.abs(q[0]) < 0.12) for (const k of [-0.052, 0.052]) d += 0.011 * Math.exp(-(((q[0] - k) / 0.016) ** 2)) * step(0.06, 0.14, q[2]) * (1 - step(-0.05, 0.01, q[1])); } return d; }, // 腳趾的淺溝
  tailR: t => 0.095 + 0.060 * step(0, 0.45, t) - 0.100 * clamp((t - 0.62) / 0.38) ** 2, tailW: () => 0.80,
});

// ---------- 顏色：深炭色為底，胸口、腳、口鼻柔和地染上暖棕 ----------
const FUR = lin('#332f2a'), BROWN = lin('#59382b'), INNER = lin('#3f2e2d'), CHIN = lin('#d0c4b4'), TAN = lin('#7c5642'), blob = (p, c, r) => len((p[0] - c[0]) / r[0], (p[1] - c[1]) / r[1], (p[2] - c[2]) / r[2]);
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
const upright = P => step(0.5, 0.72, P.hip[1]) * (1 - step(0.13, 0.22, Math.abs(P.th))) * (P.ball ? 1 - (P.curl ?? 1) : 1); // 四腳站著的程度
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
const faceZ = (x, y) => { let z = 1.3; for (let i = 0; i < 80; i++) { const d = skull([Math.abs(x), y, z]); if (d < 1e-4) break; z -= d * 0.7; } return z; };
const smile = x => { x = Math.abs(x); return 1.237 - 0.0525 * Math.sin(Math.PI / 2 * clamp(x / 0.175)) + 0.075 * clamp((x - 0.165) / 0.125) ** 2; }; // 嘴線
function line(path, w, N) { // 沿著臉畫的細線，兩端收尖
  const g = [], parts = [], nn = new Map(), at = (x, y) => [x, y, faceZ(x, y)];
  for (let i = 0; i <= N; i++) { const t = i / N, c = path(t), a = path(t - 0.01), b = path(t + 0.01), l = len(b[0] - a[0], b[1] - a[1]), nx = -(b[1] - a[1]) / l, ny = (b[0] - a[0]) / l, r = w * Math.sqrt(clamp(Math.min(t, 1 - t) * 8, 0.03)); g.push([]);
    for (let j = 0; j <= 6; j++) { const k = j / 3 - 1, x = c[0] + nx * r * k, y = c[1] + ny * r * k, e = 0.01, p = at(x, y), n = norm3([(faceZ(x - e, y) - faceZ(x + e, y)) / (2 * e), (faceZ(x, y - e) - faceZ(x, y + e)) / (2 * e), 1]); const q = p.map((v, m) => v + n[m] * (0.006 * Math.sqrt(1 - k * k) - 0.001)); nn.set(q, n); g[i].push(q); } }
  for (let i = 0; i < N; i++) for (let j = 0; j < 6; j++) { const a = g[i][j], b = g[i + 1][j], c = g[i + 1][j + 1], d = g[i][j + 1]; parts.push({ t: [a, b, c], c: 'line' }, { t: [a, c, d], c: 'line' }); }
  return pack(parts, p => nn.get(p));
}
const mouth = () => join(line(t => { const x = mix(-0.285, 0.285, t); return [x, smile(x)]; }, 0.0050, 90), line(t => [0, mix(1.330, 1.235, t)], 0.0055, 12));
const chin = p => p[2] < 0.5 ? -1 : Math.min(smile(p[0]) - p[1], 0.1 * (1 - len(p[0] / 0.142, (p[1] - 1.155) / (p[1] > 1.155 ? 0.13 : 0.078))));

// ---------- 交給公版的介面 ----------
const solo = { scene: head, toes: () => 0 }, HEADBOX = [[-1.15, 0.88, -0.62], [1.15, 2.36, 1.1]];
const headMesh = (cell, occ = solo) => dye(mesh(head, ...HEADBOX, [], occ, cell)), noseMesh = (cell, occ = solo) => mesh(nose, [-0.2, 1.22, 0.78], [0.2, 1.55, 1.1], [['nose', () => 1]], occ, cell);
const bodyMesh = (P, cell, box) => { const S = pose(P); return dye(mesh(S.body, ...box, [], S, cell), S, P); };
export default {
  title: '黑狗 3D 模型',
  shape: { length: 0.961, front: 0.168, hind: 0.152, thigh: [1.09, 1.06, 1], hang: 1, chase: true }, // 身材表，說明在 actions.mjs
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
