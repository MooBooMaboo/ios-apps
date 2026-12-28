"""Sculpts, meshes, rigs, unwraps and bakes the gloves.   python tools/build_gloves.py [size]
Size 0 keeps the baked textures and only rebuilds mesh, weights and rig.
Needs: pip install bpy numpy scikit-image pillow. Writes assets/glove_{left,right}.glb and textures."""
import os, sys, time; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from multiprocessing import Pool
import glove_sdf as G, arm_sdf as A
from glove_sdf import V, unit
HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); OUT = HERE + '/assets/'; T0 = time.time()
ROTOR_AT = V(A.CX + A.FLOOR + .0078, A.WINCH_Y, A.CZ)
log = lambda *a: print(f'[{time.time()-T0:5.1f}s]', *a, flush=True)
PL = {P.name: P for P in G.plates()}

def plate_at(P, w): q = P.local(w); return P.field(w, q, G.body(w))
def dist(part, p):
    if part == 'body': return G.body(p)
    if part == 'arm': return A.arm(p)[0]
    if part == 'rotor': return A.rotor(p)[0]
    return plate_at(PL[part], p)[0]
def ev(job): return dist(job[0], job[1])
def split(p, n=150000): return [p[i:i + n] for i in range(0, len(p), n)] or [p]

def surface(pool, part, lo, hi, h, P=None):
    from skimage.measure import marching_cubes
    ax = [np.arange(l, u, h, dtype=np.float32) for l, u in zip(lo, hi)]; g = np.stack(np.meshgrid(*ax, indexing='ij'), -1); sh = g.shape[:3]; g = g.reshape(-1, 3)
    w = g if P is None else P.o + g[:, :1] * P.x + g[:, 1:2] * P.y + g[:, 2:] * P.z
    d = np.concatenate(pool.map(ev, [(part, c) for c in split(w)])).reshape(sh); v, f, _, _ = marching_cubes(d, 0.); v = (V(*lo) + v * h).astype(np.float32)
    if P is not None: v = P.o + v[:, :1] * P.x + v[:, 1:2] * P.y + v[:, 2:] * P.z
    a, b, c = v[f[:, 0]], v[f[:, 1]], v[f[:, 2]]                # faces must point outwards
    return v, (f if (a * np.cross(b, c)).sum() > 0 else f[:, ::-1])

def total(p, group):
    """Everything that can shade a point, for ambient occlusion."""
    if group == 'arm': return A.arm(p)[0]
    d = G.body(p)
    for P in PL.values():
        q = P.local(p); k = np.all((q > P.lo - .002) & (q < P.hi + .002), 1)
        if k.any(): d[k] = np.minimum(d[k], np.maximum(P.field(p[k], q[k], d[k])[0], 0) if False else P.field(p[k], q[k], G.body(p[k]))[0])
    return d

def shade(job):
    """Texels on one part -> colour, (ao, rough, metal, glow), world normal."""
    part, p = job; e = 1.1e-4; E = np.eye(3, dtype=np.float32) * e
    f = (lambda q: dist(part, q))
    for _ in range(3): n = unit(np.stack([f(p + E[k]) - f(p - E[k]) for k in range(3)], 1)); p = p - n * np.clip(f(p), -.0012, .0012)[:, None]
    if part == 'body':
        n = G.normal(p, e=3e-4); t = unit(np.cross(n, V(.3, .2, 1))); b = np.cross(n, t); h, col, m = G.detail(p, n); k = 1.3e-4
        ht = G.detail(p + t * k, n)[0] - G.detail(p - t * k, n)[0]; hb = G.detail(p + b * k, n)[0] - G.detail(p - b * k, n)[0]
        N = unit(n - t * (ht / (2 * k))[:, None] - b * (hb / (2 * k))[:, None]); cav = np.clip(1 + np.minimum(h, 0) / .0006, .45, 1)
    else:
        _, col, m = A.arm(p) if part == 'arm' else A.rotor(p) if part == 'rotor' else plate_at(PL[part], p); N = n
        # Edge wear and grime from curvature
        k = 5e-4; curv = sum(f(p + E[i] / e * k) + f(p - E[i] / e * k) for i in range(3)) / k; w = p * (1 if part != 'rotor' else 1)
        worn = np.clip(curv - .55 + .35 * G.noise(w, .004, 2), 0, 1) * (m[:, 1] < .5); col = col * (1 + .45 * worn[:, None]) * (1 + .07 * G.noise(w, .009, 4)[:, None])
        grime = np.clip(-curv - .25 + .3 * G.noise(w, .006, 6), 0, 1); col = col * (1 - .5 * grime[:, None]); m = m.copy(); m[:, 0] = np.clip(m[:, 0] + .10 * G.noise(w, .005, 9) + .2 * grime - .08 * worn, .12, 1); cav = 1.
    g = 'arm' if part in ('arm',) else 'hand'; ao = np.zeros(len(p))
    if part == 'rotor': ao += 1
    else:
        wsum = 0
        for s, w in ((.0007, 1.), (.0016, .8), (.0034, .6), (.0070, .5), (.0130, .4)): ao += w * np.clip(total(p + n * s, g) / s, 0, 1); wsum += w
        ao /= wsum
    return np.clip(col, 0, 1), np.stack([np.clip(ao, .08, 1) * cav, m[:, 0], m[:, 1], m[:, 2], m[:, 3] if m.shape[1] > 3 else np.ones(len(p))], 1), N

def main():
    size = int(sys.argv[1]) if len(sys.argv) > 1 else 2048
    import bpy, bmesh
    from mathutils import Vector, Matrix
    pool = Pool(os.cpu_count())
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
    def obj(name, v, f, tris):
        m = bpy.data.meshes.new(name); m.vertices.add(len(v)); m.vertices.foreach_set('co', v.astype(np.float32).ravel()); m.loops.add(len(f) * 3); m.loops.foreach_set('vertex_index', f.astype(np.int32).ravel())
        m.polygons.add(len(f)); m.polygons.foreach_set('loop_start', np.arange(0, len(f) * 3, 3, dtype=np.int32)); m.update(calc_edges=True); m.validate(); m.shade_smooth()
        o = bpy.data.objects.new(name, m); sc.collection.objects.link(o); d = o.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, tris / len(f)); d.use_collapse_triangulate = True
        dg = bpy.context.evaluated_depsgraph_get(); n = bpy.data.meshes.new_from_object(o.evaluated_get(dg)); o.modifiers.clear(); o.data = n; n.shade_smooth(); return o
    def unwrap(o, angle=1.0, seams=None):
        bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active = o; o.select_set(True); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
        if seams is None: bpy.ops.uv.smart_project(angle_limit=angle, island_margin=.004)
        else:
            bm = bmesh.from_edit_mesh(o.data); bm.faces.ensure_lookup_table()
            for e in bm.edges: e.seam = bool(len(e.link_faces) == 2 and seams[e.link_faces[0].index] != seams[e.link_faces[1].index])
            bmesh.update_edit_mesh(o.data); bpy.ops.uv.unwrap(method='MINIMUM_STRETCH', margin=.004)
        bpy.ops.object.mode_set(mode='OBJECT')
    def verts(o): a = np.empty(len(o.data.vertices) * 3, np.float32); o.data.vertices.foreach_get('co', a); return a.reshape(-1, 3)

    v, f = surface(pool, 'body', (-.028, -.140, -.092), (.062, .083, .078), .0010); body = obj('body', v, f, 12500); log('body', len(f))
    me = body.data; co = verts(body); tri = np.array([t.vertices[:] for t in me.polygons]); c = co[tri].mean(1); n = np.concatenate(pool.map(G.normal, split(c)))
    th = G.chain(c, 'thumb'); D = np.min([G.chain(c, k)[1] for k in G.FINGERS[:4]], 0); isth = (th[1] < D) & (th[0] > .012); out = np.where(isth[:, None], -G.THUMB_PAD, V(1, 0, 0)); lab = ((n * out).sum(1) > -.20).astype(int)
    # Smooth the seam so the unwrap has clean borders
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); nb = [[g.index for e in q.edges for g in e.link_faces if g is not q] for q in bm.faces]; bm.free()
    for _ in range(12): lab = np.array([int(sum(lab[j] for j in k) * 2 + lab[i] > len(k)) for i, k in enumerate(nb)])
    unwrap(body, seams=lab); log('body unwrapped')
    objs = [body]
    for P in PL.values():
        v, f = surface(pool, P.name, P.lo, P.hi, P.step * 1.5, P); objs.append(obj(P.name, v, f, 1500 if P.name == 'shield' else 460 if P.name.endswith('1') else 340)); unwrap(objs[-1], .9)
    v, f = surface(pool, 'arm', (-.012, .046, -.040), (.090, .270, .060), .00075); arm = obj('arm', v, f, 9400); unwrap(arm, .8)
    v, f = surface(pool, 'rotor', (-.006, -.026, -.026), (.007, .026, .026), .0004); rot = obj('rotor', v, f, 1400); unwrap(rot, .8); log('meshes', [len(o.data.polygons) for o in objs + [arm, rot]])

    def pack(group, boost):
        # Same texel size everywhere, except that armour gets a sharper share.
        for o in group:
            m = o.data; a = sum(p.area for p in m.polygons); uv = np.empty(len(m.loops) * 2, np.float32); m.uv_layers.active.data.foreach_get('uv', uv); uv = uv.reshape(-1, 3, 2); e1, e2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]; ua = np.abs(e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]).sum() / 2
            m.uv_layers.active.data.foreach_set('uv', (uv * np.sqrt(a / ua) * 5 * boost(o.name)).ravel())
        bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in group]; bpy.context.view_layer.objects.active = group[0]; bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT')
        bpy.ops.uv.pack_islands(rotate=True, margin=.004, shape_method='CONCAVE'); bpy.ops.object.mode_set(mode='OBJECT')
    pack(objs, lambda n: 1. if n == 'body' else 1.35); pack([arm, rot], lambda n: 1.); log('packed')

    def bake(group, name):
        import PIL.Image as I; from scipy.ndimage import distance_transform_edt
        img = np.zeros((size, size, 3), np.float32); orm = np.zeros((size, size, 5), np.float32); nor = np.zeros((size, size, 3), np.float32); hit = np.zeros((size, size), bool); nor[..., 2] = 1
        for o in group:
            m = o.data; m.calc_tangents(); L = len(m.loops); get = lambda c, a, k: (lambda b: (c.foreach_get(a, b), b.reshape(-1, 3, k))[1])(np.empty(L * k, np.float32))
            uv = get(m.uv_layers.active.data, 'uv', 2); N = get(m.loops, 'normal', 3); Tn = get(m.loops, 'tangent', 3); sg = get(m.loops, 'bitangent_sign', 1); vi = np.empty(L, np.int32); m.loops.foreach_get('vertex_index', vi); P = verts(o)[vi].reshape(-1, 3, 3)
            px = uv * size - .5; acc = []
            for i in range(len(px)):
                a, b, c = px[i]; x0, y0 = np.floor(px[i].min(0)).astype(int) - 1; x1, y1 = np.ceil(px[i].max(0)).astype(int) + 2; x0, y0 = max(x0, 0), max(y0, 0); x1, y1 = min(x1, size), min(y1, size)
                if x1 <= x0 or y1 <= y0: continue
                gx, gy = np.meshgrid(np.arange(x0, x1), np.arange(y0, y1)); den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
                if abs(den) < 1e-9: continue
                u = ((b[1] - c[1]) * (gx - c[0]) + (c[0] - b[0]) * (gy - c[1])) / den; w = ((c[1] - a[1]) * (gx - c[0]) + (a[0] - c[0]) * (gy - c[1])) / den; k = (u > -.08) & (w > -.08) & (u + w < 1.08)
                if k.any(): B = np.stack([u[k], w[k], 1 - u[k] - w[k]], 1).astype(np.float32); acc.append((gy[k], gx[k], B @ P[i], B @ N[i], B @ Tn[i], np.full(k.sum(), sg[i, 0, 0])))
            Y, X, P, N, Tn, sg = [np.concatenate(q) for q in zip(*acc)]; _, uq = np.unique(Y * size + X, return_index=True); Y, X, P, N, Tn, sg = Y[uq], X[uq], P[uq], unit(N[uq]), Tn[uq], sg[uq]
            r = pool.map(shade, [(o.name, q) for q in split(P, 40000)]); col, om, W = [np.concatenate(q) for q in zip(*r)]
            Tn = unit(Tn - N * (Tn * N).sum(1, keepdims=True)); Bn = np.cross(N, Tn) * sg[:, None]
            img[Y, X] = col; orm[Y, X] = om; q = np.stack([(W * Tn).sum(1), (W * Bn).sum(1), np.maximum((W * N).sum(1), .05)], 1); nor[Y, X] = unit(q); hit[Y, X] = True
            if o.name in ('body', 'arm'): log('baked', o.name, len(P))
        ix = distance_transform_edt(~hit, return_distances=False, return_indices=True); img, orm, nor = [q[ix[0], ix[1]][::-1] for q in (img, orm, nor)]
        srgb = np.where(img < .0031308, img * 12.92, 1.055 * np.maximum(img, 1e-6) ** (1 / 2.4) - .055); q8 = lambda a: (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)
        I.fromarray(q8(np.concatenate([srgb, orm[..., 3:4]], 2))).save(OUT + name + '_albedo.png'); I.fromarray(q8(orm[..., [0, 1, 2, 4]] if orm[..., 4].min() < 1 else orm[..., :3])).save(OUT + name + '_orm.png'); I.fromarray(q8(nor * .5 + .5)).save(OUT + name + '_normal.png'); log('textures', name, f'{hit.mean():.0%} used')

    if size: bake(objs, 'glove'); bake([arm, rot], 'arm')

    # Weights, joined skin, both hands
    for o in objs:
        co = verts(o); w = G.weights(co) if o is body else None
        for b in G.BONES: o.vertex_groups.new(name=b)
        if w is None: o.vertex_groups[PL[o.name].bone].add(list(range(len(co))), 1, 'REPLACE')
        else:
            for j in range(w.shape[1]):
                for i in np.nonzero(w[:, j] > .002)[0]: o.vertex_groups[j].add([int(i)], float(w[i, j]), 'REPLACE')
    for o in objs + [arm, rot]: o.data.materials.clear(); o.data.materials.append(bpy.data.materials.get('arm' if o in (arm, rot) else 'glove') or bpy.data.materials.new('arm' if o in (arm, rot) else 'glove'))
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in objs]; bpy.context.view_layer.objects.active = body; bpy.ops.object.join(); body.name = body.data.name = 'glove'
    for side, sx in (('right', 1), ('left', -1)):
        ad = bpy.data.armatures.new('rig'); rig = bpy.data.objects.new('rig', ad); sc.collection.objects.link(rig); bpy.ops.object.select_all(action='DESELECT'); rig.select_set(True); bpy.context.view_layer.objects.active = rig; bpy.ops.object.mode_set(mode='EDIT')
        mir = lambda v: Vector((float(v[0]) * sx, float(v[1]), float(v[2])))
        root = ad.edit_bones.new('hand'); root.head = (0, 0, 0); root.tail = (0, .02, 0); root.roll = 0
        cuff = ad.edit_bones.new('cuff'); cuff.head = mir(G.WRIST); cuff.tail = mir(G.WRIST + V(0, .02, 0)); cuff.roll = 0; cuff.parent = root
        for fn in G.FINGERS:
            js = G.joints(fn); parent = root
            for k in (1, 2, 3):
                a, b = mir(js[k - 1]), mir(js[k]); y = (b - a).normalized(); pad = mir(G.THUMB_PAD if fn == 'thumb' else V(-1, 0, 0)); x = y.cross(pad).normalized(); z = x.cross(y)
                M = Matrix(((x.x, y.x, z.x, a.x), (x.y, y.y, z.y, a.y), (x.z, y.z, z.z, a.z), (0, 0, 0, 1))); new = None
                for sfx in ('', 'h'): e = ad.edit_bones.new(f'{fn}_{k}{sfx}'); e.head = a; e.tail = b; e.matrix = M; e.length = (b - a).length * (1 if not sfx else .4); e.parent = parent; new = e if not sfx else new
                parent = new
        bpy.ops.object.mode_set(mode='OBJECT'); made = [rig]
        for src in (body, arm, rot):
            o = src.copy(); o.data = src.data.copy(); sc.collection.objects.link(o); o.name = {'glove': 'glove_mesh'}.get(src.data.name.split('.')[0], src.name.split('.')[0] + '_mesh'); made.append(o)
            if sx < 0: o.data.transform(Matrix.Diagonal((-1, 1, 1, 1))); o.data.flip_normals()
            if src is body: o.parent = rig; md = o.modifiers.new('rig', 'ARMATURE'); md.object = rig
        bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in made]
        [o.data.validate() for o in bpy.data.objects if o.type == 'MESH']; bpy.ops.export_scene.gltf(filepath=OUT + f'glove_{side}.glb', export_format='GLB', use_selection=True, export_yup=False, export_tangents=True, export_materials='PLACEHOLDER', export_animations=False, export_skins=True, export_all_influences=False, export_rest_position_armature=True)
        for o in made: bpy.data.objects.remove(o)
        log('exported', side, os.path.getsize(OUT + f'glove_{side}.glb') // 1024, 'KB')

if __name__ == '__main__': main()
