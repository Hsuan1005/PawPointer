// 在無視窗的 Edge 裡把每個影格拍成透明小圖，排成一大張
import * as THREE from 'three';
import { studio } from './studio.js';
import bin from './tmp/scene.bin';
import { index, frames, mats, look, bodyMat, parts } from './tmp/scene.json';
const headPivot = [0, 1.10, 0.05];
const N = 448, COLS = 16, UP = 0.42; // 俯視角度
const r = new THREE.WebGLRenderer({ antialias: true, alpha: true, preserveDrawingBuffer: true, premultipliedAlpha: false }); r.setSize(N, N, false);
const scene = new THREE.Scene(), relight = studio(r, scene, look);
const buf = bin.buffer.slice(bin.byteOffset, bin.byteOffset + bin.byteLength);
// 材質：[名稱, 粗糙度, 自發光, 反光強度]。有第四個通道(A)的網格，凹處的反光也跟著變弱
const shade = s => { s.fragmentShader = s.fragmentShader.replace('#include <aomap_fragment>', '#include <aomap_fragment>\nreflectedLight.directSpecular *= vColor.a; reflectedLight.indirectSpecular *= vColor.a;'); };
const made = {}, mat = (i, a) => made[i + (a ? 'a' : '')] ??= mats[i][2] ? new THREE.MeshBasicMaterial({ color: new THREE.Color().setScalar(mats[i][2]) }) : Object.assign(new THREE.MeshPhysicalMaterial({ vertexColors: true, roughness: mats[i][1], specularIntensity: mats[i][3] }), a ? { onBeforeCompile: shade } : {});
const geo = {}, make = (n, m) => { if (!geo[n]) { const g = geo[n] = new THREE.BufferGeometry(), o = index[n], f = k => new THREE.BufferAttribute(new Float32Array(buf, ...o[k]), 3); g.setAttribute('position', f('P')); g.setAttribute('normal', f('N')); const C = new Float32Array(buf, ...o.C), A = o.A && new Float32Array(buf, ...o.A); g.setAttribute('color', A ? new THREE.BufferAttribute(Float32Array.from({ length: A.length * 4 }, (_, i) => i % 4 < 3 ? C[(i >> 2) * 3 + i % 4] : A[i >> 2]), 4) : f('C')); g.setIndex(new THREE.BufferAttribute(new Uint32Array(buf, ...o.I), 1)); } return new THREE.Mesh(geo[n], mat(m, index[n].A)); };
const out = document.createElement('canvas'); out.width = N * COLS; out.height = N * Math.ceil(frames.length / COLS); const c = out.getContext('2d');
// 轉動後最低的點有多高(同一個姿勢只量一次)
const lows = {}, lowest = (root, f) => lows[f.body + '_' + f.spin] ??= (() => { let low = 9; const v = new THREE.Vector3(); root.updateMatrixWorld(true); root.traverse(o => { if (!o.isMesh) return; const p = o.geometry.attributes.position; for (let i = 0; i < p.count; i++) low = Math.min(low, v.fromBufferAttribute(p, i).applyMatrix4(o.matrixWorld).y); }); return low; })();
frames.forEach((f, i) => {
  if (!f) return;
  const pet = new THREE.Group(), hd = new THREE.Group(), inner = new THREE.Group();
  hd.position.set(...f.head.at); hd.rotation.set(f.head.pitch, f.head.yaw, f.head.roll, 'YXZ'); inner.position.set(...headPivot.map(v => -v)); hd.add(inner);
  for (const [n, m, eye] of parts) if (!eye || eye === f.eye) inner.add(make(n, m));
  pet.add(make('b' + f.body, bodyMat), hd);
  const root = new THREE.Group(); if (f.about) { pet.position.set(...f.about.map(v => -v)); root.position.set(...f.about); root.rotation.x = f.spin; } root.add(pet); scene.add(root);
  if (f.land) root.position.y -= lowest(root, f) * f.land;
  root.position.z += f.mid; relight(f.yaw);
  const u = 1 / f.k, YAW = f.yaw, cam = new THREE.OrthographicCamera(-f.x * u, (200 - f.x) * u, f.y * u, (f.y - 200) * u, 0.1, 40);
  cam.position.set(Math.sin(YAW) * 15 * Math.cos(UP), 15 * Math.sin(UP), Math.cos(YAW) * 15 * Math.cos(UP)); cam.lookAt(0, 0, 0);
  r.setClearColor(0, 0); r.render(scene, cam); c.drawImage(r.domElement, i % COLS * N, Math.floor(i / COLS) * N); scene.remove(root);
});
const pre = document.createElement('pre'); pre.id = 'png'; pre.textContent = out.toDataURL('image/png').split(',')[1]; document.body.append(pre);
