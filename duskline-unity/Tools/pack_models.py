"""Turns the .glb models into the flat .bytes files Pack.cs reads, so the game needs no glTF importer.
python Tools/pack_models.py in.glb out.bytes ...   Everything stays in game space (right-handed, metres)."""
import json, struct, sys
import numpy as np
SLEEVE = .172, 1.62             # beyond this far up the forearm, stretch by this much
KIND = {5121: 'u1', 5123: '<u2', 5125: '<u4', 5126: '<f4'}; WIDTH = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}

def pack(src, dst):
    b = open(src, 'rb').read(); n = struct.unpack_from('<I', b, 12)[0]; j = json.loads(b[20:20 + n]); data = b[28 + n:]
    def acc(i):
        a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; t = np.dtype(KIND[a['componentType']]); w = WIDTH[a['type']]
        o = v.get('byteOffset', 0) + a.get('byteOffset', 0); st = v.get('byteStride', t.itemsize * w)
        r = np.lib.stride_tricks.as_strided(np.frombuffer(data, 'u1', count=st * (a['count'] - 1) + t.itemsize * w, offset=o), (a['count'], t.itemsize * w), (st, 1)).copy()
        r = r.view(t).reshape(a['count'], w)
        return r / np.float32(np.iinfo(t).max) if a.get('normalized') else r
    nodes = j['nodes']; up = {c: i for i, q in enumerate(nodes) for c in q.get('children', [])}
    joints = j['skins'][0]['joints'] if j.get('skins') else []
    order = []                                                                         # parents first
    def visit(k):
        if k in order: return
        if up.get(k) in joints: visit(up[k])
        order.append(k)
    for k in joints: visit(k)
    s = lambda t: struct.pack('<B', len(t)) + t.encode()
    out = [b'DSK1', struct.pack('<i', len(order))]
    for k in order:
        q = nodes[k]; out += [s(q['name']), struct.pack('<i3f4f', order.index(up[k]) if up.get(k) in joints else -1, *q.get('translation', (0, 0, 0)), *q.get('rotation', (0, 0, 0, 1)))]
    meshes = [q for q in nodes if 'mesh' in q]; out.append(struct.pack('<i', len(meshes)))
    for q in meshes:
        p = j['meshes'][q['mesh']]['primitives'][0]; A = p['attributes']; idx = acc(p['indices']).reshape(-1, 3)[:, ::-1].astype('<i4'); pos = acc(A['POSITION'])
        nor = acc(A['NORMAL']).astype('<f4').copy(); tan = acc(A['TANGENT']).astype('<f4').copy()
        if q['name'] == 'arm_mesh' and pos[:, 1].max() < .27:                          # an older, shorter sleeve: draw it out until it meets the elbow
            pos = pos.astype('<f4').copy(); far = pos[:, 1] > SLEEVE[0]; k = SLEEVE[1]
            pos[far, 1] = SLEEVE[0] + (pos[far, 1] - SLEEVE[0]) * k; nor[far, 1] /= k; nor /= np.maximum(np.linalg.norm(nor, axis=1, keepdims=True), 1e-9); tan[far, 1] *= k; tan[:, :3] /= np.maximum(np.linalg.norm(tan[:, :3], axis=1, keepdims=True), 1e-9)
        uv = acc(A['TEXCOORD_0']).astype('<f4').copy(); uv[:, 1] = 1 - uv[:, 1]
        col = acc(A['COLOR_0'])[:, 0].astype('<f4') if 'COLOR_0' in A else np.full(len(pos), 1. if 'right' in src else 0., '<f4')
        skin = 'JOINTS_0' in A
        out += [s(q['name']), struct.pack('<iii', len(pos), idx.size, skin), idx.tobytes(), pos.astype('<f4').tobytes(), nor.tobytes(), tan.tobytes(), uv.tobytes(), col.tobytes()]
        if skin:
            m = np.array([order.index(k) for k in joints], 'u1'); w = acc(A['WEIGHTS_0']).astype('<f4'); w = w / w.sum(1, keepdims=True); out += [m[acc(A['JOINTS_0'])].tobytes(), w.tobytes()]
        print(dst.split('/')[-1], q['name'], len(pos), 'corners', idx.size // 3, 'triangles', 'skinned' if skin else '', pos.min(0).round(3), pos.max(0).round(3))
    open(dst, 'wb').write(b''.join(out))

if __name__ == '__main__':
    for a, b_ in zip(sys.argv[1::2], sys.argv[2::2]): pack(a, b_)
