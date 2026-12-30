// 模型產生器：node build.mjs <動物> → dist/<動物>.glb 與 dist/<動物>_preview.html
import { output } from './output.mjs';
const name = process.argv[2] || 'wolf', { default: A } = await import(`./${name}.mjs`), t0 = Date.now();
const CELL = +process.env.CELL || 0.022; // 網格精細度，越小越細
await output(await A.nodes(CELL), name, A.title, [0, 1.10, 0.05], A.view, A.mats, A.look);
console.log('time', Date.now() - t0, 'ms');
