"""Meshes, unwraps, bakes, weighs and rigs the hero's body and mask.
python Tools/hero/build_hero.py paint out_dir [texture size]     paint: a module with bulk() and paint(), such as paint_rope
Writes body.glb and body_{albedo,orm,normal}.png. Needs numpy scipy scikit-image pillow bpy, and MakeHuman's data (see human.py)."""
import importlib, os, sys, time; sys.path[:0] = [os.path.dirname(os.path.abspath(__file__)), os.path.dirname(sys.argv[1]) or '.']
import numpy as np
from multiprocessing import Pool
import frames as F
from frames import V, unit, smooth
P_ = importlib.import_module(os.path.basename(sys.argv[1]).replace('.py', '')); OUT = sys.argv[2] + '/'; SIZE = int(sys.argv[3]) if len(sys.argv) > 3 else 2048; T0 = time.time(); CPUS = int(os.environ.get('CPUS', os.cpu_count()))
log = lambda *a: print(f'[{time.time()-T0:5.1f}s]', *a, flush=True)
CELL = float(os.environ.get('CELL', .0108)); MASK_TRIS = 5200                                    # the body is an even net, so it bends without tearing the pattern

def field(job):
    part, p = job; d = F.base(p); k = np.abs(d) < .012; d = d.copy(); d[k] -= P_.bulk(p[k], part); c = F.COLLAR(F.fold(p))
    return (np.maximum(d + TUCK * smooth(-.004, .001, c), c - .007) if part == 'body' else np.maximum(d, -c)).astype(np.float32)      # the body ends just inside the mask
TUCK = .0016
def split(p, n=60000): return [p[i:i + n] for i in range(0, len(p), n)] or [p]

def surface(pool, part, lo, hi, h):
    from skimage.measure import marching_cubes
    lo, hi = V(*lo), V(*hi); K = 8; n = np.ceil((hi - lo) / (h * K)).astype(int); full = n * K + 1; d = np.full(full, 1., np.float32)
    b = np.stack(np.meshgrid(*[np.arange(k) for k in n], indexing='ij'), -1).reshape(-1, 3); dm = np.concatenate(pool.map(field, [(part, c) for c in split((lo + (b + .5) * K * h).astype(np.float32))])); hot = np.abs(dm) < K * h * 1.45
    for q, v in zip(b[~hot], dm[~hot]): i = q * K; d[i[0]:i[0] + K + 1, i[1]:i[1] + K + 1, i[2]:i[2] + K + 1] = v
    o = np.stack(np.meshgrid(*[np.arange(K + 1)] * 3, indexing='ij'), -1).reshape(-1, 3); key = np.unique(np.ravel_multi_index((b[hot][:, None] * K + o[None]).reshape(-1, 3).T, full)); ijk = np.stack(np.unravel_index(key, full), 1)
    d[tuple(ijk.T)] = np.concatenate(pool.map(field, [(part, c) for c in split((lo + ijk * h).astype(np.float32))])); v, f, _, _ = marching_cubes(d, 0.); v = (lo + v * h).astype(np.float32); a, b_, c = v[f[:, 0]], v[f[:, 1]], v[f[:, 2]]
    return v, (f if (a * np.cross(b_, c)).sum() > 0 else f[:, ::-1])

def even(pool, v, f, rounds=12):
    """Slide the corners along the surface until the triangles are about the same size."""
    e = np.unique(np.sort(np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]), 1), axis=0); mid = v[:, 0] < 1e-5; e = e[~(mid[e[:, 0]] ^ mid[e[:, 1]])]; e0, e1 = np.concatenate([e, e[:, ::-1]]).T; deg = np.maximum(np.bincount(e0, minlength=len(v)), 1)[:, None]
    for k in range(rounds):
        s = np.stack([np.bincount(e0, v[e1, i], minlength=len(v)) for i in range(3)], 1) / deg; q = (v + (s - v) * .6).astype(np.float32); q[mid, 0] = 0
        d, n = [np.concatenate(a) for a in zip(*pool.map(settle, split(q, 8000)))]; n[mid, 0] = 0; v = np.where((F.COLLAR(q) > -.004)[:, None], v, q - n * d[:, None])
    return v.astype(np.float32)
def settle(p): return field(('body', p)), F.normal(p, .0010, lambda q: field(('body', q)))

def shade(job):
    part, p = job; f = lambda q: F.base(q) - P_.bulk(q, part)
    for _ in range(2): n = F.normal(p, .0008, f); p = p - n * np.clip(f(p), -.003, .003)[:, None]
    n = F.normal(p, .0008, f); s = F.normal(p, .004); t, b = F.tangents(n); e = 1.6e-4; h, col, m = P_.paint(p, s, part); up = lambda q: P_.paint(q, s, part)[0]
    W = unit(n - t * ((up(p + t * e) - up(p - t * e)) / (2 * e))[:, None] - b * ((up(p + b * e) - up(p - b * e)) / (2 * e))[:, None]); ao = np.zeros(len(p)); ws = 0; lift = F.base(p)      # how far bulk() has moved the skin here
    for r, w in ((.004, .5), (.010, 1.), (.024, 1.), (.050, .8), (.085, .5)): ao += w * np.clip((F.base(p + s * r) - lift) / r, 0, 1); ws += w
    ao = (ao / ws) ** .9; k = .006; curv = sum(F.base(p + a) + F.base(p - a) - 2 * lift for a in np.eye(3, dtype=np.float32) * k) / k; col = col * np.clip(1 + .55 * curv, .62, 1.16)[:, None]      # deeper in the hollows, brighter where it stretches
    return np.clip(col, 0, 1), np.stack([np.clip(ao, .12, 1), m[:, 0], m[:, 1], m[:, 2], m[:, 3] if m.shape[1] > 3 else np.ones(len(p))], 1), W      # the last one picks the cloth, see build_weave.py

BONES = ['hips', 'spine', 'chest', 'neck', 'head', 'arm_h', 'arm', 'thigh_h', 'thigh', 'shin_h', 'shin', 'foot_h', 'foot', 'toe']; MIDDLE = 5
AT = dict(hips=F.PELVIS, spine=F.SPINE, chest=F.CHEST, neck=F.NECK, head=F.SKULL, arm_h=F.SHOULDER, arm=F.SHOULDER, thigh_h=F.HIP, thigh=F.HIP, shin_h=F.KNEE, shin=F.KNEE, foot_h=F.ANKLE, foot=F.ANKLE, toe=F.BALL)
def weights(p, edges, part):
    """MakeHuman's own weights, gathered onto our bones. Half bones carry half the bend, so joints keep their volume."""
    from scipy.spatial import cKDTree
    q = F.fold(p); w = np.zeros((len(p), len(BONES)), np.float32); I = {b: i for i, b in enumerate(BONES)}
    if part == 'mask': c = F.COLLAR(q); a = smooth(.004, .050, c) - smooth(.050, .125, c); h = smooth(.050, .125, c); w[:, I['neck']], w[:, I['head']], w[:, I['chest']] = a, h, 1 - a - h; return w
    u, r = F.on_arm(q); L = np.linalg.norm(F.ELBOW0 - F.SHOULDER); k = np.where((u > .03) & (r < .1), (u - .03) * ((L - .03) / (F.UPPER - .03) - 1), 0); d, i = cKDTree(F.HUMAN_V).query(q + np.outer(k, F.ARM), k=40, workers=CPUS); g = np.exp(-(d ** 2 - d[:, :1] ** 2) / (2 * .017 ** 2)); g /= g.sum(1, keepdims=True)
    H = lambda *names: (F.HUMAN_W[:, [j for j, n in enumerate(F.HUMAN_N) if any(n == s or n.startswith(s) and n.endswith('.R') for s in names)]].sum(1)[i] * g).sum(1)
    e0, e1 = edges.T; deg = np.zeros(len(p)); np.add.at(deg, e0, 1); np.add.at(deg, e1, 1)
    def soft(x, n=14):
        for _ in range(n): s = np.zeros(len(x)); np.add.at(s, e0, x[e1]); np.add.at(s, e1, x[e0]); x = .4 * x + .6 * s / np.maximum(deg, 1)
        return x
    half = lambda c: (smooth(0, .55, c) - smooth(.45, 1, c), smooth(.45, 1, c)); arm = np.where((u > .17) & (r < .1), 1, np.clip(H('upperarm', 'lowerarm', 'wrist', 'finger') + .45 * H('shoulder01'), 0, 1)); arm = soft(arm); ah, af = half(arm)
    leg = soft(np.clip(H('upperleg', 'lowerleg', 'foot', 'toe'), 0, 1)); lh, lf = half(np.where(q[:, 1] < .82, 1, leg)); shin = soft(np.where(q[:, 1] < .42, 1, np.where(q[:, 1] > .64, 0, H('lowerleg', 'foot', 'toe')))); sh, sf = half(np.clip(shin, 0, 1)); foot = soft(np.where(q[:, 1] > .20, 0, H('foot', 'toe'))); fh, ff = half(np.clip(foot, 0, 1)); toe = soft(smooth(-.120, -.160, q[:, 2]) * (q[:, 1] < .11), 3)
    y = q[:, 1]; c = soft(smooth(1.100, 1.260, y)); s = soft(smooth(.985, 1.105, y)); rest = 1 - ah - af; w[:, I['arm_h']], w[:, I['arm']] = ah, af; w[:, I['chest']] = rest * c; w[:, I['spine']] = rest * s * (1 - c); rest = rest * (1 - s) * (1 - c)
    w[:, I['hips']] = rest * (1 - lh - lf); w[:, I['thigh_h']] = rest * lh; f = rest * lf; w[:, I['thigh']] = f * (1 - sh - sf); w[:, I['shin_h']] = f * sh; f = f * sf; w[:, I['shin']] = f * (1 - fh - ff); w[:, I['foot_h']] = f * fh; w[:, I['foot']] = f * ff * (1 - toe); w[:, I['toe']] = f * ff * toe
    cut = np.sort(w, 1)[:, -4][:, None]; w = np.where(w >= cut, w, 0); return w / np.maximum(w.sum(1, keepdims=True), 1e-6)

def main():
    import bpy, bmesh
    from mathutils import Vector
    os.makedirs(OUT, exist_ok=True); pool = Pool(CPUS); bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
    def verts(o): a = np.empty(len(o.data.vertices) * 3, np.float32); o.data.vertices.foreach_get('co', a); return a.reshape(-1, 3)
    def obj(name, v, f, tris):
        m = bpy.data.meshes.new(name); m.vertices.add(len(v)); m.vertices.foreach_set('co', v.ravel()); m.loops.add(len(f) * 3); m.loops.foreach_set('vertex_index', f.astype(np.int32).ravel()); m.polygons.add(len(f)); m.polygons.foreach_set('loop_start', np.arange(0, len(f) * 3, 3, dtype=np.int32)); m.update(calc_edges=True); m.validate()
        o = bpy.data.objects.new(name, m); sc.collection.objects.link(o); d = o.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, tris / len(f)); d.use_collapse_triangulate = True; n = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); o.modifiers.clear(); o.data = n; n.shade_smooth(); bm = bmesh.new(); bm.from_mesh(n)
        for w in bm.verts:                                                                     # the cut edge goes back on the mirror plane
            if abs(w.co.x) < .012 and any(len(e.link_faces) == 1 for e in w.link_edges): w.co.x = 0
        bm.to_mesh(n); bm.free(); return o
    def activate(o, mode='OBJECT'): bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.mode_set(mode=mode)
    v, f = surface(pool, 'body', (0, -.008, -.215), (.475, 1.56, .175), CELL); v = even(pool, v, f); body = obj('body', v, f, len(f)); log('body', len(f)); v, f = surface(pool, 'mask', (0, 1.40, -.180), (.135, 1.80, .125), .0014); mask = obj('mask', v, f, MASK_TRIS); log('mask', len(f)); objs = [body, mask]
    for o in objs:
        c = np.array([q.center for q in o.data.polygons]); m = o.data; cap = np.abs(F.COLLAR(c)) < .0010; flat = np.array([q.normal[1] < -.75 for q in m.polygons]); bm = bmesh.new(); bm.from_mesh(m); bm.faces.ensure_lookup_table()
        if o is mask: bmesh.ops.delete(bm, geom=[bm.faces[int(i)] for i in np.nonzero(cap & flat)[0]], context='FACES')          # the mask is open at the neck; the body is closed under it
        for w in bm.verts:                                                                     # a clean hem
            k = F.COLLAR(np.array([w.co[:]], np.float32))[0]
            if o is mask and abs(k) < .0022 and any(len(e.link_faces) == 1 or e.calc_face_angle(0) > .5 for e in w.link_edges): w.co.y -= k
        bm.to_mesh(m); bm.free()
    def seams(o, label):
        """Unwrap in a few big pieces, cut where the labels change."""
        m = o.data; bm = bmesh.new(); bm.from_mesh(m); bm.faces.ensure_lookup_table(); nb = [[g.index for e in q.edges for g in e.link_faces if g is not q] for q in bm.faces]
        for _ in range(8): label = np.array([max(set(k := [label[j] for j in nb[i]] + [label[i]]), key=k.count) for i in range(len(label))])
        for e in bm.edges: e.seam = bool(len(e.link_faces) == 2 and label[e.link_faces[0].index] != label[e.link_faces[1].index])
        bm.to_mesh(m); bm.free(); activate(o, 'EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.unwrap(method='MINIMUM_STRETCH', margin=.002); bpy.ops.object.mode_set(mode='OBJECT')
    c = np.array([q.center[:] for q in body.data.polygons], np.float32); n = np.array([q.normal[:] for q in body.data.polygons], np.float32); u, r = F.on_arm(c); arm = (u > .02) & (r < .10) & (c[:, 0] > .17); ankle = c[:, 1] < .105
    lab = np.where(arm, 2 + (n[:, 2] > 0), np.where(ankle, np.where((n[:, 1] < -.75) & (c[:, 1] < .02), 7, 6), np.where(c[:, 1] < .93, 4 + (n[:, 2] > 0), n[:, 2] > 0))); lab = np.where(F.COLLAR(c) > .0052, 8, lab); seams(body, lab)
    c = np.array([q.center[:] for q in mask.data.polygons], np.float32); seams(mask, np.where(c[:, 2] > -.045, 1, 0)); log('unwrapped')
    for o in objs:
        m = o.data; a = sum(q.area for q in m.polygons); uv = np.empty(len(m.loops) * 2, np.float32); m.uv_layers.active.data.foreach_get('uv', uv); uv = uv.reshape(-1, 3, 2); e1, e2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]; m.uv_layers.active.data.foreach_set('uv', (uv * np.sqrt(a / (np.abs(e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]).sum() / 2)) * (1.7 if o is mask else 1.)).ravel())
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in objs]; bpy.context.view_layer.objects.active = body; bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.pack_islands(rotate=True, margin=.0022, shape_method='CONCAVE'); bpy.ops.object.mode_set(mode='OBJECT'); log('packed')

    if SIZE:
        import PIL.Image as I; from scipy.ndimage import distance_transform_edt
        img = np.zeros((SIZE, SIZE, 3), np.float32); orm = np.zeros((SIZE, SIZE, 5), np.float32); nor = np.zeros((SIZE, SIZE, 3), np.float32); hit = np.zeros((SIZE, SIZE), bool); nor[..., 2] = 1
        for o in objs:
            m = o.data; m.calc_tangents(); L = len(m.loops); get = lambda c, a, k: (lambda b: (c.foreach_get(a, b), b.reshape(-1, 3, k))[1])(np.empty(L * k, np.float32)); uv = get(m.uv_layers.active.data, 'uv', 2); N = get(m.loops, 'normal', 3); Tn = get(m.loops, 'tangent', 3); sg = get(m.loops, 'bitangent_sign', 1); vi = np.empty(L, np.int32); m.loops.foreach_get('vertex_index', vi); P = verts(o)[vi].reshape(-1, 3, 3); px = uv * SIZE - .5; acc = []
            for i in range(len(px)):
                a, b, c = px[i]; x0, y0 = np.maximum(np.floor(px[i].min(0)).astype(int) - 1, 0); x1, y1 = np.minimum(np.ceil(px[i].max(0)).astype(int) + 2, SIZE)
                if x1 <= x0 or y1 <= y0: continue
                gx, gy = np.meshgrid(np.arange(x0, x1), np.arange(y0, y1)); den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
                if abs(den) < 1e-9: continue
                u = ((b[1] - c[1]) * (gx - c[0]) + (c[0] - b[0]) * (gy - c[1])) / den; w = ((c[1] - a[1]) * (gx - c[0]) + (a[0] - c[0]) * (gy - c[1])) / den; e = .6 / max(abs(den) ** .5, 1); k = (u > -e) & (w > -e) & (u + w < 1 + e)
                if k.any(): B = np.stack([u[k], w[k], 1 - u[k] - w[k]], 1).astype(np.float32); acc.append((gy[k], gx[k], B @ P[i], B @ N[i], B @ Tn[i], np.full(k.sum(), sg[i, 0, 0])))
            Y, X, P, N, Tn, sg = [np.concatenate(q) for q in zip(*acc)]; _, uq = np.unique(Y * SIZE + X, return_index=True); Y, X, P, N, Tn, sg = Y[uq], X[uq], P[uq], unit(N[uq]), Tn[uq], sg[uq]; P[:, 0] = np.maximum(P[:, 0], 1e-5); log('texels', o.name, len(P))
            col, om, W = [np.concatenate(q) for q in zip(*pool.map(shade, [(o.name, q) for q in split(P, 30000)]))]; Tn = unit(Tn - N * (Tn * N).sum(1, keepdims=True)); Bn = np.cross(N, Tn) * sg[:, None]; img[Y, X] = col; orm[Y, X] = om; nor[Y, X] = unit(np.stack([(W * Tn).sum(1), (W * Bn).sum(1), np.maximum((W * N).sum(1), .05)], 1)); hit[Y, X] = True; log('baked', o.name)
        ix = distance_transform_edt(~hit, return_distances=False, return_indices=True); img, orm, nor = [q[ix[0], ix[1]][::-1] for q in (img, orm, nor)]; srgb = np.where(img < .0031308, img * 12.92, 1.055 * np.maximum(img, 1e-6) ** (1 / 2.4) - .055); q8 = lambda a: (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)
        I.fromarray(q8(np.concatenate([srgb, orm[..., 3:4]], 2))).save(OUT + 'body_albedo.png'); I.fromarray(q8(orm[..., [0, 1, 2, 4]])).save(OUT + 'body_orm.png'); I.fromarray(q8(nor * .5 + .5)).save(OUT + 'body_normal.png'); log('textures', f'{hit.mean():.0%} used')

    names = [(b, 0) for b in BONES[:MIDDLE]] + [(b, s) for s in (1, -1) for b in BONES[MIDDLE:]]; label = lambda b, s: b if s == 0 else b + ('_r' if s > 0 else '_l'); ad = bpy.data.armatures.new('rig'); rig = bpy.data.objects.new('rig', ad); sc.collection.objects.link(rig); activate(rig, 'EDIT')
    for b, s in names: e = ad.edit_bones.new(label(b, s)); q = AT[b]; e.head = Vector((float(q[0]) * (s or 1), float(q[1]), float(q[2]))); e.tail = e.head + Vector((0, .05, 0)); e.roll = 0
    bpy.ops.object.mode_set(mode='OBJECT')
    for o in objs:
        activate(o); md = o.modifiers.new('m', 'MIRROR'); md.use_axis = (True, False, False); md.use_clip = True; md.merge_threshold = .0005; bpy.ops.object.modifier_apply(modifier='m'); co = verts(o); ca = o.data.color_attributes.new('Color', 'FLOAT_COLOR', 'POINT'); ca.data.foreach_set('color', np.stack([(co[:, 0] > 0) * 1., np.zeros(len(co)), np.zeros(len(co)), np.ones(len(co))], 1).astype(np.float32).ravel()); o.data.color_attributes.active_color = ca
        ed = np.empty(len(o.data.edges) * 2, np.int32); o.data.edges.foreach_get('vertices', ed); w = weights(co, ed.reshape(-1, 2), o.name)
        for b, s in names: o.vertex_groups.new(name=label(b, s))
        for j, b in enumerate(BONES):
            for i in np.nonzero(w[:, j] > .004)[0]: o.vertex_groups[b if j < MIDDLE else label(b, 1 if co[i, 0] >= 0 else -1)].add([int(i)], float(w[i, j]), 'REPLACE')
        o.parent = rig; md = o.modifiers.new('rig', 'ARMATURE'); md.object = rig
        if o is mask: o.name = o.data.name = 'helmet'
        o.data.materials.clear(); o.data.materials.append(bpy.data.materials.new('body')); log(o.name, len(o.data.polygons), 'tris')
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in objs + [rig]]; bpy.ops.export_scene.gltf(filepath=OUT + 'body.glb', export_format='GLB', use_selection=True, export_yup=False, export_tangents=True, export_materials='PLACEHOLDER', export_animations=False, export_skins=True, export_vertex_color='ACTIVE', export_all_influences=False, export_rest_position_armature=True); log('exported', os.path.getsize(OUT + 'body.glb') // 1024, 'KB')

if __name__ == '__main__': main()
