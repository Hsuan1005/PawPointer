// 公版共用：形體工具、四腳骨架、臉部工具、網格。每隻動物的外形檔都從這裡拿東西
// 單位：y 向上、z 朝前(臉的方向)，腳底 y=0，1 單位 = 草圖 200 像素

const COLOR = {}; // 色名對應的顏色，由各動物的外形檔填入

// ---------- 基本形體 (SDF) ----------
const len = Math.hypot, mix = (a, b, t) => a + (b - a) * t, clamp = (x, a = 0, b = 1) => Math.min(b, Math.max(a, x));
const step = (a, b, x) => { const t = clamp((x - a) / (b - a)); return t * t * (3 - 2 * t); };
const smin = (a, b, k) => { const h = Math.max(k - Math.abs(a - b), 0) / k; return Math.min(a, b) - h * h * k / 4; };
const ell = (p, c, r) => {
  const x = p[0] - c[0], y = p[1] - c[1], z = p[2] - c[2], a = len(x / r[0], y / r[1], z / r[2]), b = len(x / r[0] ** 2, y / r[1] ** 2, z / r[2] ** 2);
  return b < 1e-9 ? -Math.min(...r) : a * (a - 1) / b;
};
const cone = (p, a, b, ra, rb) => { // 圓頭錐，側面與兩端圓球相切，不會有接縫
  const B = [b[0] - a[0], b[1] - a[1], b[2] - a[2]], l2 = B[0] ** 2 + B[1] ** 2 + B[2] ** 2, rr = ra - rb, a2 = l2 - rr * rr, il = 1 / l2;
  const q = [p[0] - a[0], p[1] - a[1], p[2] - a[2]], y = q[0] * B[0] + q[1] * B[1] + q[2] * B[2], z = y - l2;
  const x2 = (q[0] * l2 - B[0] * y) ** 2 + (q[1] * l2 - B[1] * y) ** 2 + (q[2] * l2 - B[2] * y) ** 2, y2 = y * y * l2, z2 = z * z * l2, k = Math.sign(rr) * rr * rr * x2;
  if (Math.sign(z) * a2 * z2 > k) return Math.sqrt(x2 + z2) * il - rb;
  if (Math.sign(y) * a2 * y2 < k) return Math.sqrt(x2 + y2) * il - ra;
  return (Math.sqrt(x2 * a2 * il) + y * rr) * il - ra;
};
const tables = new Map();
const sweep = (p, C, r, sx = () => 1) => { // 沿曲線掃過、粗細連續變化的形體
  let T = tables.get(C); if (!T) { T = [...Array(11).keys()].map(i => [...C(i / 10), r(i / 10), sx(i / 10)]); if (C.name) tables.set(C, T); }
  const f = t => { const c = C(t); return len((p[0] - c[0]) * sx(t), p[1] - c[1], p[2] - c[2]) - r(t); };
  let bt = 0, bd = 9; for (let i = 0; i <= 10; i++) { const c = T[i], x = (p[0] - c[0]) * c[4], y = p[1] - c[1], z = p[2] - c[2], d = Math.sqrt(x * x + y * y + z * z) - c[3]; if (d < bd) { bd = d; bt = i / 10; } }
  if (bd > 0.3) return { d: bd, t: bt };
  let lo = Math.max(0, bt - 0.1), hi = Math.min(1, bt + 0.1);
  for (let i = 0; i < 16; i++) { const m = lo + (hi - lo) * 0.382, n = lo + (hi - lo) * 0.618; if (f(m) < f(n)) hi = n; else lo = m; }
  const t = (lo + hi) / 2; return { d: f(t), t };
};
const bez2 = (a, b, c, t) => (1 - t) ** 2 * a + 2 * t * (1 - t) * b + t * t * c, bez3 = (a, b, c, d, t) => (1 - t) ** 3 * a + 3 * (1 - t) ** 2 * t * b + 3 * (1 - t) * t * t * c + t ** 3 * d;
const abs = p => [Math.abs(p[0]), p[1], p[2]];
const smax = (a, b, k) => -smin(-a, -b, k);
const tri = (x, y, v) => { // 平面三角形的距離
  let d = 1e9, in_ = true;
  for (let i = 0; i < 3; i++) { const [ax, ay] = v[i], [bx, by] = v[(i + 1) % 3], ex = bx - ax, ey = by - ay, wx = x - ax, wy = y - ay, t = clamp((wx * ex + wy * ey) / (ex * ex + ey * ey)); d = Math.min(d, len(wx - ex * t, wy - ey * t)); if (ex * wy - ey * wx < 0) in_ = false; }
  return in_ ? -d : d;
};
const curve = (pts, x) => { // 平滑通過各點的曲線
  let i = 0; while (i < pts.length - 2 && x > pts[i + 1][0]) i++;
  const m = j => j <= 0 || j >= pts.length - 1 ? 0 : (pts[j + 1][1] - pts[j - 1][1]) / (pts[j + 1][0] - pts[j - 1][0]);
  const [x0, y0] = pts[i], [x1, y1] = pts[i + 1], h = x1 - x0, t = clamp((x - x0) / h), t2 = t * t, t3 = t2 * t;
  return (2 * t3 - 3 * t2 + 1) * y0 + (t3 - 2 * t2 + t) * h * m(i) + (3 * t2 - 2 * t3) * y1 + (t3 - t2) * h * m(i + 1);
};
// ---------- 四腳骨架 ----------
const pit = (y, z, a) => { const c = Math.cos(a), s = Math.sin(a); return [y * c - z * s, y * s + z * c]; }; // 前後俯仰，正值為抬頭
const toe = q => q[2] < 0.05 ? 0 : (Math.exp(-(((q[0] + 0.051) / 0.028) ** 2)) + Math.exp(-(((q[0] - 0.051) / 0.028) ** 2))) * step(0.09, 0.15, q[2]) * step(-0.14, -0.09, q[1]) * (1 - step(-0.02, 0.05, q[1])); // 淺淺的趾痕
const paw = (p, L) => { const [y, z] = pit(p[1] - L.A[1], p[2] - L.A[2], L.ph || 0); return [p[0] - L.A[0], y, z]; };
const limb = (p, L) => { // 腿與腳掌：H 髖/肩，A 腳踝，ph 腳掌俯仰
  const c = cone(p, L.H, [L.A[0], L.A[1] + 0.01, L.A[2]], L.r || 0.17, 0.15); if (c > 0.3) return c;
  const q = paw(p, L);
  return smin(c, smax(ell(q, [0, -0.055, 0.035], [0.153, 0.145, 0.180]) + 0.012 * toe(q), -0.14 - q[1], 0.05), 0.06);
};
// 骨架的標準站姿；動作只改這些數值。th 為身體俯仰，hip 為臀部位置，tail 為尾巴曲線的四個控制點
const STAND = {
  th: 0, hip: [0, 0.77, -0.55], stand: true, ground: true,
  legs: [[1, 0.115], [-1, 0.115], [1, -0.74], [-1, -0.74]].map(([s, z]) => ({ H: [s * 0.315, 0.55, z - 0.02], A: [s * 0.315, 0.14, z] })),
  thighs: [1, -1].map(s => ({ c: [s * 0.29, 0.62, -0.72], r: [0.215, 0.34, 0.25] })),
  tail: [[0, 0.96, -0.86], [0, 0.98, -1.09], [0, 0.58, -1.11], [0, 0.405, -1.315]],
  head: { at: [0, 1.10, 0.05], yaw: 0, pitch: 0, roll: 0 },
};
const headPivot = [0, 1.10, 0.05]; // 頭部旋轉的中心
const turn = (a, b, t) => [a * Math.cos(t) - b * Math.sin(t), a * Math.sin(t) + b * Math.cos(t)];
const toHead = (p, h) => { let x = p[0] - h.at[0], y = p[1] - h.at[1], z = p[2] - h.at[2]; [z, x] = turn(z, x, -h.yaw); [y, z] = turn(y, z, -h.pitch); [x, y] = turn(x, y, -h.roll); return [x + headPivot[0], y + headPivot[1], z + headPivot[2]]; };
// 側彎：整條身體(連尾巴)沿著圓弧彎向 +x 那一側，k 為每單位長度彎多少弧度。bendAt 直的 → 彎的，unbend 反過來
const BZ = -0.3125, bendAt = ([x, y, z], k) => { const a = (z - BZ) * k, r = 1 / k - x; return { p: [1 / k - r * Math.cos(a), y, BZ + r * Math.sin(a)], a }; };
const unbend = ([x, y, z], k) => [1 / k - len(1 / k - x, z - BZ), y, BZ + Math.atan2(z - BZ, 1 / k - x) / k];
// 把外形套到骨架上：rig(外形)(姿勢) → 可以拿去做網格的身體
// 外形：torso(o, a) 軀幹(o 為身體座標，a 為左右對稱後)；tailR/tailW 尾巴粗細與扁平；head 頭；paint(P, X) 色塊
// 可省略：extra(p, L, i) 腿上多出的形體、carve(p, P) 表面的淺溝、soft/blend 各部位的銜接圓滑度、center 頭的中心
const rig = A => P => {
  const K = P.bend || 0, flat = f => K ? p => f(unbend(p, K)) : f; // 側彎時先攤直再量
  const B = { thigh: 0.12, extra: 0.08, tail: 0.035, ...A.blend, leg: P.soft || A.soft || 0.13 };
  const local = p => { const [y, z] = pit(p[1] - P.hip[1], p[2] - P.hip[2], P.th); return [p[0] - P.hip[0], y + 0.77, z - 0.55]; };
  const [t0, t1, t2, t3] = P.tail, TC = t => [bez3(t0[0], t1[0], t2[0], t3[0], t), bez3(t0[1], t1[1], t2[1], t3[1], t), bez3(t0[2], t1[2], t2[2], t3[2], t)];
  const tail = p => sweep(p, TC, A.tailR, A.tailW);
  const legs = p => Math.min(...P.legs.map(L => limb(p, L)));
  const inHead = p => toHead(p, P.head);
  const straight = p => {
    const o = local(p), a = abs(o); let d;
    const curl = P.ball ? P.curl ?? 1 : 0; // 0 = 平常的身體，1 = 縮成球，中間是過程
    if (curl < 1) d = A.torso(o, a);
    if (curl) { const e = ell(o, [0, 0.77, -0.30], P.ball); d = curl < 1 ? mix(d, e, curl) : e; }
    for (const t of P.thighs) { const [y, z] = pit(p[1] - t.c[1], p[2] - t.c[2], t.ph || 0); d = smin(d, ell([p[0] - t.c[0], y, z], [0, 0, 0], t.r), B.thigh); }
    if (A.extra) P.legs.forEach((L, i) => { const e = A.extra(p, L, i); if (e < 1) d = smin(d, e, B.extra); });
    for (const L of P.legs) d = smin(d, limb(p, L), B.leg);
    if (A.carve) d += A.carve(p, P);
    d = smin(d, tail(p).d, B.tail);
    return P.ground ? smax(d, -p[1], 0.05) : d;
  };
  const body = K ? p => straight(unbend(p, K)) * clamp(len(1 / K - p[0], p[2] - BZ) * K, 0.35, 1) : straight; // 內側被壓短，距離要跟著縮
  const C = A.center || [0, 1.65, 0.2];
  const scene = p => { const b = Math.min(body(p), P.ground ? p[1] + 0.02 : 9), h = inHead(p); return len(h[0] - C[0], h[1] - C[1], h[2] - C[2]) < 1.7 ? Math.min(b, A.head(h)) : b; };
  const X = { local, tail, TC, legs, inHead };
  return { body, scene, ...X, paint: K ? A.paint(P, X).map(([n, f]) => [n, flat(f)]) : A.paint(P, X), toes: A.toes === false ? () => 0 : flat(p => Math.max(...P.legs.map(L => toe(paw(p, L))))) };
};
const inEll = (p, c, r) => (1 - len((p[0] - c[0]) / r[0], (p[1] - c[1]) / r[1], (p[2] - c[2]) / r[2])) * Math.min(...r);

// ---------- 網格：surface nets → 貼合表面 → 沿色塊邊界切割 ----------
const grad = (f, p) => {
  const e = 1e-3, g = [0, 1, 2].map(i => { const a = [...p], b = [...p]; a[i] += e; b[i] -= e; return f(a) - f(b); });
  const l = len(...g) || 1; return { n: g.map(v => v / l), s: l / (2 * e) };
};
const snap = (f, p) => { for (let i = 0; i < 4; i++) { const d = f(p), g = grad(f, p), k = clamp(d / Math.max(g.s, 0.3), -0.02, 0.02); p = p.map((v, j) => v - g.n[j] * k); } return p; };

function mesh(f, lo, hi, paint, occ, CELL) {
  const N = lo.map((v, i) => Math.ceil((hi[i] - v) / CELL) + 1), at = (i, j, k) => i + N[0] * (j + N[1] * k);
  const val = new Float32Array(N[0] * N[1] * N[2]), pos = (i, j, k) => [lo[0] + i * CELL, lo[1] + j * CELL, lo[2] + k * CELL];
  const B = 5, far = B * CELL * 1.5; // 一次看一小塊，離表面太遠的整塊略過
  for (let k = 0; k < N[2]; k += B) for (let j = 0; j < N[1]; j += B) for (let i = 0; i < N[0]; i += B) {
    const d = f(pos(i + 2, j + 2, k + 2)), skip = Math.abs(d) > far;
    for (let c = k; c < Math.min(k + B, N[2]); c++) for (let b = j; b < Math.min(j + B, N[1]); b++) for (let a = i; a < Math.min(i + B, N[0]); a++) val[at(a, b, c)] = skip ? d : f(pos(a, b, c));
  }
  const id = new Int32Array(val.length).fill(-1), V = [], tris = [];
  const C = [0, 1, 2, 3, 4, 5, 6, 7].map(c => [c & 1, c >> 1 & 1, c >> 2]);
  for (let k = 0; k < N[2] - 1; k++) for (let j = 0; j < N[1] - 1; j++) for (let i = 0; i < N[0] - 1; i++) {
    const s = [0, 0, 0]; let n = 0;
    for (let a = 0; a < 8; a++) for (const bit of [1, 2, 4]) {
      if (a & bit) continue; const A = C[a], B = C[a | bit], u = val[at(i + A[0], j + A[1], k + A[2])], v = val[at(i + B[0], j + B[1], k + B[2])];
      if (u < 0 === v < 0) continue; const t = u / (u - v); n++; for (let q = 0; q < 3; q++) s[q] += mix(A[q], B[q], t);
    }
    if (n) { id[at(i, j, k)] = V.length; V.push(snap(f, pos(i + s[0] / n, j + s[1] / n, k + s[2] / n))); }
  }
  const E = [[1, 0, 0], [0, 1, 0], [0, 0, 1]];
  for (let k = 1; k < N[2] - 1; k++) for (let j = 1; j < N[1] - 1; j++) for (let i = 1; i < N[0] - 1; i++) for (let a = 0; a < 3; a++) {
    const u = val[at(i, j, k)], v = val[at(i + E[a][0], j + E[a][1], k + E[a][2])]; if (u < 0 === v < 0) continue;
    const b = E[(a + 1) % 3], c = E[(a + 2) % 3], g = (s, t) => V[id[at(i - b[0] * s - c[0] * t, j - b[1] * s - c[1] * t, k - b[2] * s - c[2] * t)]];
    const q = [g(0, 0), g(1, 0), g(1, 1), g(0, 1)]; if (u >= 0) q.reverse();
    tris.push([q[0], q[1], q[2]], [q[0], q[2], q[3]]);
  }
  let parts = tris.map(t => ({ t, c: 'fur' }));
  for (const [name, F] of paint) {
    const memo = new Map(), W = p => { if (!memo.has(p)) memo.set(p, F(p) || 1e-7); return memo.get(p); }, cuts = new Map(), ids = new Map(), idOf = p => { if (!ids.has(p)) ids.set(p, ids.size); return ids.get(p); };
    const cut = (a, b) => { const x = idOf(a), y = idOf(b), key = x < y ? x + '_' + y : y + '_' + x; if (!cuts.has(key)) { const u = W(a), v = W(b), t = u / (u - v); const p = a.map((m, i) => mix(m, b[i], t)); memo.set(p, 0); cuts.set(key, p); } return cuts.get(key); };
    parts = parts.flatMap(({ t, c }) => {
      const s = t.map(p => W(p) > 0), n = s.filter(Boolean).length;
      if (n === 0) return [{ t, c }]; if (n === 3) return [{ t, c: name }];
      const o = s.findIndex(x => x === (n === 1)), [A, B, D] = [t[o], t[(o + 1) % 3], t[(o + 2) % 3]], ab = cut(A, B), ad = cut(A, D), one = n === 1 ? name : c, two = n === 1 ? c : name;
      return [{ t: [A, ab, ad], c: one }, { t: [ab, B, D], c: two }, { t: [ab, D, ad], c: two }];
    });
  }
  return pack(parts, p => grad(f, p).n, occ);
}

function pack(parts, normal, ao) {
  const sh = new Map(), map = new Map(), P = [], Nn = [], Cc = [], I = [], norm = new Map();
  for (const { t, c } of parts) for (const p of t) {
    let m = map.get(p); if (!m) map.set(p, m = {});
    if (m[c] === undefined) { if (!norm.has(p)) norm.set(p, normal(p)); if (ao && !sh.has(p)) sh.set(p, shadeAt(p, norm.get(p), ao)); m[c] = P.length / 3; P.push(...p); Nn.push(...norm.get(p)); Cc.push(...lin(COLOR[c]).map(v => v * (ao ? sh.get(p) : 1))); }
    I.push(m[c]);
  }
  return { P, N: Nn, C: Cc, I };
}
// 凹處的柔和陰影：沿法線方向量測周圍有多擁擠，直接算進頂點顏色
const shadeAt = (p, n, { scene, toes }) => { let o = 0; for (const [h, w] of [[0.05, 2.2], [0.12, 1.5], [0.24, 1.0], [0.42, 0.5]]) o += Math.max(0, h - scene(p.map((v, i) => v + n[i] * h))) * w; return (1 - 0.62 * Math.min(1, o * 1.15)) * (1 - 0.24 * toes(p)); };
const lin = h => [1, 3, 5].map(i => { const v = parseInt(h.substr(i, 2), 16) / 255; return v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4; });

// ---------- 臉：貼著臉的眼睛與線條 ----------
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]], norm3 = a => { const l = len(...a); return a.map(v => v / l); };
const join = (...m) => { const o = { P: [], N: [], C: [], I: [] }; for (const q of m) { const b = o.P.length / 3; for (const k of 'PNC') for (const v of q[k]) o[k].push(v); for (const i of q.I) o.I.push(i + b); } return o; };
// 眼睛是朝外側轉(phi)的圓弧鏡片：x, y 為位置，Z 為深度，skull 為臉的形體，ink 為閉眼線條的色名
const eyeKit = ({ x: EX, y: EY, z: Z, phi, skull, edge = 0.01, dome = 0.03, rate = 0.9, span2 = 0.0325, ink = 'line' }) => {
const HC = Math.cos(phi), HS = Math.sin(phi);
const eyePos = (s, u, v, h) => [s * EX + HC * u + s * HS * h, EY + v, Z - s * HS * u + HC * h];
const skin = (s, u, v) => { let h = 0.3; for (let i = 0; i < 60; i++) { const d = skull(abs(eyePos(s, u, v, h))); if (d < 1e-4) break; h -= d * rate; } return h; };
function decal(s, cx, cy, rx, ry, lift, color, bulge = 0) {
  const R = 18, S = 64, g = [], parts = [], nn = new Map();
  const f = (a, b) => { const q = Math.min(1, a * a + b * b), u = cx + a * rx, v = cy + b * ry, k = skin(s, u, v); return eyePos(s, u, v, q > 0.999 ? k - edge : k + dome * Math.sqrt(Math.max(0, 1 - (u * u + v * v) / span2)) + lift + bulge * Math.sqrt(1 - q)); };
  for (let i = 0; i <= R; i++) { g.push([]); for (let j = 0; j < S; j++) {
    const q = i / R, a = j / S * 2 * Math.PI, u = q * Math.cos(a), v = q * Math.sin(a), p = f(u, v), e = 0.02, k = Math.min(1, 0.95 / Math.max(q, 0.95)), U = u * k, W = v * k;
    const dx = f(U + e, W), dX = f(U - e, W), dy = f(U, W + e), dY = f(U, W - e); nn.set(p, norm3(cross(dx.map((m, t) => m - dX[t]), dy.map((m, t) => m - dY[t])))); g[i].push(p);
  } }
  for (let i = 0; i < R; i++) for (let j = 0; j < S; j++) { const J = (j + 1) % S, a = g[i][j], b = g[i + 1][j], d = g[i + 1][J], e = g[i][J]; parts.push({ t: [a, b, d], c: color }); if (i) parts.push({ t: [a, d, e], c: color }); }
  return pack(parts, p => nn.get(p));
}
// 閉眼與頭暈的眼睛：沿著臉畫的線條
function stroke(s, pts, w) {
  const N = 28, S = 10, g = [], parts = [], nn = new Map();
  for (let i = 0; i <= N; i++) { const t = i / N, c = pts(t), e = pts(t + 0.01), a = pts(t - 0.01), l = len(e[0] - a[0], e[1] - a[1]), nx = -(e[1] - a[1]) / l, ny = (e[0] - a[0]) / l, r = w * Math.sqrt(Math.max(0.02, 1 - Math.max(0, Math.abs(2 * t - 1) - 0.86) ** 2 / 0.0196)); g.push([]);
    for (let j = 0; j <= S; j++) { const k = j / S * 2 - 1, u = c[0] + nx * r * k, v = c[1] + ny * r * k, p = eyePos(s, u, v, skin(s, u, v) - 0.004 + 0.022 * Math.sqrt(Math.max(0, 1 - k * k))); nn.set(p, norm3([s * HS + HC * nx * k * 0.7, ny * k * 0.7, HC - s * HS * nx * k * 0.7])); g[i].push(p); } }
  for (let i = 0; i < N; i++) for (let j = 0; j < S; j++) { const a = g[i][j], b = g[i + 1][j], c = g[i + 1][j + 1], d = g[i][j + 1]; parts.push({ t: [a, b, c], c: ink }, { t: [a, c, d], c: ink }); }
  return pack(parts, p => nn.get(p));
}
const closed = () => join(...[1, -1].map(s => stroke(s, t => [(t - 0.5) * 0.25, -0.035 - 0.065 * (1 - (2 * t - 1) ** 2)], 0.021)));
const dizzy = () => join(...[1, -1].flatMap(s => [1, -1].map(k => stroke(s, t => [(t - 0.5) * 0.21, k * (t - 0.5) * 0.21], 0.028))));
return { decal, stroke, closed, dizzy };
};
export { COLOR, len, mix, clamp, step, smin, smax, ell, cone, sweep, bez2, bez3, abs, tri, curve, pit, toe, paw, limb, STAND, bendAt, headPivot, turn, rig, inEll, mesh, pack, lin, cross, norm3, join, eyeKit };
