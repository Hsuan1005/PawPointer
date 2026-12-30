// 動作圖產生器：node sprites.mjs <動物>（平常用 sprites.sh 一次做完）
// 公版動作 + 動物的外形：每個姿勢重新生成身體，頭部共用；再用無視窗的 Edge 拍成透明小圖
import fs from 'node:fs';
import { createHash } from 'node:crypto';
import { Worker, isMainThread, parentPort, workerData } from 'node:worker_threads';
import actions from './actions.mjs';

const CELL = +process.env.CELL || 0.036, BOX = [[-1.0, -0.6, -2.0], [1.45, 2.15, 1.85]], seq = n => [...Array(n).keys()];
const animal = isMainThread ? process.argv[2] || 'wolf' : workerData.animal, { default: A } = await import(`./${animal}.mjs`);
const { bodies, frames, acts } = actions(A.shape), TMP = 'tmp/' + animal;
if (!isMainThread) {
  for (const i of workerData.part) parentPort.postMessage({ i, m: A.body(bodies[i], CELL, BOX) });
} else {
  const t0 = Date.now(), only = process.env.ONLY?.split(','), use = new Set(frames.filter((_, i) => !only || only.some(n => i >= acts[n].start && i < acts[n].start + acts[n].count * (acts[n].dirs || 1))).map(f => f.body));
  const src = Buffer.concat(['lib', ...(fs.readFileSync(animal + '.mjs', 'utf8').includes('./pup.mjs') ? ['pup'] : []), animal].map(n => fs.readFileSync(n + '.mjs'))), name = i => TMP + '/cache/' + createHash('md5').update(src).update(JSON.stringify([bodies[i], CELL])).digest('hex'), W = 10, made = {};
  fs.mkdirSync(TMP + '/cache', { recursive: true });
  const jobs = [...use].filter(i => !fs.existsSync(name(i)) || !(made[i] = JSON.parse(fs.readFileSync(name(i)))));
  await Promise.all(seq(W).map(w => new Promise((ok, no) => { const part = jobs.filter((_, i) => i % W === w); if (!part.length) return ok(); new Worker(new URL(import.meta.url), { workerData: { animal, part }, env: process.env }).on('message', ({ i, m }) => { made[i] = m; fs.writeFileSync(name(i), JSON.stringify(m)); }).on('error', no).on('exit', ok); })));
  const parts = A.parts(CELL), info = { mats: A.mats, look: A.look, bodyMat: A.bodyMat, parts: Object.entries(parts).map(([n, { mat, eye }]) => [n, mat, eye]) };
  // 分成幾份，各自拍照與打包
  const parts_n = +process.env.PARTS || 10, size = Math.ceil(frames.length / parts_n);
  fs.writeFileSync(TMP + '/acts.json', JSON.stringify(acts));
  for (const k of seq(parts_n)) {
    const bufs = [], index = {}; let off = 0;
    const put = (name, m) => { const o = {}; for (const k of 'PNCIA') { if (!m[k]) continue; const a = k === 'I' ? Uint32Array.from(m.I) : Float32Array.from(m[k]), b = Buffer.from(a.buffer); o[k] = [off, a.length]; off += b.length; bufs.push(b); } index[name] = o; };
    const mine = frames.slice(k * size, (k + 1) * size).map(f => use.has(f.body) ? f : null);
    for (const [n, m] of Object.entries(parts)) put(n, m.m); for (const i of new Set(mine.filter(Boolean).map(f => f.body))) put('b' + i, made[i]);
    fs.mkdirSync(TMP + '/p' + k, { recursive: true });
    fs.writeFileSync(`${TMP}/p${k}/scene.bin`, Buffer.concat(bufs)); fs.writeFileSync(`${TMP}/p${k}/scene.json`, JSON.stringify({ ...info, index, frames: mine, first: k * size }));
  }
  console.log('new bodies', jobs.length, 'of', bodies.length, 'frames', frames.length, 'mesh', Date.now() - t0, 'ms');
}
