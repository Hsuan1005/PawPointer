import * as THREE from 'three';
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js';
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js';
import { studio } from './studio.js';
import data from './dist/wolf.glb';

const r = new THREE.WebGLRenderer({ antialias: true, preserveDrawingBuffer: true });
r.setPixelRatio(Math.min(devicePixelRatio, 2));
document.body.prepend(r.domElement);
const scene = new THREE.Scene(); scene.background = new THREE.Color('#ebebea');
const relight = studio(r, scene, LOOK);
const g2 = document.createElement('canvas'); g2.width = g2.height = 256; { const c = g2.getContext('2d'); for (const [x, y, w, h, o] of [[128, 128, 120, 120, 0.30], [128, 128, 74, 78, 0.35]]) { c.save(); c.translate(x, y); c.scale(w / 128, h / 128); const q = c.createRadialGradient(0, 0, 10, 0, 0, 128); q.addColorStop(0, `rgba(60,52,50,${o})`); q.addColorStop(1, 'rgba(60,52,50,0)'); c.fillStyle = q; c.fillRect(-128, -128, 256, 256); c.restore(); } }
const floor = new THREE.Mesh(new THREE.PlaneGeometry(2.3, 2.9), new THREE.MeshBasicMaterial({ map: new THREE.CanvasTexture(g2), transparent: true, depthWrite: false, toneMapped: false })); floor.rotation.x = -Math.PI / 2; floor.position.set(0.05, -0.002, -0.38); scene.add(floor);

const cam = new THREE.PerspectiveCamera(9, 1, 1, 90), ctl = new OrbitControls(cam, r.domElement);
// 用長鏡頭，透視變形小，跟草圖一致
ctl.target.set(0, 1.02, -0.2); ctl.enableDamping = true; ctl.minDistance = 10; ctl.maxDistance = 42; ctl.maxPolarAngle = 1.6; ctl.autoRotateSpeed = 2.2;
let goal = null;
const SIDE = 82 * Math.PI / 180; // 草圖的側面其實往前偏約 8 度，看得到另一側的耳朵與腳
const put = a => new THREE.Vector3(Math.sin(a) * 22.8, 2.4, Math.cos(a) * 22.8);
const views = { front: 0, side: SIDE, back: Math.PI, angle: 0.65 };
cam.position.copy(put(views.angle));
const spin = document.getElementById('spin');
const setSpin = v => { ctl.autoRotate = v; spin.setAttribute('aria-pressed', v); };
spin.onclick = () => { goal = null; setSpin(!ctl.autoRotate); };
document.querySelectorAll('[data-v]').forEach(b => b.onclick = () => { setSpin(false); goal = put(views[b.dataset.v]); });
ctl.addEventListener('start', () => { goal = null; });

const light = relight; // 燈光跟著視角
let wolf;
new GLTFLoader().parse(data.buffer.slice(data.byteOffset, data.byteOffset + data.byteLength), '', g => {
  // 頂點顏色的第四個值是遮蔽程度：凹處與陰影裡的反光也要跟著變弱
  g.scene.traverse(o => { if (o.isMesh && o.geometry.attributes.color?.itemSize === 4) { o.material.transparent = false; o.material.depthWrite = true; o.material.onBeforeCompile = s => { s.fragmentShader = s.fragmentShader.replace('#include <aomap_fragment>', '#include <aomap_fragment>\nreflectedLight.directSpecular *= vColor.a; reflectedLight.indirectSpecular *= vColor.a;'); }; } });
  wolf = g.scene; scene.add(wolf); window.ready = true;
}, e => { document.getElementById('hint').textContent = '模型載入失敗：' + e; });

const rows = location.hash === '#rows'; // 開發用：每一面各佔一列(1344x598)，位置與比例跟草圖截圖相同
const sheet = location.hash === '#sheet'; // 開發用：用跟草圖完全相同的位置與比例輸出三視圖 (1344x756)
if (sheet || rows) { document.querySelector('nav').style.display = document.getElementById('hint').style.display = 'none'; r.setPixelRatio(rows ? 2 : 1); }
function size() { r.setSize(innerWidth, innerHeight); cam.aspect = innerWidth / innerHeight; cam.fov = cam.aspect < 0.9 ? 12.6 : 9; cam.updateProjectionMatrix(); }
addEventListener('resize', size); size();
r.setAnimationLoop(() => {
  if (rows && wolf) {
    r.setScissorTest(true); floor.visible = false;
    VIEW.forEach(([a, cx, gy], i) => {
      const o = new THREE.OrthographicCamera(-cx / 200, (1344 - cx) / 200, gy / 200, (gy - 598) / 200, 0.1, 40), t = 0.03;
      o.position.set(Math.sin(a) * 12, 12 * t, Math.cos(a) * 12); o.lookAt(0, 0, 0); light(a);
      const y0 = innerHeight - 598 * (i + 1); r.setViewport(0, y0, 1344, 598); r.setScissor(0, y0, 1344, 598); r.render(scene, o);
    });
    return;
  }
  if (sheet && wolf) {
    r.setScissorTest(true);
    for (const [a, x0, x1, cx] of [[0, 0, 440, 245], [SIDE, 440, 950, 650], [Math.PI, 950, 1344, 1099]]) {
      const o = new THREE.OrthographicCamera((x0 - cx) / 200, (x1 - cx) / 200, 642 / 200, -114 / 200, 0.1, 40), t = 0.03; // 微微俯視，跟草圖一樣看得到地面
      o.position.set(Math.sin(a) * 12, 12 * t, Math.cos(a) * 12); o.lookAt(0, 0, 0); light(a);
      const y0 = innerHeight - 756; r.setViewport(x0, y0, x1 - x0, 756); r.setScissor(x0, y0, x1 - x0, 756); r.render(scene, o);
    }
    return;
  }
  if (goal) { const s = new THREE.Spherical().setFromVector3(cam.position.clone().sub(ctl.target)), t = new THREE.Spherical().setFromVector3(goal.clone().sub(ctl.target)); let d = t.theta - s.theta; d = Math.atan2(Math.sin(d), Math.cos(d)); s.theta += d * 0.14; s.phi += (t.phi - s.phi) * 0.14; s.radius += (t.radius - s.radius) * 0.14; cam.position.setFromSpherical(s).add(ctl.target); if (Math.abs(d) < 0.002) goal = null; }
  ctl.update();
  light(Math.atan2(cam.position.x, cam.position.z));
  r.render(scene, cam);
});
