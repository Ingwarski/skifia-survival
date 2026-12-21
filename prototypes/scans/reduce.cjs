// Optional source preparation only. Run in a scratch folder with the original
// boulder_01.bin from manifest.json and meshoptimizer 0.25.0 installed there.
// node reduce.cjs writes Boulder.bytes. Neither Node nor network access is
// needed to stage the checked-in derivative.
const fs = require('node:fs');
const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const { MeshoptSimplifier: meshopt } = require('meshoptimizer');

async function reduce() {
    const raw = fs.readFileSync('boulder_01.bin');
    assert.equal(crypto.createHash('sha256').update(raw).digest('hex'),
        '7f5b06503d62bd95bfe9c6b8a354a5cc8ff04a4d271a8cf87a3e3125db4232d7');
    // Packed float32 attributes and uint32 indices from the original glTF.
    const p = new Float32Array(raw.buffer, raw.byteOffset, 201126);
    const uv = new Float32Array(raw.buffer, raw.byteOffset + 1609008, 134084);
    const faces = new Uint32Array(raw.buffer, raw.byteOffset + 2145344, 198366);
    const vertices = new Map(), xyz = [], st = [];
    for (let i = 0; i < faces.length; i++) {
        const v = faces[i];
        const point = [p[v*3], p[v*3+1], p[v*3+2]];
        const tex = [uv[v*2], uv[v*2+1]];
        const key = [...point, ...tex].join(',');
        if (!vertices.has(key)) {
            vertices.set(key, xyz.length / 3);
            xyz.push(...point);
            st.push(...tex);
        }
        faces[i] = vertices.get(key);
    }
    await meshopt.ready;
    const [reduced] = meshopt.simplifyWithAttributes(faces, Float32Array.from(xyz), 3,
        Float32Array.from(st), 2, [0.6, 0.6], null, 4800 * 3, 0.03);
    // Seven collapsed creases leave opposing triangles with identical
    // positions but different UVs. Remove those pairs before welding normals.
    const visible = new Map();
    for (let i = 0; i < reduced.length; i += 3) {
        const tri = Array.from(reduced.subarray(i, i + 3));
        const key = tri.map(v => xyz.slice(v*3, v*3 + 3).join(',')).sort().join(';');
        if (!visible.delete(key)) visible.set(key, tri);
    }
    const indices = Uint32Array.from([...visible.values()].flat());
    const [remap, count] = meshopt.compactMesh(indices);
    assert(count > 0 && count < 65536);
    const positions = [], uvs = [], normals = [], smooth = new Map();
    for (let i = 0; i < remap.length; i++) {
        const id = remap[i];
        if (id >= count) continue;
        const [x, y, z] = xyz.slice(i * 3, i * 3 + 3);
        // Put the long axis along local X, embed the base and fit the scan to
        // the original contact envelope. Unity texture V starts at the bottom.
        const h = (y + 0.073643) * 2.59 - 1.12;
        const pos = [-(z + 0.033273) * 1.75 + 0.18*h + 0.07, h, -(x + 0.112092) * 1.86 - 0.06*h];
        const key = pos.join(',');
        if (!smooth.has(key)) smooth.set(key, [0, 0, 0]);
        positions[id] = pos;
        normals[id] = smooth.get(key);
        uvs[id] = [st[i*2], 1 - st[i*2+1]];
    }
    const out = Buffer.alloc(8 + count * 32 + indices.length * 2);
    out.write('SKR1');
    out.writeUInt16LE(count, 4);
    out.writeUInt16LE(indices.length / 3, 6);
    for (let i = 0; i < indices.length; i += 3) {
        // The axis conversion changes handedness. Accumulate area-weighted
        // outward normals across UV seams so the lighting stays continuous.
        const ids = [indices[i], indices[i+2], indices[i+1]];
        const [a, b, c] = ids.map(id => positions[id]);
        const u = b.map((v, j) => v - a[j]), v = c.map((x, j) => x - a[j]);
        const face = [u[1]*v[2] - u[2]*v[1], u[2]*v[0] - u[0]*v[2], u[0]*v[1] - u[1]*v[0]];
        ids.forEach((id, j) => {
            out.writeUInt16LE(id, 8 + count*32 + (i+j)*2);
            for (let k = 0; k < 3; k++) normals[id][k] += face[k];
        });
    }
    for (let i = 0; i < count; i++) {
        const n = normals[i];
        const length = Math.hypot(...n);
        assert(length > 0);
        const data = [...positions[i], ...n.map(v => v / length), ...uvs[i]];
        data.forEach((v, k) => out.writeFloatLE(v, 8 + i*32 + k*4));
    }
    fs.writeFileSync('Boulder.bytes', out, { flag: 'wx' });
}
reduce();
