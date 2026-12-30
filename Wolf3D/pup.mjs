// 幼犬體型：黑狗、小魯、溫尼共用的頭形、鼻子、軀幹、腿與嘴線。新動物只要補上耳朵、尾巴和毛色
import { smin, smax, ell, cone, clamp, abs, norm3, paw, STAND, headPivot, limb, mesh, rig, pack, len, mix, step } from './lib.mjs';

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
const round = (pts, k = 5) => pts.flatMap((p, i) => { const n = pts.length, a = pts[(i + n - 1) % n], c = pts[(i + 1) % n], d = pts[(i + 2) % n]; return [...Array(k).keys()].map(j => { const t = j / k; return [0, 1].map(q => 0.5 * (2 * p[q] + (c[q] - a[q]) * t + (2 * a[q] - 5 * p[q] + 4 * c[q] - d[q]) * t * t + (3 * p[q] - a[q] - 3 * c[q] + d[q]) * t ** 3)); }); });
const poly = (x, y, v) => { let d = 1e9, s = 1; for (let i = 0, j = v.length - 1; i < v.length; j = i++) { const ex = v[j][0] - v[i][0], ey = v[j][1] - v[i][1], wx = x - v[i][0], wy = y - v[i][1], t = clamp((wx * ex + wy * ey) / (ex * ex + ey * ey)); d = Math.min(d, (wx - ex * t) ** 2 + (wy - ey * t) ** 2); const a = y >= v[i][1], b = y < v[j][1], c = ex * wy > ey * wx; if (a && b && c || !a && !b && !c) s = -s; } return s * Math.sqrt(d); };
const nose = p => smin(ell(p, [0, 1.430, 0.930], [0.128, 0.070, 0.072]), ell(p, [0, 1.390, 0.925], [0.092, 0.066, 0.062]), 0.05);

// ---------- 身體 ----------
// 站姿(只差尾巴)、軀幹、後腳跟、腳趾，以及交給 actions.mjs 的身材表
const puppy = tail => ({ ...STAND,
  legs: [...[1, -1].map(s => ({ H: [s * 0.342, 0.56, 0.105], A: [s * 0.313, 0.14, 0.100], r: 0.168 })), ...[1, -1].map(s => ({ H: [s * 0.325, 0.50, -0.740], A: [s * 0.304, 0.14, -0.722], r: 0.152 }))],
  thighs: [1, -1].map(s => ({ c: [s * 0.27, 0.60, -0.70], r: [0.235, 0.36, 0.25] })), tail });
const PUP = { toes: false, soft: 0.11,
  torso: (o, a) => {
    const d = cone([a[0] / mix(1.15, 1.21, clamp(-o[2] / 0.6)), a[1], a[2]], [0, 0.76, 0.0], [0, 0.76, -0.55], 0.46, 0.425);
    return smin(d, ell(a, [0, 0.90, 0.13], [0.42, 0.24, 0.335]), 0.10); // 前胸
  },
  extra: (p, L, i) => i < 2 ? 9 : ell(p, [L.A[0] + Math.sign(L.A[0]) * 0.014, L.A[1] + 0.06, L.A[2] - 0.033], [0.142, 0.15, 0.130]), // 後腳跟
  carve: (p, P) => { let d = 0; for (const L of P.legs.slice(0, 2)) { const q = paw(p, L); if (q[1] < 0.02 && q[2] > 0 && Math.abs(q[0]) < 0.12) for (const k of [-0.052, 0.052]) d += 0.011 * Math.exp(-(((q[0] - k) / 0.016) ** 2)) * step(0.06, 0.14, q[2]) * (1 - step(-0.05, 0.01, q[1])); } return d; }, // 腳趾的淺溝
};
const SHAPE = { length: 0.961, front: 0.168, hind: 0.152, thigh: [1.09, 1.06, 1] };
const upright = P => step(0.5, 0.72, P.hip[1]) * (1 - step(0.13, 0.22, Math.abs(P.th))) * (P.ball ? 1 - (P.curl ?? 1) : 1); // 四腳站著的程度
const blob = (p, c, r) => len((p[0] - c[0]) / r[0], (p[1] - c[1]) / r[1], (p[2] - c[2]) / r[2]);

// ---------- 嘴線 ----------
const faceZ = (x, y) => { let z = 1.3; for (let i = 0; i < 80; i++) { const d = skull([Math.abs(x), y, z]); if (d < 1e-4) break; z -= d * 0.7; } return z; };
const smile = x => { x = Math.abs(x); return 1.237 - 0.0525 * Math.sin(Math.PI / 2 * clamp(x / 0.175)) + 0.075 * clamp((x - 0.165) / 0.125) ** 2; }; // 嘴線
function line(path, w, N) { // 沿著臉畫的細線，兩端收尖
  const g = [], parts = [], nn = new Map(), at = (x, y) => [x, y, faceZ(x, y)];
  for (let i = 0; i <= N; i++) { const t = i / N, c = path(t), a = path(t - 0.01), b = path(t + 0.01), l = len(b[0] - a[0], b[1] - a[1]), nx = -(b[1] - a[1]) / l, ny = (b[0] - a[0]) / l, r = w * Math.sqrt(clamp(Math.min(t, 1 - t) * 8, 0.03)); g.push([]);
    for (let j = 0; j <= 6; j++) { const k = j / 3 - 1, x = c[0] + nx * r * k, y = c[1] + ny * r * k, e = 0.01, p = at(x, y), n = norm3([(faceZ(x - e, y) - faceZ(x + e, y)) / (2 * e), (faceZ(x, y - e) - faceZ(x, y + e)) / (2 * e), 1]); const q = p.map((v, m) => v + n[m] * (0.006 * Math.sqrt(1 - k * k) - 0.001)); nn.set(q, n); g[i].push(q); } }
  for (let i = 0; i < N; i++) for (let j = 0; j < 6; j++) { const a = g[i][j], b = g[i + 1][j], c = g[i + 1][j + 1], d = g[i][j + 1]; parts.push({ t: [a, b, c], c: 'line' }, { t: [a, c, d], c: 'line' }); }
  return pack(parts, p => nn.get(p));
}

// ---------- 立耳 ----------
// 照三視圖量：每個高度的 [y, 內緣 x, 外緣 x, 後緣 z, 前緣 z]，正面與側面的輪廓都會和草圖一致；top/bottom 為上下端(下端藏在頭裡)
// hole 為耳窩的輪廓(朝外側轉 face 弧度後的平面)，floor 為耳窩底面的深度，cap 為耳朵正面削平的位置
const uprightEar = ({ rows, top, bottom, hole, face, floor, cap }) => {
  const yc = (top + bottom) / 2, ry = (top - bottom) / 2, S = y => (y - yc) / ry, tab = f => spline([...rows].sort((a, b) => a[0] - b[0]).map(r => [S(r[0]), f(r, Math.sqrt(1 - S(r[0]) ** 2))]));
  const mid = f => { const g = tab(f), k = (g(S(rows[0][0])) - g(S(rows[1][0]))) / (S(rows[0][0]) - S(rows[1][0])), t = S(rows[0][0]); return s => g(s) + k * Math.max(0, s - t); }; // 尖端順著耳朵的斜度延伸
  const XC = mid(r => (r[1] + r[2]) / 2), ZC = mid(r => (r[3] + r[4]) / 2), XW = tab((r, q) => (r[2] - r[1]) / 2 / q), ZW = tab((r, q) => (r[4] - r[3]) / 2 / q), C = Math.cos(face), N = Math.sin(face), H = round(hole);
  const solid = p => { const s = S(p[1]), c = clamp(s, -1, 1), w = XW(c), h = ZW(c), x = (p[0] - XC(c)) / w, z = (p[2] - ZC(c)) / h, q = len(s, x, z); return q < 1e-6 ? -0.2 : 0.85 * q * (q - 1) / len(s / ry, x / w, z / h); };
  const far = p => Math.max(0.05 - p[0], p[0] - 1.0, bottom - p[1], p[1] - top - 0.02);
  const pit = p => smax(poly(p[0] * C - p[2] * N, p[1], H), floor - (p[0] * N + p[2] * C), 0.06); // 小於 0 = 在耳窩裡
  const edge = p => poly(p[0] * C - p[2] * N, p[1], H), front = p => p[0] * N + p[2] * C - floor; // 離耳窩輪廓多遠、在耳窩底面前方多少，上色用
  return { far, pit, edge, front, d: p => { const f = far(p); return f > 0.2 ? f : smax(smax(solid(p), p[0] * N + p[2] * C - cap, 0.05), -pit(p), 0.03); } };
};

// 頭投在脖子與胸口上、以及兩腿內側的柔和陰影，直接乘進身體的顏色
const innerHind = (P, p) => { let k = 0; for (const L of P.legs.slice(2)) { if (limb(p, L) > 0.12) continue; const t = clamp((p[1] - L.A[1]) / ((L.H[1] - L.A[1]) || 1)), x = mix(L.A[0], L.H[0], t), z = mix(L.A[2], L.H[2], t); k = Math.max(k, step(0.0, 0.09, (x - p[0]) * Math.sign(x)) * step(-0.13, -0.02, p[2] - z)); } return k; }; // 後腿內側(靠前)的程度
const neckShade = (m, S, P) => { for (let i = 0; i < m.C.length; i += 3) { const o = S.local(m.P.slice(i, i + 3)), k = (1 - 0.08 * step(0.22, 0.40, Math.abs(o[0])) * step(0.68, 0.98, o[1]) * step(-0.60, -0.25, o[2])) * (1 - 0.36 * step(0.60, 1.08, o[1]) * step(-0.85, -0.38, o[2])) * (1 + 0.10 * (1 - step(0.35, 0.90, o[1]))) * (1 - 0.60 * innerHind(P, m.P.slice(i, i + 3))); for (let j = 0; j < 3; j++) m.C[i + j] *= k; } return m; };

const lift = m => { for (let i = 0; i < m.C.length; i++) m.C[i] *= 1 + 0.30 * (1 - step(1.02, 1.30, m.P[i - i % 3 + 1])); return m; }; // 下巴底下的反光

// ---------- 交給公版的介面：各動物給頭(head)、畫身體與頭的方法、五官 ----------
const HEADBOX = [[-1.1, 0.88, -0.62], [1.1, 2.6, 1.1]], NOSEBOX = [[-0.2, 1.22, 0.78], [0.2, 1.55, 1.1]];
const animal = ({ title, head, bodyOf, headOf, tail, eyes, lights, mouth, E, shape, mats, look, headCell = 0.02 }) => {
  const solo = { scene: head, toes: () => 0 }, short = p => nose([p[0], 1.425 + (p[1] - 1.428) * 1.05, p[2] < 0.95 ? 0.95 + (p[2] - 0.95) * 1.6 : p[2]]) * 0.7, noseMesh = (cell, occ = solo) => mesh(short, ...NOSEBOX, [['nose', () => 1]], occ, cell), REST = puppy(tail);
  return { title, shape: { ...SHAPE, ...shape }, mats, look, bodyMat: 3, view: [[0, 244.6, 541], [82 * Math.PI / 180, 650, 542], [Math.PI, 1098.8, 541]],
    body: (P, cell, box) => bodyOf(P, cell, box),
    parts: () => ({ head: { m: lift(headOf(headCell, solo, HEADBOX)), mat: 0 }, nose: { m: noseMesh(0.02), mat: 1 }, ...(mouth && { mouth: { m: mouth(), mat: 4 } }),
      open: { m: eyes(), mat: 1, eye: 'open' }, lights: { m: lights(), mat: 2, eye: 'open' }, closed: { m: E.closed(), mat: 4, eye: 'closed' }, dizzy: { m: E.dizzy(), mat: 4, eye: 'dizzy' } }),
    nodes: cell => { const S = rig({ head, paint: () => [], ...PUP, tailR: () => 0.1 })(REST); return [ // 站姿的完整模型(GLB)
      { name: 'Body', m: bodyOf(REST, cell, [[-0.72, -0.08, -1.62], [0.72, 1.85, 0.65]]), mat: 3 }, { name: 'Head', m: lift(headOf(cell * 0.72, S, HEADBOX)), mat: 0, pivot: headPivot },
      { name: 'Nose', m: noseMesh(cell * 0.7, S), mat: 1, parent: 'Head' }, { name: 'Eyes', m: eyes(), mat: 1, parent: 'Head' }, ...(mouth ? [{ name: 'Mouth', m: mouth(), mat: 4, parent: 'Head' }] : []), { name: 'EyeLights', m: lights(), mat: 2, parent: 'Head' } ]; },
  };
};

export { neckShade, innerHind, uprightEar, animal, spline, round, poly, EX, EY, PHI, EYEZ, skull, nose, puppy, PUP, SHAPE, faceZ, smile, line, upright, blob };
