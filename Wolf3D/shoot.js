// 在無視窗的 Edge 裡把每個影格拍成透明小圖，排成一大張
import * as THREE from 'three';
import { studio } from './studio.js';
import bin from './tmp/scene.bin';
import { index, frames } from './tmp/scene.json';
const headPivot = [0, 1.10, 0.05];
const N = 448, COLS = 16, UP = 0.42; // 俯視角度
const r = new THREE.WebGLRenderer({ antialias: true, alpha: true, preserveDrawingBuffer: true, premultipliedAlpha: false }); r.setSize(N, N, false);
const scene = new THREE.Scene(), relight = studio(r, scene);
const buf = bin.buffer.slice(bin.byteOffset, bin.byteOffset + bin.byteLength);
const mat = (rough, spec) => new THREE.MeshPhysicalMaterial({ vertexColors: true, roughness: rough, specularIntensity: spec });
const clay = mat(0.46, 1), gloss = mat(0.2, 0.4), glow = new THREE.MeshBasicMaterial({ color: '#fff' });
const geo = {}, make = (n, m) => { if (!geo[n]) { const g = geo[n] = new THREE.BufferGeometry(), o = index[n], f = k => new THREE.BufferAttribute(new Float32Array(buf, ...o[k]), 3); g.setAttribute('position', f('P')); g.setAttribute('normal', f('N')); g.setAttribute('color', f('C')); g.setIndex(new THREE.BufferAttribute(new Uint32Array(buf, ...o.I), 1)); } return new THREE.Mesh(geo[n], m); };
const out = document.createElement('canvas'); out.width = N * COLS; out.height = N * Math.ceil(frames.length / COLS); const c = out.getContext('2d');
frames.forEach((f, i) => {
  if (!f) return;
  const wolf = new THREE.Group(), hd = new THREE.Group(), inner = new THREE.Group();
  hd.position.set(...f.head.at); hd.rotation.set(f.head.pitch, f.head.yaw, f.head.roll, 'YXZ'); inner.position.set(...headPivot.map(v => -v)); hd.add(inner);
  inner.add(make('head', clay), make('nose', gloss)); if (f.eye === 'open') inner.add(make('open', gloss), make('lights', glow)); else inner.add(make(f.eye, clay));
  wolf.add(make('b' + f.body, clay), hd);
  const root = new THREE.Group(); if (f.about) { wolf.position.set(...f.about.map(v => -v)); root.position.set(...f.about); root.rotation.x = f.spin; } root.add(wolf); scene.add(root);
  root.position.z += f.mid; relight(f.yaw);
  const u = 1 / f.k, YAW = f.yaw, cam = new THREE.OrthographicCamera(-f.x * u, (200 - f.x) * u, f.y * u, (f.y - 200) * u, 0.1, 40);
  cam.position.set(Math.sin(YAW) * 15 * Math.cos(UP), 15 * Math.sin(UP), Math.cos(YAW) * 15 * Math.cos(UP)); cam.lookAt(0, 0, 0);
  r.setClearColor(0, 0); r.render(scene, cam); c.drawImage(r.domElement, i % COLS * N, Math.floor(i / COLS) * N); scene.remove(root);
});
const pre = document.createElement('pre'); pre.id = 'png'; pre.textContent = out.toDataURL('image/png').split(',')[1]; document.body.append(pre);
