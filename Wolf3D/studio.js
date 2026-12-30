import * as THREE from 'three';
// 柔光棚：四周均勻、上方較亮，加一片正前上方的大柔光箱
// look：可換掉四周的明暗、柔光箱、主燈與底光
export function studio(r, scene, look = {}) {
const { dim = [0.5, 1.0], boxes = [[-2.5, 7.5, 8, 7, 6, 5.5], [9, 5, -3, 4, 8, 1.6], [-9, 5, -3, 4, 8, 1.6]], sun = 0.35, side = 0.35, soft = 0.02, env = 0.88, hemi, high = 7, key: tone = '#ffffff' } = look;
const box = new THREE.Scene();
box.add(new THREE.Mesh(new THREE.SphereGeometry(20, 32, 32), new THREE.ShaderMaterial({ side: THREE.BackSide, vertexShader: 'varying vec3 d;void main(){d=normalize(position);gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}', fragmentShader: `varying vec3 d;void main(){vec3 n=normalize(d);float v=mix(${dim[0].toFixed(3)},${dim[1].toFixed(3)},smoothstep(-1.,1.,n.y));gl_FragColor=vec4(vec3(v),1.);}` })));
for (const [x, y, z, w, h, c] of boxes) { const m = new THREE.Mesh(new THREE.PlaneGeometry(w, h), new THREE.MeshBasicMaterial({ color: new THREE.Color(c, c, c * 0.98), side: THREE.DoubleSide })); m.position.set(x, y, z); m.lookAt(0, 0, 0); box.add(m); }
scene.environment = new THREE.PMREMGenerator(r).fromScene(box, soft).texture; scene.environmentIntensity = env;
const key = new THREE.DirectionalLight(tone, sun); scene.add(key, key.target);
if (hemi) scene.add(new THREE.HemisphereLight(...hemi)); // [上方顏色, 下方顏色, 強度]：完全平滑的底光
return a => { key.position.set(Math.sin(a - side) * 3, high, Math.cos(a - side) * 3); scene.environmentRotation.y = a; };
}
