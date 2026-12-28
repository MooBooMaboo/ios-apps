"""Meshes, unwraps, bakes and rigs the body.   python tools/build_body.py [size]
Size 0 keeps the baked textures. Needs: pip install bpy numpy scipy scikit-image pillow.
Writes assets/body.glb (body, helmet, 22 loose bones) and body_{albedo,orm,normal}.png."""
import os, sys, time; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from multiprocessing import Pool
import body_sdf as S
from glove_sdf import V, unit
HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); OUT = HERE + '/assets/'; T0 = time.time()
log = lambda *a: print(f'[{time.time()-T0:5.1f}s]', *a, flush=True)
F = {'body': S.field, 'helmet': S.helmet}
def coarse(job): return F[job[0]](job[1], False)[0]
def split(p, n=60000): return [p[i:i + n] for i in range(0, len(p), n)] or [p]

def surface(pool, part, lo, hi, h):
    """Marching cubes, but only looking closely where the surface can be."""
    from skimage.measure import marching_cubes
    lo, hi = V(*lo), V(*hi); K = 8; n = np.ceil((hi - lo) / (h * K)).astype(int); full = n * K + 1; d = np.full(full, 1., np.float32)
    ax = [np.arange(k) for k in n]; b = np.stack(np.meshgrid(*ax, indexing='ij'), -1).reshape(-1, 3); mid = (lo + (b + .5) * K * h).astype(np.float32)
    dm = np.concatenate(pool.map(coarse, [(part, c) for c in split(mid)])); hot = np.abs(dm) < K * h * 1.45; log(part, 'blocks', hot.sum(), 'of', len(b))
    for q, v in zip(b[~hot], dm[~hot]): i = q * K; d[i[0]:i[0] + K + 1, i[1]:i[1] + K + 1, i[2]:i[2] + K + 1] = v
    o = np.stack(np.meshgrid(*[np.arange(K + 1)] * 3, indexing='ij'), -1).reshape(-1, 3); idx = (b[hot][:, None] * K + o[None]).reshape(-1, 3); key = np.unique(np.ravel_multi_index(idx.T, full)); ijk = np.stack(np.unravel_index(key, full), 1)
    d[tuple(ijk.T)] = np.concatenate(pool.map(coarse, [(part, c) for c in split((lo + ijk * h).astype(np.float32))]))
    v, f, _, _ = marching_cubes(d, 0.); v = (lo + v * h).astype(np.float32); a, b_, c = v[f[:, 0]], v[f[:, 1]], v[f[:, 2]]
    return v, (f if (a * np.cross(b_, c)).sum() > 0 else f[:, ::-1])

def shade(job):
    part, p = job; f = F[part]; e = 3.5e-4; E = np.eye(3, dtype=np.float32) * e
    for _ in range(2):
        g = np.stack([f(p + E[k], False)[0] - f(p - E[k], False)[0] for k in range(3)], 1); p = p - unit(g) * np.clip(f(p, False)[0], -.003, .003)[:, None]
    N = unit(np.stack([f(p + E[k])[0] - f(p - E[k])[0] for k in range(3)], 1)); soft = unit(np.stack([f(p + E[k] * 8, False)[0] - f(p - E[k] * 8, False)[0] for k in range(3)], 1))
    _, col, m = f(p - N * 2e-4); ao = np.zeros(len(p)); ws = 0
    for s, w in ((.0025, 1.), (.006, .9), (.014, .8), (.032, .7), (.070, .5)): ao += w * np.clip(f(p + soft * s, False)[0] / s, 0, 1); ws += w
    k = .0022; curv = sum(f(p + E[i] / e * k, False)[0] + f(p - E[i] / e * k, False)[0] for i in range(3)) / k; hard = (m[:, 1] < .5) & (col[:, 0] > .28) & (m[:, 2] < .5)
    worn = np.clip(curv - .5 + .35 * S.noise(p, .012, 2), 0, 1) * hard; grime = np.clip(-curv - .2 + .3 * S.noise(p, .02, 6), 0, 1); col = col * (1 + .35 * worn - .45 * grime)[:, None]
    m = m.copy(); m[:, 0] = np.clip(m[:, 0] + .10 * S.noise(p, .012, 9) + .2 * grime - .08 * worn, .10, 1)
    return np.clip(col, 0, 1), np.stack([np.clip(ao / ws, .10, 1), m[:, 0], m[:, 1], m[:, 2]], 1), N

def main():
    size = int(sys.argv[1]) if len(sys.argv) > 1 else 2048
    import bpy, bmesh
    from mathutils import Vector
    pool = Pool(os.cpu_count()); bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
    def verts(o): a = np.empty(len(o.data.vertices) * 3, np.float32); o.data.vertices.foreach_get('co', a); return a.reshape(-1, 3)
    def obj(name, v, f, tris):
        m = bpy.data.meshes.new(name); m.vertices.add(len(v)); m.vertices.foreach_set('co', v.astype(np.float32).ravel()); m.loops.add(len(f) * 3); m.loops.foreach_set('vertex_index', f.astype(np.int32).ravel())
        m.polygons.add(len(f)); m.polygons.foreach_set('loop_start', np.arange(0, len(f) * 3, 3, dtype=np.int32)); m.update(calc_edges=True); m.validate()
        o = bpy.data.objects.new(name, m); sc.collection.objects.link(o); d = o.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, tris / len(f)); d.use_collapse_triangulate = True
        n = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); o.modifiers.clear(); o.data = n; n.shade_smooth()
        bm = bmesh.new(); bm.from_mesh(n)                                                          # the cut edge goes back on the mirror plane
        for w in bm.verts:
            if abs(w.co.x) < .010 and any(len(e.link_faces) == 1 for e in w.link_edges): w.co.x = 0
        bm.to_mesh(n); bm.free(); return o
    def activate(o, mode='OBJECT'): bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.mode_set(mode=mode)
    h = .0022
    v, f = surface(pool, 'body', (0, -.002, -.215), (.50, 1.525, .175), h); f = f[~(v[f][:, :, 1] > 1.520).any(1)]; body = obj('body', v, f, 15000); log('body', len(f))
    v, f = surface(pool, 'helmet', (0, 1.515, -.125), (.125, 1.815, .140), .0016); helm = obj('helmet', v, f, 6000); log('helmet', len(f)); objs = [body, helm]
    if size == -1: size = 0
    for o, a in ((body, 1.05), (helm, 1.1)): activate(o, 'EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=a, island_margin=.002); bpy.ops.object.mode_set(mode='OBJECT')
    for o in objs:
        m = o.data; a = sum(p.area for p in m.polygons); uv = np.empty(len(m.loops) * 2, np.float32); m.uv_layers.active.data.foreach_get('uv', uv); uv = uv.reshape(-1, 3, 2); e1, e2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
        m.uv_layers.active.data.foreach_set('uv', (uv * np.sqrt(a / (np.abs(e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]).sum() / 2)) * (1.15 if o is helm else 1.)).ravel())
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in objs]; bpy.context.view_layer.objects.active = body; bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.pack_islands(rotate=True, margin=.0022, shape_method='CONCAVE'); bpy.ops.object.mode_set(mode='OBJECT'); log('unwrapped')

    if size:
        import PIL.Image as I; from scipy.ndimage import distance_transform_edt
        img = np.zeros((size, size, 3), np.float32); orm = np.zeros((size, size, 4), np.float32); nor = np.zeros((size, size, 3), np.float32); hit = np.zeros((size, size), bool); nor[..., 2] = 1
        for o in objs:
            m = o.data; m.calc_tangents(); L = len(m.loops); get = lambda c, a, k: (lambda b: (c.foreach_get(a, b), b.reshape(-1, 3, k))[1])(np.empty(L * k, np.float32))
            uv = get(m.uv_layers.active.data, 'uv', 2); N = get(m.loops, 'normal', 3); Tn = get(m.loops, 'tangent', 3); sg = get(m.loops, 'bitangent_sign', 1); vi = np.empty(L, np.int32); m.loops.foreach_get('vertex_index', vi); P = verts(o)[vi].reshape(-1, 3, 3)
            px = uv * size - .5; acc = []
            for i in range(len(px)):
                a, b, c = px[i]; x0, y0 = np.maximum(np.floor(px[i].min(0)).astype(int) - 1, 0); x1, y1 = np.minimum(np.ceil(px[i].max(0)).astype(int) + 2, size)
                if x1 <= x0 or y1 <= y0: continue
                gx, gy = np.meshgrid(np.arange(x0, x1), np.arange(y0, y1)); den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
                if abs(den) < 1e-9: continue
                u = ((b[1] - c[1]) * (gx - c[0]) + (c[0] - b[0]) * (gy - c[1])) / den; w = ((c[1] - a[1]) * (gx - c[0]) + (a[0] - c[0]) * (gy - c[1])) / den; e = .6 / max(abs(den) ** .5, 1); k = (u > -e) & (w > -e) & (u + w < 1 + e)
                if k.any(): B = np.stack([u[k], w[k], 1 - u[k] - w[k]], 1).astype(np.float32); acc.append((gy[k], gx[k], B @ P[i], B @ N[i], B @ Tn[i], np.full(k.sum(), sg[i, 0, 0])))
            Y, X, P, N, Tn, sg = [np.concatenate(q) for q in zip(*acc)]; _, uq = np.unique(Y * size + X, return_index=True); Y, X, P, N, Tn, sg = Y[uq], X[uq], P[uq], unit(N[uq]), Tn[uq], sg[uq]; P[:, 0] = np.maximum(P[:, 0], 1e-5)
            col, om, W = [np.concatenate(q) for q in zip(*pool.map(shade, [(o.name, q) for q in split(P, 30000)]))]
            Tn = unit(Tn - N * (Tn * N).sum(1, keepdims=True)); Bn = np.cross(N, Tn) * sg[:, None]; img[Y, X] = col; orm[Y, X] = om; nor[Y, X] = unit(np.stack([(W * Tn).sum(1), (W * Bn).sum(1), np.maximum((W * N).sum(1), .05)], 1)); hit[Y, X] = True; log('baked', o.name, len(P))
        ix = distance_transform_edt(~hit, return_distances=False, return_indices=True); img, orm, nor = [q[ix[0], ix[1]][::-1] for q in (img, orm, nor)]
        srgb = np.where(img < .0031308, img * 12.92, 1.055 * np.maximum(img, 1e-6) ** (1 / 2.4) - .055); q8 = lambda a: (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)
        I.fromarray(q8(np.concatenate([srgb, orm[..., 3:]], 2))).save(OUT + 'body_albedo.png'); I.fromarray(q8(orm[..., :3])).save(OUT + 'body_orm.png'); I.fromarray(q8(nor * .5 + .5)).save(OUT + 'body_normal.png'); log('textures', f'{hit.mean():.0%} used')

    # Mirror, colour each side, weigh, rig
    names = [(b, 0) for b in S.BONES[:3]] + [(b, s) for s in (1, -1) for b in S.BONES[3:]]; label = lambda b, s: b if s == 0 else b + ('_r' if s > 0 else '_l')
    ad = bpy.data.armatures.new('rig'); rig = bpy.data.objects.new('rig', ad); sc.collection.objects.link(rig); activate(rig, 'EDIT')
    for b, s in names: e = ad.edit_bones.new(label(b, s)); q = S.AT[b]; e.head = Vector((float(q[0]) * (s or 1), float(q[1]), float(q[2]))); e.tail = e.head + Vector((0, .05, 0)); e.roll = 0
    bpy.ops.object.mode_set(mode='OBJECT')
    for o in objs:
        activate(o); md = o.modifiers.new('m', 'MIRROR'); md.use_axis = (True, False, False); md.use_clip = True; md.merge_threshold = .0005; bpy.ops.object.modifier_apply(modifier='m')
        co = verts(o); ca = o.data.color_attributes.new('Color', 'FLOAT_COLOR', 'POINT'); ca.data.foreach_set('color', np.stack([(co[:, 0] > 0) * 1., np.zeros(len(co)), np.zeros(len(co)), np.ones(len(co))], 1).astype(np.float32).ravel()); o.data.color_attributes.active_color = ca
        if o is body:
            w = S.weights(co)
            for b, s in names: o.vertex_groups.new(name=label(b, s))
            for j, b in enumerate(S.BONES):
                for i in np.nonzero(w[:, j] > .004)[0]: o.vertex_groups[b if j < 3 else label(b, 1 if co[i, 0] >= 0 else -1)].add([int(i)], float(w[i, j]), 'REPLACE')
            o.parent = rig; md = o.modifiers.new('rig', 'ARMATURE'); md.object = rig
        else: o.data.transform(__import__('mathutils').Matrix.Translation((0, -1.665, -.010)))
        o.data.materials.clear(); o.data.materials.append(bpy.data.materials.new('body')); log(o.name, len(o.data.polygons), 'tris')
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in objs + [rig]]
    bpy.ops.export_scene.gltf(filepath=OUT + 'body.glb', export_format='GLB', use_selection=True, export_yup=False, export_tangents=True, export_materials='PLACEHOLDER', export_animations=False, export_skins=True, export_vertex_color='ACTIVE', export_all_influences=False, export_rest_position_armature=True)
    log('exported', os.path.getsize(OUT + 'body.glb') // 1024, 'KB')

if __name__ == '__main__': main()
