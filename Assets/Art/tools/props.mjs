// glTF/GLB -> <name>.bytes (Unity axes) + textures folder. usage: node props.mjs <meshopt_decoder.module.js> <in> <out dir> <name>
// bytes: int vertices, int submeshes, then positions, normals, uvs (float), then per submesh: int count + int indices
import fs from 'fs'; import path from 'path'; import { pathToFileURL } from 'url';
const [lib, input, out, name] = process.argv.slice(2);
const { MeshoptDecoder } = await import(pathToFileURL(path.resolve(lib))); await MeshoptDecoder.ready;
const raw = fs.readFileSync(input), glb = raw.toString('latin1', 0, 4) === 'glTF';
const jl = glb ? raw.readUInt32LE(12) : 0, g = JSON.parse(glb ? raw.toString('utf8', 20, 20 + jl) : raw);
const bufs = g.buffers.map(b => b.uri ? fs.readFileSync(path.join(path.dirname(input), b.uri)) : glb ? raw.subarray(28 + jl) : null);
const view = i => { const v = g.bufferViews[i], x = v.extensions?.EXT_meshopt_compression; if (!x) return { d: bufs[v.buffer].subarray(v.byteOffset || 0, (v.byteOffset || 0) + v.byteLength), s: v.byteStride };
  const o = new Uint8Array(x.count * x.byteStride); MeshoptDecoder.decodeGltfBuffer(o, x.count, x.byteStride, bufs[x.buffer].subarray(x.byteOffset || 0, (x.byteOffset || 0) + x.byteLength), x.mode, x.filter); return { d: Buffer.from(o.buffer), s: v.byteStride }; };
const N = { SCALAR: 1, VEC2: 2, VEC3: 3, VEC4: 4 }, T = { 5120: ['readInt8', 1, 127], 5121: ['readUInt8', 1, 255], 5122: ['readInt16LE', 2, 32767], 5123: ['readUInt16LE', 2, 65535], 5125: ['readUInt32LE', 4, 1], 5126: ['readFloatLE', 4, 1] };
const read = i => { const a = g.accessors[i], n = N[a.type], [f, z, m] = T[a.componentType], { d, s } = view(a.bufferView), st = s || n * z, r = []; for (let k = 0; k < a.count; k++) { const e = []; for (let c = 0; c < n; c++) { const q = d[f]((a.byteOffset || 0) + k * st + c * z); e.push(a.normalized ? Math.max(q / m, -1) : q); } r.push(e); } return r; };
const mul = (a, b) => { const r = Array(16).fill(0); for (let c = 0; c < 4; c++) for (let w = 0; w < 4; w++) for (let k = 0; k < 4; k++) r[c * 4 + w] += a[k * 4 + w] * b[c * 4 + k]; return r; };
const local = n => { if (n.matrix) return n.matrix; const [x, y, z, w] = n.rotation || [0, 0, 0, 1], [a, b, c] = n.scale || [1, 1, 1], t = n.translation || [0, 0, 0];
  return [(1 - 2 * (y * y + z * z)) * a, 2 * (x * y + z * w) * a, 2 * (x * z - y * w) * a, 0, 2 * (x * y - z * w) * b, (1 - 2 * (x * x + z * z)) * b, 2 * (y * z + x * w) * b, 0, 2 * (x * z + y * w) * c, 2 * (y * z - x * w) * c, (1 - 2 * (x * x + y * y)) * c, 0, ...t, 1]; };
const P = [], Q = [], U = [], subs = new Map();
const walk = (i, m) => { const n = g.nodes[i], w = mul(m, local(n)); if (n.mesh !== undefined) for (const p of g.meshes[n.mesh].primitives) {
  const pos = read(p.attributes.POSITION), nor = read(p.attributes.NORMAL), uv = read(p.attributes.TEXCOORD_0), idx = read(p.indices).flat(), at = P.length / 3, x = g.materials[p.material].pbrMetallicRoughness.baseColorTexture?.extensions?.KHR_texture_transform, o = x?.offset || [0, 0], s = x?.scale || [1, 1];
  const inv = [w[0] ** 2 + w[1] ** 2 + w[2] ** 2, w[4] ** 2 + w[5] ** 2 + w[6] ** 2, w[8] ** 2 + w[9] ** 2 + w[10] ** 2];
  pos.forEach(([a, b, c], k) => { P.push(-(w[0] * a + w[4] * b + w[8] * c + w[12]), w[1] * a + w[5] * b + w[9] * c + w[13], w[2] * a + w[6] * b + w[10] * c + w[14]);
    const [d, e, f] = [nor[k][0] / inv[0], nor[k][1] / inv[1], nor[k][2] / inv[2]], q = [-(w[0] * d + w[4] * e + w[8] * f), w[1] * d + w[5] * e + w[9] * f, w[2] * d + w[6] * e + w[10] * f], l = Math.hypot(...q) || 1; Q.push(...q.map(v => v / l));
    U.push(uv[k][0] * s[0] + o[0], 1 - (uv[k][1] * s[1] + o[1])); });
  const t = subs.get(p.material) || []; for (let k = 0; k < idx.length; k += 3) t.push(at + idx[k], at + idx[k + 2], at + idx[k + 1]); subs.set(p.material, t); }
  (n.children || []).forEach(c => walk(c, w)); };
g.scenes[g.scene || 0].nodes.forEach(i => walk(i, [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1]));
const mn = [9, 9, 9], mx = [-9, -9, -9]; for (let i = 0; i < P.length; i++) { mn[i % 3] = Math.min(mn[i % 3], P[i]); mx[i % 3] = Math.max(mx[i % 3], P[i]); }
for (let i = 0; i < P.length; i++) P[i] -= i % 3 === 1 ? mn[1] : (mn[i % 3] + mx[i % 3]) / 2;
const i32 = a => Buffer.from(new Int32Array(a).buffer), f32 = a => Buffer.from(new Float32Array(a).buffer), parts = [i32([P.length / 3, subs.size]), f32(P), f32(Q), f32(U)];
let k = 0; const img = (t, kind) => { if (!t) return; const x = g.textures[t.index], im = g.images[x.source ?? x.extensions?.EXT_texture_webp?.source]; fs.writeFileSync(path.join(out, `${name}${k}_${kind}.src`), im.uri ? fs.readFileSync(path.join(path.dirname(input), im.uri)) : view(im.bufferView).d); };
for (const [m, t] of subs) { parts.push(i32([t.length]), i32(t)); const q = g.materials[m]; img(q.pbrMetallicRoughness.baseColorTexture, 'c'); img(q.normalTexture, 'n'); img(q.pbrMetallicRoughness.metallicRoughnessTexture, 'arm'); k++; }
fs.writeFileSync(path.join(out, name + '.bytes'), Buffer.concat(parts));
console.log(name, P.length / 3, [...subs].map(([m, t]) => g.materials[m].name + ' ' + t.length / 3), mx.map((v, i) => +(v - mn[i]).toFixed(3)));
