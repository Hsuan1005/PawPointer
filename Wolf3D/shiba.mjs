// 小魯(米克斯，黃黑小狗)的外形：身體用幼犬體型(pup.mjs)，這裡只有立耳、捲尾、毛色與五官
import { COLOR, smin, clamp, abs, lin, limb, rig, mesh, join, len, mix, step, eyeKit } from './lib.mjs';
import { neckShade, innerHind, uprightEar, animal, EX, EY, PHI, EYEZ, skull, PUP, line, smile, upright, blob } from './pup.mjs';
Object.assign(COLOR, { fur: '#ffffff', gold: '#dc9a48', black: '#0b0a0a', nose: '#302f2e', line: '#241a16', white: '#ffffff', lid: '#5b3c26' });

const EAR = uprightEar({ top: 2.452, bottom: 1.72, face: 0.60, floor: 0.400, cap: 0.555,
  rows: [[2.405, 0.602, 0.872, -0.030, 0.160], [2.375, 0.527, 0.877, -0.045, 0.195], [2.315, 0.387, 0.877, -0.072, 0.235], [2.255, 0.302, 0.872, -0.092, 0.270], [2.165, 0.245, 0.852, -0.122, 0.320], [2.075, 0.235, 0.828, -0.142, 0.310], [1.95, 0.27, 0.788, -0.150, 0.18], [1.87, 0.36, 0.735, -0.135, 0.09], [1.80, 0.43, 0.685, -0.105, 0.05]],
  hole: [[0.575, 2.335], [0.42, 2.285], [0.215, 2.17], [0.24, 2.02], [0.44, 1.925], [0.540, 2.02], [0.600, 2.18]] });
const head = p0 => { const p = abs(p0); return smin(skull(p), EAR.d(p), 0.032); };

// 往上捲的尾巴
const TAIL = [[0, 0.96, -0.86], [0, 1.03, -1.15], [0, 1.53, -1.31], [0, 1.585, -0.83]];
const pose = rig({ head, paint: () => [], blend: { tail: 0.03 }, ...PUP, carve: (p, P) => 0.4 * PUP.carve(p, P), tailR: t => 0.130 + 0.032 * step(0.1, 0.5, t) - 0.120 * clamp((t - 0.60) / 0.40) ** 1.7, tailW: () => 0.86 });

// ---------- 毛色：暖黃為底，奶油色的臉頰、胸口、腳，黑嘴，耳尖與尾尖漸層變深 ----------
const TAN = lin('#d1ae82'), CREAM = lin('#e9dfcc'), MASK = lin('#5d5148'), INK = lin('#3b332d'), PINK = lin('#c28e70'), TIP = lin('#6d4a36');
const over = (c, d, k) => c.map((v, i) => mix(v, d[i], clamp(k)));
const headTint = p => {
  const a = abs(p); let c = TAN;
  c = over(c, MASK, 0.16 * (1 - step(0.03, 0.17, a[0])) * step(1.55, 1.75, p[1]) * (1 - step(2.0, 2.2, p[1])) * step(0.2, 0.5, p[2])); // 額頭中央淡淡的深色
  c = over(c, CREAM, 1 - step(0.80, 1.12, len((p[2] - 0.52) / 0.47, (p[1] - 1.19) / 0.40))); // 臉頰與下巴
  c = over(c, CREAM, 0.60 * (1 - step(0.72, 1.15, blob(a, [0.300, 1.760, 0.66], [0.170, 0.215, 0.40])))); // 眉毛到眼睛內側
  c = over(c, MASK, 1 - step(0.76, 1.18, len(a[0] / 0.425, (p[1] - 1.275) / (p[1] > 1.275 ? 0.38 : 0.260), Math.min(0, p[2] - 0.92) / 0.315))); // 黑嘴
  if (EAR.far(a) < 0) {
    const d = len((a[0] - 0.80), (a[1] - 2.44) * 0.92), inside = (1 - step(-0.012, 0.035, EAR.edge(a))) * step(-0.05, -0.015, EAR.front(a)) * step(0, 0.02, skull(a)), front = step(0.0, 0.10, a[0] * 0.43 + a[2] * 0.9 - 0.30);
    c = over(c, INK, 1 - step(0.18 + 0.04 * front, 0.45 + 0.05 * front, d)); c = over(c, PINK, inside * 0.95);
  }
  return c;
};
const bodyTint = (p, S, P) => {
  const o = S.local(p), x = Math.abs(o[0]), tl = S.tail(p), legs = S.legs(p); let k = 0;
  const w = 0.42 - 0.12 * step(0.86, 1.1, o[1]), chest = (1 - step(0.78, 1.14, len(x / w, (o[1] - 0.72) / 0.42))) * step(0.02, 0.20, o[2]) * (P.stand ? 1 : step(-0.05, 0.0, legs)) * step(0, 0.06, o[2] - 1.6 * Math.max(0, o[1] - 0.93));
  const belly = (1 - step(0.38, 0.46, o[1])) * (1 - step(0.34, 0.44, x)) * step(-0.90, -0.70, o[2]) * (1 - step(0.1, 0.2, o[2])), rump = (1 - step(0.70, 1.12, len(x / 0.25, Math.max(0, o[1] - 0.47) / 0.27))) * (1 - step(-0.90, -0.76, o[2]));
  k = Math.max(chest, belly * step(-0.02, 0.05, legs), rump);
  for (const L of P.legs) { const v = L.H.map((h, i) => h - L.A[i]), s = v.reduce((n, q, i) => n + q * (p[i] - L.A[i]), 0) / len(...v); k = Math.max(k, (1 - step(0.02, 0.21, s)) * (1 - step(0.04, 0.10, limb(p, L)))); } // 腳
  let c = over(TAN, CREAM, k * (1 - 0.85 * innerHind(P, p)));
  if (tl.d < 0.04) { // 尾巴：外側中央是奶油色，尾尖深棕，交界有幾撮毛尖
    const q = S.TC(tl.t), e = S.TC(Math.min(1, tl.t + 0.02)), b = S.TC(Math.max(0, tl.t - 0.02)), dy = e[1] - b[1], dz = e[2] - b[2], l = len(dy, dz) || 1, out = ((p[1] - q[1]) * dz - (p[2] - q[2]) * dy) / l, side = p[0] - q[0], a = Math.atan2(side, out);
    let t = over(TAN, CREAM, step(0.45, 0.95, Math.cos(a)) * step(0.05, 0.2, tl.t)); t = over(t, TIP, step(0.58, 0.78, tl.t + 0.035 * Math.cos(a * 5)));
    c = over(c, t, step(-0.01, 0.05, 0.045 - tl.d) * step(0.02, 0.10, tl.t));
  }
  return c;
};
const dye = (m, tint) => { // 網格先算好凹處的陰影，再乘上毛色；A 讓暗處的反光也變弱
  m.A = []; for (let i = 0; i < m.C.length; i += 3) { const c = tint(m.P.slice(i, i + 3)), k = m.C[i]; m.A.push(k); for (let j = 0; j < 3; j++) m.C[i + j] = c[j] * k ** (0.40 + 0.38 * j); } // 陰影偏暖
  return m;
};

// ---------- 五官 ----------
const E = eyeKit({ x: EX, y: EY, z: EYEZ, phi: PHI, skull, edge: 0.03, dome: 0.035, rate: 0.7, ink: 'lid' });
const eyes = () => join(...[1, -1].flatMap(s => [E.decal(s, 0, 0, 0.166, 0.164, 0.012, 'line'), E.decal(s, 0, 0, 0.156, 0.154, 0.016, 'gold'), E.decal(s, s * -0.021, 0.004, 0.139, 0.145, 0.020, 'black')]));
const lights = () => join(...[1, -1].map(s => E.decal(s, s * -0.020 - (s > 0 ? 0.050 : 0.040), 0.070, 0.034, 0.035, 0.024, 'white', 0.004)));
const mouth = () => join(line(t => { const x = mix(-0.255, 0.255, t); return [x, smile(x) - 0.012]; }, 0.0045, 90), line(t => [0, mix(1.330, 1.223, t)], 0.0045, 12));

export default animal({ title: '小魯 3D 模型', head, tail: TAIL, eyes, lights, mouth, E, shape: { coil: true, chase: true },
  bodyOf: (P, cell, box) => { const S = pose(P); return neckShade(dye(mesh(S.body, ...box, [], S, cell), p => bodyTint(p, S, P)), S, P); }, headOf: (cell, occ, box) => dye(mesh(head, ...box, [], occ, cell), headTint),
  mats: [['Clay', 0.5, 0, 0.8], ['Glossy', 0.2, 0, 0.25], ['Light', 0.5, 0.8, 1], ['Body', 0.5, 0, 0.8], ['Line', 0.5, 0, 0.5]], look: { soft: 0.12, dim: [0.74, 0.96], boxes: [[-2.5, 7.5, 8, 6, 6, 5.5], [9, 5, -3, 2, 8, 1.6], [-9, 5, -3, 2, 8, 1.6]], sun: 2.25, key: '#f0f7ff', side: 0.85, high: 2.4, env: 0.25, hemi: ['#fff3e6', '#ffe6cc', 1.05] } });
