// 把模型寫成 GLB 與可旋轉的預覽網頁，每隻動物共用
import fs from 'node:fs';
import { build } from 'esbuild';
import { cross } from './lib.mjs';
export async function output(nodes, name, title, headPivot, view = {}, mats = [['Clay', 0.46, 0, 1], ['Glossy', 0.2, 0, 0.4], ['Light', 1, 1, 1]], look = {}) {
const bins = [], views = [], acc = []; let off = 0;
const add = (arr, type, comp, target, mm) => { const b = Buffer.from(arr.buffer); views.push({ buffer: 0, byteOffset: off, byteLength: b.length, target }); acc.push({ bufferView: views.length - 1, componentType: comp, count: arr.length / ({ SCALAR: 1, VEC3: 3, VEC4: 4 })[type], type, ...mm }); bins.push(b); off += b.length; return acc.length - 1; };
const meshes = nodes.map(({ name, m, mat, pivot, parent }) => {
  const o = pivot || (parent ? headPivot : [0, 0, 0]), P = Float32Array.from(m.P, (v, i) => v - o[i % 3]), min = [1e9, 1e9, 1e9], max = [-1e9, -1e9, -1e9];
  P.forEach((v, i) => { min[i % 3] = Math.min(min[i % 3], v); max[i % 3] = Math.max(max[i % 3], v); });
  return { name, primitives: [{ attributes: { POSITION: add(P, 'VEC3', 5126, 34962, { min, max }), NORMAL: add(Float32Array.from(m.N), 'VEC3', 5126, 34962), COLOR_0: m.A ? add(Float32Array.from(m.A.flatMap((a, i) => [...m.C.slice(i * 3, i * 3 + 3), a])), 'VEC4', 5126, 34962) : add(Float32Array.from(m.C), 'VEC3', 5126, 34962) }, indices: add(Uint32Array.from(m.I), 'SCALAR', 5125, 34963), material: mat }] };
});
const gltf = {
  asset: { version: '2.0', generator: 'PawPointer wolf' }, extensionsUsed: ['KHR_materials_specular'], scene: 0, scenes: [{ nodes: [0] }],
  nodes: [{ name: name[0].toUpperCase() + name.slice(1), children: [1, 2] }, { name: 'Body', mesh: 0 }, { name: 'Head', mesh: 1, translation: headPivot, children: nodes.slice(2).map((_, i) => i + 3) }, ...nodes.slice(2).map((n, i) => ({ name: n.name, mesh: i + 2 }))],
  materials: mats.map(([name, r, e, sp]) => ({ name, extensions: { KHR_materials_specular: { specularFactor: sp } }, pbrMetallicRoughness: { metallicFactor: 0, roughnessFactor: r }, emissiveFactor: [e, e, e] })),
  meshes, accessors: acc, bufferViews: views, buffers: [{ byteLength: off }],
};
let js = Buffer.from(JSON.stringify(gltf)); js = Buffer.concat([js, Buffer.alloc((4 - js.length % 4) % 4, 32)]);
const u32 = (...v) => Buffer.from(Uint32Array.from(v).buffer), bin = Buffer.concat(bins);
const glb = Buffer.concat([u32(0x46546C67, 2, 28 + js.length + bin.length, js.length, 0x4E4F534A), js, u32(bin.length, 0x004E4942), bin]);
fs.mkdirSync('dist', { recursive: true }); fs.writeFileSync('dist/' + name + '.glb', glb);

const code = fs.readFileSync('viewer.js', 'utf8').replace('./dist/wolf.glb', `./dist/${name}.glb`);
const out = await build({ stdin: { contents: code, resolveDir: process.cwd() }, define: { VIEW: JSON.stringify(view), LOOK: JSON.stringify(look) }, bundle: true, minify: true, format: 'iife', write: false, loader: { '.glb': 'binary' } });
fs.writeFileSync(`dist/${name}_preview.html`, fs.readFileSync('viewer.html', 'utf8').replace('小狼 3D 模型', title).replace('/*BUNDLE*/', () => out.outputFiles[0].text.replaceAll('</script', '<\\/script')));
for (const n of nodes) { // 檢查：封閉網格、三角形朝外
  let flip = 0; const { P, N, I } = n.m, v = i => P.slice(i * 3, i * 3 + 3);
  for (let i = 0; i < I.length; i += 3) { const [a, b, c] = [v(I[i]), v(I[i + 1]), v(I[i + 2])], f = cross(b.map((x, k) => x - a[k]), c.map((x, k) => x - a[k])), m = N.slice(I[i] * 3, I[i] * 3 + 3); if (f[0] * m[0] + f[1] * m[1] + f[2] * m[2] < -1e-9) flip++; }
  console.log(n.name.padEnd(10), 'triangles', I.length / 3, 'flipped', flip);
}
console.log('glb', (glb.length / 1024 | 0) + ' KB');
}
