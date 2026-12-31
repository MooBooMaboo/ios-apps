"""Bodies and real cloth for the Night Crew: a mannequin made from the hero's body, and garments that are simulated on it.
Used by build_foes.py. Game space: metres, +Y up, -Z forwards."""
import hashlib, os, struct, tempfile
import numpy as np
import bpy
import bmesh
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from scipy.sparse import csr_matrix, diags
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree
from scipy.spatial.transform import Rotation

HERE = os.path.dirname(os.path.abspath(__file__)); MODELS = os.environ.get('DUSK_MODELS') or os.path.join(HERE, '..', 'Assets', 'Duskline', 'Resources', 'Models')
BONES = 'hips spine chest neck head arm_l arm_r fore_l fore_r thigh_l thigh_r shin_l shin_r foot_l foot_r'.split(); B = {n: i for i, n in enumerate(BONES)}
V = lambda *a: np.array(a, float)
unit = lambda a: a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-9)
ease = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
UPPER, FORE = .29, .238

def read(path):
    d = open(path, 'rb').read(); p = [4]
    def rd(f): v = struct.unpack_from('<' + f, d, p[0]); p[0] += struct.calcsize('<' + f); return v if len(v) > 1 else v[0]
    def word(): n = d[p[0]]; s = d[p[0] + 1:p[0] + 1 + n].decode(); p[0] += 1 + n; return s
    def arr(t, n, w): a = np.frombuffer(d, t, n * w, p[0]).reshape(n, w); p[0] += a.nbytes; return a
    bones = [(word(), rd('i'), V(*rd('3f')), V(*rd('4f'))) for _ in range(rd('i'))]; out = {}
    for _ in range(rd('i')):
        name = word(); nv, ni, skin = rd('3i'); f = arr('<i4', ni // 3, 3)[:, ::-1]; v = arr('<f4', nv, 3).astype(float); p[0] += nv * (12 + 16 + 8 + 4)
        out[name] = (v, f, *((arr('u1', nv, 4), arr('<f4', nv, 4)) if skin else (None, None)))
    return bones, out

bones, hero = read(os.path.join(MODELS, 'body.bytes')); at = {n: a for n, _, a, _ in bones}
ARM = unit(V(.6654, -.7465, 0)); REST = {n: at[n] for n in BONES if not n.startswith('fore')}
for s, m in (('_l', -1), ('_r', 1)): REST['fore' + s] = at['arm' + s] + ARM * V(m, 1, 1) * UPPER
MAP = np.array([B[n.replace('_h_', '_').replace('toe', 'foot')] for n, *_ in bones])

def weld(v, f, j=None, w=None):
    _, first, back = np.unique(np.round(v, 5), axis=0, return_index=True, return_inverse=True); f = back.reshape(-1)[f]
    f = f[(f[:, 0] != f[:, 1]) & (f[:, 1] != f[:, 2]) & (f[:, 2] != f[:, 0])]
    if j is None: return v[first], f, first
    W = np.zeros((len(v), len(BONES)))
    for k in range(4): np.add.at(W, (np.arange(len(v)), MAP[j[:, k]]), w[:, k])
    return v[first], f, W[first]
def normals(v, f):
    n = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]]); q = f.reshape(-1); return unit(np.stack([np.bincount(q, np.repeat(n[:, k], 3), len(v)) for k in range(3)], 1))
def edges(f): e = np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]); return np.concatenate([e, e[:, ::-1]])
def even(f, x, times, keep=None):
    e = edges(f); m = csr_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), (len(x), len(x))); m = diags(1 / np.maximum(np.asarray(m.sum(1)).ravel(), 1)) @ m
    for _ in range(times): y = .5 * x + .5 * (m @ x); x = y if keep is None else np.where(keep[:, None], x, y)
    return x

# --- into Blender and back -------------------------------------------------------------------------------------------------
def put(v, f, name='t'):
    me = bpy.data.meshes.new(name); me.from_pydata(np.asarray(v).tolist(), [], np.asarray(f).tolist()); ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob); return ob
def get(ob):
    q = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh(); q.calc_loop_triangles()
    v = np.empty(len(q.vertices) * 3); q.vertices.foreach_get('co', v); f = np.empty(len(q.loop_triangles) * 3, int); q.loop_triangles.foreach_get('vertices', f); return v.reshape(-1, 3), f.reshape(-1, 3)
def drop(*obs):
    for ob in obs: me = ob.data; bpy.data.objects.remove(ob); bpy.data.meshes.remove(me)
def voxel(parts, size, smooth=3):
    """Shapes that overlap become one skin."""
    n = 0; vs, fs = [], []
    for v, f in parts: vs.append(v); fs.append(f + n); n += len(v)
    ob = put(np.concatenate(vs), np.concatenate(fs)); m = ob.modifiers.new('r', 'REMESH'); m.mode = 'VOXEL'; m.voxel_size = size; v, f = get(ob); drop(ob); return even(f, v, smooth), f
def fewer(v, f, faces, keep=None):
    if len(f) <= faces: return v, f
    ob = put(v, f); m = ob.modifiers.new('d', 'DECIMATE'); m.ratio = faces / len(f)
    if keep is not None: g = ob.vertex_groups.new(name='k'); [g.add([int(i)], float(w), 'REPLACE') for i, w in enumerate(keep) if w > 0]; m.vertex_group = 'k'; m.invert_vertex_group = True
    v, f = get(ob); drop(ob); return v, f

def egg(c, size, turn=(0, 0, 0), rings=24, sides=32, power=1.):
    t = np.linspace(0, np.pi, rings + 1)[1:-1]; a = np.arange(sides) * 2 * np.pi / sides
    v = np.array([[0, 1, 0]] + [[np.sin(q) * np.cos(s), np.cos(q), np.sin(q) * np.sin(s)] for q in t for s in a] + [[0, -1, 0]]); v = np.sign(v) * abs(v) ** power
    f = [(0, 1 + (i + 1) % sides, 1 + i) for i in range(sides)]; m = len(v) - 1; last = 1 + (rings - 2) * sides
    for r in range(rings - 2):
        for i in range(sides): p, q = 1 + r * sides + i, 1 + r * sides + (i + 1) % sides; f += [(p, q, q + sides), (p, q + sides, p + sides)]
    f += [(m, last + i, last + (i + 1) % sides) for i in range(sides)]
    return Rotation.from_euler('xyz', turn).apply(v * size) + c, np.array(f)
def tube(path, r, sides=16, caps=True):
    """A pipe along points; r one radius or one for each."""
    p = np.asarray(path, float); r = np.broadcast_to(r, len(p)); d = unit(np.gradient(p, axis=0)); u = unit(np.cross(d[0], V(.3, .1, 1) if abs(d[0][2]) < .9 else V(1, 0, 0))); v = []; a = np.arange(sides) * 2 * np.pi / sides
    for q, e, k in zip(p, d, r): u = unit(u - e * (u @ e)); w = np.cross(e, u); v.append(q + (np.cos(a)[:, None] * u + np.sin(a)[:, None] * w) * k)
    v = np.concatenate(v); f = []; n = len(p)
    for i in range(n - 1):
        for j in range(sides): A, C = i * sides + j, i * sides + (j + 1) % sides; f += [(A, C, C + sides), (A, C + sides, A + sides)]
    if caps: v = np.concatenate([v, p[[0, -1]]]); m = n * sides; f += [(m, (j + 1) % sides, j) for j in range(sides)] + [(m + 1, m - sides + j, m - sides + (j + 1) % sides) for j in range(sides)]
    return v, np.array(f)
def block(c, size, turn=(0, 0, 0), bevel=.004, seg=3, taper=1., bend=0.):
    """A box with rounded edges. taper: how wide the top is; bend: curved round something behind it."""
    b = bmesh.new(); bmesh.ops.create_cube(b, size=1.); bmesh.ops.scale(b, vec=size, verts=b.verts)
    for q in b.verts: q.co.x *= taper if q.co.y > 0 else 1
    if bend: bmesh.ops.subdivide_edges(b, edges=[e for e in b.edges if abs(e.verts[0].co.x - e.verts[1].co.x) > 1e-5], cuts=8)
    if bevel: bmesh.ops.bevel(b, geom=[e for e in b.edges if e.calc_face_angle(0) > .5], offset=min(bevel, min(size) * .45), segments=seg, affect='EDGES', profile=.5)
    bmesh.ops.triangulate(b, faces=b.faces[:]); b.verts.index_update(); v = np.array([q.co[:] for q in b.verts]); f = np.array([[q.index for q in t.verts] for t in b.faces]); b.free()
    if bend: v[:, 2] += bend * (v[:, 0] / size[0] * 2) ** 2
    return Rotation.from_euler('xyz', turn).apply(v) + c, f
def flip(p): v, f = p; return v * V(-1, 1, 1), f[:, ::-1]

# --- who is under the clothes ----------------------------------------------------------------------------------------------
_b = weld(*hero['body']); BODY = (even(_b[1], _b[0], 4), _b[1], _b[2]); _h = weld(*hero['helmet']); SKULL = (even(_h[1], _h[0], 8), _h[1])
_near = cKDTree(BODY[0])
def along(p):
    """How far down which arm, and how far from its middle: side (-1, 1), metres from the shoulder, metres off."""
    m = np.where(p[:, 0] < 0, -1., 1.); q = p * np.stack([m, np.ones_like(m), np.ones_like(m)], 1) - at['arm_r']; s = q @ ARM; return m, s, np.linalg.norm(q - s[:, None] * ARM, axis=1)
def bind(p):
    """Bones for a point: the hero's, with a forearm and a head he does not have."""
    _, i = _near.query(p, k=4); W = BODY[2][i].mean(1); m, s, off = along(p); y = p[:, 1]
    arm = W[:, [B['arm_l'], B['arm_r']]].sum(1); fore = ease(UPPER - .035, UPPER + .035, s) * ((arm > .5) | (s > UPPER - .02) & (off < .14)) * (y < 1.45)
    for k, n in ((-1, '_l'), (1, '_r')): f = fore * (m == k); W = W * (1 - f[:, None]); W[:, B['fore' + n]] += f
    h = ease(1.505, 1.585, y) * (abs(p[:, 0]) < .2); W = W * (1 - h[:, None]); W[:, B['head']] += h
    return W / W.sum(1, keepdims=True)

def person(bulk=0., belly=0., arms=0., legs=0., size=.0062):
    """One closed skin: the hero's body with this much more on it, forearms, and a face with a nose, a brow and a chin."""
    v, f, W = BODY; n = even(f, normals(v, f), 3); arm = W[:, [B['arm_l'], B['arm_r']]].sum(1); leg = W[:, [B[k + s] for k in ('thigh', 'shin') for s in ('_l', '_r')]].sum(1); y = v[:, 1]
    v = v + n * (bulk * (1 - arm) * (1 - leg) * ease(1.52, 1.44, y) + belly * np.exp(-((y - 1.06) / .10) ** 2) * (1 - arm) + arms * arm + legs * leg * ease(.10, .30, y))[:, None]; parts = [(v, f), SKULL]
    parts += [egg((0, 1.638, -.156), (.012, .026, .018), (.25, 0, 0)), egg((0, 1.684, -.128), (.060, .013, .026)), egg((0, 1.562, -.118), (.034, .024, .030)), egg((0, 1.50, -.010), (.060 + bulk * .5, .085, .060 + bulk * .5))]
    for m in (-1, 1):
        S = V(m, 1, 1); a = at['arm_r'] * S; e = a + ARM * S * UPPER; w = e + ARM * S * FORE; t = np.linspace(0, 1, 9); r = (.0445 + arms) + (.0285 + arms * .4 - .0445 - arms) * t + (.008 + arms * .3) * np.sin(np.clip(t * 1.6, 0, 1) * np.pi)
        parts += [tube(e + (w - e) * t[:, None], r), egg(e, (.046 + arms,) * 3), egg((m * .083, 1.652, -.042), (.009, .029, .017), (0, 0, m * -.15))]
    v, f = voxel(parts, size, 4); return v, f

class Cloth:
    """Something soft. v: how it hangs; rest: where that bit of cloth was cut for, which is what the pattern on it goes by."""
    def __init__(k, v, f, rest, W): k.v, k.f, k.rest, k.W = v, f, rest, W

def whole(f, n):
    """Without the crumbs a cut leaves at its corners: every triangle shares a side with a big piece."""
    e = np.sort(np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]), 1); key = e[:, 0] * n + e[:, 1]; own = np.tile(np.arange(len(f)), 3); o = np.argsort(key, kind='stable'); same = key[o][1:] == key[o][:-1]; a, b = own[o][1:][same], own[o][:-1][same]
    _, c = connected_components(csr_matrix((np.ones(len(a)), (a, b)), (len(f), len(f))), False); many = np.bincount(c); return f[many[c] > .04 * len(f)]
def rim(f):
    e = np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]); n = f.max() + 1; have = np.sort(e[:, 0] * n + e[:, 1]); q = e[:, 1] * n + e[:, 0]; i = np.minimum(np.searchsorted(have, q), len(have) - 1); return e[have[i] != q]
def trim(v, f, times):
    """A cut edge without teeth: every point on it moves between its neighbours along it."""
    e = rim(f)
    if not len(e): return v
    e = np.concatenate([e, e[:, ::-1]]); m = csr_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), (len(v), len(v))); c = np.asarray(m.sum(1)).ravel(); on = c > 0; m = diags(1 / np.maximum(c, 1)) @ m
    for _ in range(times): v = np.where(on[:, None], .5 * v + .5 * (m @ v), v)
    return v
def region(v, f, keep):
    """The part of a skin where keep is above zero, its edge moved onto the line."""
    v = v.copy(); s = keep(v).astype(float); e = edges(f); e = e[s[e[:, 0]] * s[e[:, 1]] < 0]; t = s[e[:, 0]] / (s[e[:, 0]] - s[e[:, 1]]); own = np.where(t < .5, e[:, 0], e[:, 1])
    v[own] = v[e[:, 0]] + (v[e[:, 1]] - v[e[:, 0]]) * t[:, None]; s[own] = 0; g = f[(s[f] >= 0).all(1) & (s[f].max(1) > 0)]; g = whole(g, len(v)); v = trim(v, g, 14); use, g = np.unique(g, return_inverse=True); return v, use, g.reshape(-1, 3)

def kept(make, *what):
    """Cloth takes its time: what has fallen once is kept in the temp folder until something about it changes."""
    h = hashlib.md5(); [h.update(np.round(np.asarray(q, float), 6).tobytes()) for q in what]; d = os.path.join(tempfile.gettempdir(), 'duskline-cloth'); os.makedirs(d, exist_ok=True); q = os.path.join(d, h.hexdigest() + '.npy')
    if os.path.exists(q): return np.load(q)
    p = make(); np.save(q, p); return p
def fall(p, g, hold, over, frames, mass, stiff, grow, r):
    wall = put(*fewer(*over, 26000), 'wall'); wall.modifiers.new('c', 'COLLISION'); wall.collision.thickness_outer = .003; wall.collision.cloth_friction = 12
    ob = put(p + r.normal(size=p.shape) * .0012 * (1 - hold[:, None]), g, 'cloth'); q = ob.vertex_groups.new(name='pin'); [q.add([int(i)], float(x), 'REPLACE') for i, x in enumerate(hold) if x > 0]
    m = ob.modifiers.new('cloth', 'CLOTH'); s = m.settings; s.quality = 6; s.mass = mass; s.tension_stiffness = s.compression_stiffness = 18 * stiff; s.shear_stiffness = 6 * stiff; s.bending_stiffness = .35 * stiff; s.tension_damping = s.compression_damping = 12; s.shear_damping = 8; s.air_damping = 2
    s.vertex_group_mass = 'pin'; s.pin_stiffness = 1; s.shrink_min = -grow; m.collision_settings.distance_min = .003; m.collision_settings.collision_quality = 2; m.point_cache.frame_start = 1; m.point_cache.frame_end = frames
    sc = bpy.context.scene; sc.gravity = (0, -9.8, 0); sc.frame_start = 1; sc.frame_end = frames
    for k in range(1, frames + 1): sc.frame_set(k)
    p, _ = get(ob); drop(ob, wall); return p

def sew(body, keep, out, pin, grow=.07, frames=26, stiff=1., smooth=2, over=None, seed=1, weight=1.):
    """Cut a garment from the skin and let it fall. out: how loose, a number or a function; pin(p): 0..1, where it is held; grow: how much too big it is cut; over: what it may not go through."""
    v, f = body; n = even(f, normals(v, f), 5); w, use, g = region(v, f, keep); far = np.broadcast_to(out(v) if callable(out) else out, len(v)); r = np.random.default_rng(seed); p = (w + n * far[:, None])[use]; hold = np.clip(pin(w[use]), 0, 1)
    if frames: p = kept(lambda: fall(p, g, hold, over if over else (v, f), frames, .25 * weight, stiff, grow, r), p, g, hold, (over or (v, f))[0], frames, weight, stiff, grow)
    return Cloth(trim(even(g, p, smooth), g, 6), g, w[use], bind(w[use]))

for _o in list(bpy.data.objects): bpy.data.objects.remove(_o)                             # Blender starts with a cube, a lamp and a camera

# --- hands -----------------------------------------------------------------------------------------------------------------
SQUEEZE = (.02, 1.22, 1.70, 1.05, 0, 1.30, 1.74, 1.08, -.02, 1.34, 1.76, 1.08, -.06, 1.34, 1.72, 1.05, .52, .14, -.66, .39, 1.00)          # HandView's own closed fist
def fist(side, size=1.):
    """The hero's glove, closed. Returns points, faces, bone weights, and where each point sits on the open hand."""
    hb, m = read(os.path.join(MODELS, 'glove_%s.bytes' % ('right' if side > 0 else 'left'))); v, f, j, w = m['glove_mesh']; ix = {n: i for i, (n, *_) in enumerate(hb)}; turn = {}
    for a, n in enumerate(('index', 'middle', 'ring', 'pinky', 'thumb')):
        o, th = a * 4, a == 4
        for k in range(3):
            flex = (SQUEEZE[o] if k == 0 else SQUEEZE[o + 2 + k]) if th else SQUEEZE[o + 1 + k]
            for half, part in (('', 1.), ('h', .5)):
                q = Rotation.from_rotvec((flex * part, 0, 0))
                if k == 0:
                    q = Rotation.from_rotvec((0, 0, (SQUEEZE[o + 1] if th else SQUEEZE[o]) * side * part)) * q
                    if th: q = q * Rotation.from_rotvec((0, SQUEEZE[o + 2] * side * part, 0))
                turn[ix['%s_%d%s' % (n, k + 1, half)]] = q
    rest, pose = [], []
    for i, (n, up, a, q) in enumerate(hb):
        l = np.eye(4); l[:3, :3] = Rotation.from_quat(q).as_matrix(); l[:3, 3] = a; p = l.copy()
        if i in turn: p[:3, :3] = l[:3, :3] @ turn[i].as_matrix()
        rest.append(l if up < 0 else rest[up] @ l); pose.append(p if up < 0 else pose[up] @ p)
    skin = np.array([p @ np.linalg.inv(r) for p, r in zip(pose, rest)]); h = np.concatenate([v, np.ones((len(v), 1))], 1); x = sum(w[:, k, None] * np.einsum('nij,nj->ni', skin[j[:, k]], h)[:, :3] for k in range(4)); key = np.round(v, 5)
    _, first, back = np.unique(key, axis=0, return_index=True, return_inverse=True); g = back.reshape(-1)[f]; g = g[(g[:, 0] != g[:, 1]) & (g[:, 1] != g[:, 2]) & (g[:, 2] != g[:, 0])]; x, rst = even(g, x[first], 1), v[first]
    s = '_r' if side > 0 else '_l'; d = ARM * V(side, 1, 1); y = -d; z = V(0, 0, 1); M = np.stack([np.cross(y, z), y, z], 1); wrist = V(.0362 * side, .052, .0095)
    p = (x - wrist) * size @ M.T + REST['fore' + s] + d * FORE; W = np.zeros((len(p), len(BONES))); W[:, B['fore' + s]] = 1; return p, g, W, rst * V(side, 1, 1) + V(0, 1, 0)

# --- things that lie on a surface -------------------------------------------------------------------------------------------
class Skin:
    """Something to lay things on: a body, or a body with its clothes on."""
    def __init__(k, *parts): k.v = np.concatenate([p[0] for p in parts]); b = np.cumsum([0] + [len(p[0]) for p in parts]); k.f = np.concatenate([p[1] + q for p, q in zip(parts, b)]); k.t = BVHTree.FromPolygons(k.v.tolist(), k.f.tolist())
    def hit(k, at, way, far=.45):
        """From outside along way (which points outwards) back to the surface through at."""
        o = np.asarray(at, float) + unit(np.asarray(way, float)) * far; h, n, _, _ = k.t.ray_cast(Vector(o), Vector(-unit(np.asarray(way, float))), far * 1.6)
        return (np.array(h), np.array(n)) if h is not None else (np.asarray(at, float), unit(np.asarray(way, float)))
    def block(k, at, way, size, lift=0., spin=0., **more):
        """A box with its back to the surface."""
        p, n = k.hit(at, way); n = unit(n * .5 + unit(np.asarray(way, float))); z = -n; x = unit(np.cross(V(0, 1, 0), z)); y = np.cross(z, x); M = np.stack([x, y, z], 1) @ Rotation.from_euler('z', spin).as_matrix(); v, f = block((0, 0, -size[2] / 2 - lift), size, **more); return v @ M.T + p, f
    def band(k, c, axis, wide, thick=.004, lift=.001, start=0., end=2 * np.pi, n=22, far=.4, tight=3, up=None):
        """Something flat round a limb, a waist or a head. c: a point on the axis; up: (angle) -> how far along the axis it runs there."""
        c, a = np.asarray(c, float), unit(np.asarray(axis, float)); u = unit(np.cross(a, V(0, 0, 1) if abs(a[2]) < .9 else V(1, 0, 0))); w = np.cross(a, u); closed = end - start > 6.2; q = np.linspace(start, end, n, endpoint=not closed); r = []
        way = np.cos(q)[:, None] * w + np.sin(q)[:, None] * u; o = c + (np.array([up(t) for t in q])[:, None] * a if up else 0 * way)
        for oo, d in zip(o, way): r.append((k.hit(oo, d, far)[0] - oo) @ d)
        r = np.array(r)
        for _ in range(tight): m = np.r_[r[-1:], r, r[:1]] if closed else np.r_[r[:1], r, r[-1:]]; r = np.maximum(r, .5 * (m[:-2] + m[2:]) - .0005)                  # pulled straight over the hollows
        return ribbon(o + way * (r + lift + thick / 2)[:, None], way, wide, thick, closed)
def ribbon(p, n, wide, thick, closed=False):
    """A flat strap along points; n: which way its face looks. Light as it is: six corners round."""
    p, n = np.asarray(p, float), unit(np.asarray(n, float)); d = unit(np.roll(p, -1, 0) - np.roll(p, 1, 0)) if closed else unit(np.gradient(p, axis=0)); s = unit(np.cross(d, n)); w = np.broadcast_to(wide, len(p))[:, None] / 2; t = thick / 2; b = np.minimum(w * .12, thick)
    ring = [p + s * (w - b) + n * t, p - s * (w - b) + n * t, p - s * w, p - s * (w - b) - n * t, p + s * (w - b) - n * t, p + s * w]; k = 6; v = np.stack(ring, 1).reshape(-1, 3); m = len(p); f = []
    for i in range(m if closed else m - 1):
        for j in range(k): A, C, D, E_ = i * k + j, i * k + (j + 1) % k, (i + 1) % m * k + (j + 1) % k, (i + 1) % m * k + j; f += [(A, D, C), (A, E_, D)]
    if not closed: f += [(0, j, j + 1) for j in range(1, k - 1)] + [((m - 1) * k, (m - 1) * k + j + 1, (m - 1) * k + j) for j in range(1, k - 1)]
    f = np.array(f); a = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]]); c = v[f].mean(1); near = cKDTree(p).query(c)[1]; return v, (f if ((c - p[near]) * a).sum() > 0 else f[:, ::-1])
def shell(body, keep, out, smooth=6):
    """A stiff piece the shape of what is under it, this far out: a vest, a helmet."""
    v, f = body; v0 = even(f, v, smooth); n = even(f, normals(v0, f), 5); w, use, g = region(v0, f, keep); far = out(v0) if callable(out) else np.full(len(v0), float(out)); p = (w + n * far[:, None])[use]; return Cloth(trim(p, g, 8), g, p, bind(w[use]))
def turned(p, a, r, sides):
    """Turned on a lathe: points p along a, each with its radius."""
    u = unit(np.cross(a, V(.3, .1, 1) if abs(a[2]) < .9 else V(1, 0, 0))); w = np.cross(a, u); t = np.arange(sides) * 2 * np.pi / sides; ring = np.cos(t)[:, None] * u + np.sin(t)[:, None] * w; v = np.concatenate([q + ring * max(k, 1e-4) for q, k in zip(p, r)]); f = []
    for i in range(len(p) - 1):
        for j in range(sides): A, C = i * sides + j, i * sides + (j + 1) % sides; f += [(A, C, C + sides), (A, C + sides, A + sides)]
    return v, np.array(f)

FOOT = {}
for _s, _m in (('_l', -1), ('_r', 1)): _q = BODY[0][(BODY[0][:, 1] < .06) & (BODY[0][:, 0] * _m > 0)]; FOOT[_s] = (_q[:, 0].mean(), _q[:, 2].min(), _q[:, 2].max())
def shoe(side, high=.24, fat=1., sole=.028, toe=1.):
    """Upper, sole and laces of one shoe."""
    s = '_r' if side > 0 else '_l'; cx, z0, z1 = FOOT[s]; an = REST['foot' + s]; L = z1 - z0; z0 -= .012 * fat; z1 += .008 * fat; kn = REST['shin' + s]; up = lambda y: an + (kn - an) * ((y - an[1]) / (kn[1] - an[1])); b = sole * .6
    parts = [tube([up(y) for y in np.linspace(.075, high, 8)], (.052 + .012 * np.linspace(0, 1, 8) ** 2) * fat), egg((cx, b + .040, z1 - .052), (.040 * fat, .055, .050)), egg((cx, b + .036, (z0 + z1) / 2 - .01), (.046 * fat, .058, L * .30)), egg((cx + side * .004, b + .026, z0 + .072), (.050 * fat, .044 * toe, .074), power=.9), egg((an[0], .085, an[2] - .035), (.043 * fat, .055, .075), (.45, 0, 0))]
    v, f = voxel(parts, .0062, 4); v[:, 1] = np.maximum(v[:, 1], sole * .75); t = np.linspace(0, 2 * np.pi, 44, endpoint=False); c, q = np.cos(t), np.sin(t); w = (.043 + .010 * np.clip(-q, 0, 1) ** .5 * (q < 0) - .004 * np.exp(-((q - .15) / .3) ** 2)) * fat * 1.06; line = np.stack([cx + side * .003 * (q < 0) + np.sign(c) * abs(c) ** .75 * w, t * 0, (z0 + z1) / 2 + np.sign(q) * abs(q) ** .85 * (z1 - z0 + .012) / 2], 1)
    mid = V(cx, 0, (z0 + z1) / 2); rows = [(0., .93), (.004, 1.), (sole * .55, 1.0), (sole, .985), (sole + .006, .93)]; S = np.concatenate([(line - mid) * V(k, 1, k) + mid + V(0, y, 0) for y, k in rows] + [[mid], [mid + V(0, sole + .006, 0)]]); n = len(t); g = []
    for i in range(len(rows) - 1):
        for j in range(n): A, C = i * n + j, i * n + (j + 1) % n; g += [(A, A + n, C + n), (A, C + n, C)]
    e = len(rows) * n; g += [(e, j, (j + 1) % n) for j in range(n)] + [(e + 1, e - n + (j + 1) % n, e - n + j) for j in range(n)]; g = np.array(g); a = np.cross(S[g[:, 1]] - S[g[:, 0]], S[g[:, 2]] - S[g[:, 0]])
    if ((S[g].mean(1) - mid - V(0, sole / 2, 0)) * a).sum() < 0: g = g[:, ::-1]
    on = Skin((v, f)); lace = []
    for i in range(5):
        y = .070 + i * (min(high, .20) - .075) / 5; zc = an[2] - .02; w = .023; p = []
        for x in np.linspace(-w, w, 9): way = unit(V(0, .75 - .13 * i, -1)); h, m = on.hit((an[0] * .6 + cx * .4 + x, y, zc - .02 + .01 * i), way, .2); p.append(h + m * .002)
        lace.append(tube(even_line(p), .0030, 6))
    W = lambda p: np.eye(len(BONES))[[B['foot' + s]] * len(p)] * (1 - ease(.12, .20, p[:, 1]))[:, None] + np.eye(len(BONES))[[B['shin' + s]] * len(p)] * ease(.12, .20, p[:, 1])[:, None]
    return (v, f), (S, g), lace, W
def even_line(p): p = np.array(p); return np.r_[p[:1], (p[:-2] + 2 * p[1:-1] + p[2:]) / 4, p[-1:]]
