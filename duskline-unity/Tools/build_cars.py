"""Models the traffic: sedan, estate, cab, truck and bus, each in four levels of detail. Writes Resources/Models/cars.bytes.
python build_cars.py [name ...]     needs numpy, scikit-image and Blender's bpy (pip install scikit-image bpy)
Bodies are signed distance fields, so every edge gets a proper radius and every normal is exact; windows, lamps and
panel gaps are then cut into the thinned-out mesh. A level only drops what the next one is too far away to show:
lamps, glass and grille keep their colours and their share of the surface, so a car does not change as it changes level.
 Game axes: x across, y up, the car drives towards -z."""
import os, struct, sys
import numpy as np
PATH = list(sys.path)          # bpy adds folders of its own, and on Windows the helpers below would find the wrong bpy in them
import bpy, bmesh
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from skimage.measure import marching_cubes
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../Assets/Duskline/Resources/Models/cars.bytes')

# Colour and finish. Alpha: 1 paint (times the car's own colour), 0.75 as it is, 0.5 glass or polished, 0.25 lamp.
PAINT, BLACK, TRIM, RUBBER = (1, 1, 1, 1), (.020, .019, .024, .75), (.055, .052, .062, .75), (.030, .028, .034, .75)
GLASS, ALLOY, CHROME, LENS = (.030, .036, .050, .5), (.40, .40, .44, .5), (.55, .55, .60, .5), (.30, .32, .36, .5)
HEAD, TAIL, AMBER, PLATE = (1., .88, .66, .25), (.95, .045, .035, .25), (.95, .42, .05, .25), (.66, .63, .56, .75)
GREY, PALE, WINE = (.36, .35, .37, .75), (.60, .58, .56, .75), (.16, .012, .014, .5)

step = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
curve = lambda x, xs, ys: np.interp(x, xs, ys)
def smooth(x, xs, ys):
    """Through the points without corners."""
    from scipy.interpolate import PchipInterpolator
    return PchipInterpolator(xs, ys, extrapolate=True)(np.clip(x, xs[0], xs[-1]))
def smax(a, b, k): h = np.clip(.5 + .5 * (a - b) / k, 0, 1); return b + (a - b) * h + k * h * (1 - h)
def smin(a, b, k): return -smax(-a, -b, k)


class Body:
    """A mesh being cut up. side, front, top: the plane a polygon is drawn in."""
    AX = {'side': (2, 1, 0), 'front': (0, 1, 2), 'top': (0, 2, 1)}
    def __init__(s, field, lo, hi, tris, cell=.022):
        # One half is modelled, thinned out, put back onto the exact surface and mirrored.
        g = [np.arange(a, b + cell, cell, 'f4') for a, b in zip((0, *lo[1:]), hi)]; X, Y, Z = np.meshgrid(*g, indexing='ij'); f = field(X, Y, Z)
        gx, gy, gz = np.gradient(f, cell); f = f / np.maximum(np.sqrt(gx * gx + gy * gy + gz * gz), .2)
        v, t, _, _ = marching_cubes(f, 0, spacing=(cell,) * 3); v += np.array((0, *lo[1:]), 'f4'); me = bpy.data.meshes.new('b'); me.from_pydata(v.tolist(), [], t[:, ::-1].tolist()); ob = bpy.data.objects.new('b', me); bpy.context.collection.objects.link(ob)
        m = ob.modifiers.new('d', 'DECIMATE'); m.ratio = tris / 2 / len(t); me = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
        v = np.array([q.co[:] for q in me.vertices], 'f8'); t = np.array([q.vertices[:] for q in me.polygons]); mid = v[:, 0] < cell * .3; e = 2e-3
        for _ in range(4):
            d = field(*v.T); G = np.stack([(field(*(v + e * np.eye(3)[k]).T) - field(*(v - e * np.eye(3)[k]).T)) / (2 * e) for k in range(3)], -1); G[mid, 0] = 0
            v -= G * np.clip(d / np.maximum((G * G).sum(-1), .3), -.02, .02)[:, None]; v[mid, 0] = 0; v[:, 0] = np.maximum(v[:, 0], 0)
        n = len(v); w = v * (-1, 1, 1); back = np.where(mid, np.arange(n), np.arange(n) + n); me = bpy.data.meshes.new('c'); me.from_pydata(np.concatenate([v, w]).tolist(), [], t.tolist() + back[t[:, ::-1]].tolist())
        s.bm = bmesh.new(); s.bm.from_mesh(me); s.field = field; s.kind = s.bm.faces.layers.int.new('kind'); s.kinds = [PAINT]; bmesh.ops.delete(s.bm, geom=[q for q in s.bm.verts if not q.link_faces], context='VERTS')
        s.bm.normal_update(); c = sum((q.calc_center_median().dot(q.normal) * q.calc_area() for q in s.bm.faces))
        if c < 0: bmesh.ops.reverse_faces(s.bm, faces=s.bm.faces[:]); s.bm.normal_update()
    def mark(s, plane, poly, col, where=None, face=.25, both=False):
        """Cut a convex polygon out and give it another finish. where(p, n) narrows down which faces may be touched."""
        for sx in ((1, -1) if both and plane != 'side' else (1,)): s._mark(plane, [(sx * a, b) for a, b in poly], col, where, face)
    def _mark(s, plane, poly, col, where, face):
        a, b, c = s.AX[plane]; P = np.array(poly, 'f8'); area = np.sum(P[:, 0] * np.roll(P[:, 1], -1) - np.roll(P[:, 0], -1) * P[:, 1]); P = P[::-1] if area < 0 else P
        def ok(q):
            n = q.normal; p = q.calc_center_median()
            return abs(n[c]) > face and (where is None or where(p, n))
        lo, hi = P.min(0) - 1e-4, P.max(0) + 1e-4
        def near(q):
            u = [v.co[a] for v in q.verts]; w = [v.co[b] for v in q.verts]
            return max(u) > lo[0] and min(u) < hi[0] and max(w) > lo[1] and min(w) < hi[1]
        for k in range(len(P)):
            p, d = P[k], P[(k + 1) % len(P)] - P[k]; co, no = Vector((0, 0, 0)), Vector((0, 0, 0)); co[a], co[b] = p; no[a], no[b] = d[1], -d[0]; no.normalize()      # outwards
            live = [q for q in s.bm.faces if near(q) and ok(q) and not s._out(q, P, a, b)]
            if live: bmesh.ops.bisect_plane(s.bm, geom=live + list({e for q in live for e in q.edges}) + list({v for q in live for v in q.verts}), plane_co=co, plane_no=no, dist=2e-4)
        s.bm.normal_update(); s.kinds.append(col); i = len(s.kinds) - 1
        for q in s.bm.faces:
            m = q.calc_center_median(); u = np.array([m[a], m[b]]); e = np.roll(P, -1, 0) - P; r = u - P
            if (e[:, 0] * r[:, 1] - e[:, 1] * r[:, 0] >= -1e-7).all() and ok(q): q[s.kind] = i
    @staticmethod
    def _out(q, P, a, b):
        """Wholly outside one edge of the polygon?"""
        V = np.array([(v.co[a], v.co[b]) for v in q.verts]); e = np.roll(P, -1, 0) - P
        r = V[None] - P[:, None]; return bool(((e[:, None, 0] * r[..., 1] - e[:, None, 1] * r[..., 0]) < 1e-6).all(1).any())
    def well(s, z, y, r, n):
        """Everything in reach of a wheel is black, up to a clean circle."""
        a = np.arange(n) * 2 * np.pi / n + .1; s.mark('side', [(z + r * np.cos(q), y + r * np.sin(q)) for q in a], BLACK, None, -1.)
    def line(s, plane, pts, wide, col=BLACK, where=None, both=False):
        """A panel gap along a polyline."""
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
            d = np.array([x1 - x0, y1 - y0]); d /= np.hypot(*d); n = np.array([-d[1], d[0]]) * wide / 2; a, b = np.array([x0, y0]) - d * wide / 2, np.array([x1, y1]) + d * wide / 2
            s.mark(plane, [a - n, b - n, b + n, a + n], col, where, both=both)
    def paint(s, col, test):
        s.kinds.append(col)
        for q in s.bm.faces:
            if test(q.calc_center_median(), q.normal): q[s.kind] = len(s.kinds) - 1
    def triangles(s, lod):
        if lod:                                                                                               # cutting leaves slivers: join what is flat enough for how far off it is seen
            for q in s.bm.faces: q.material_index = q[s.kind]
            bmesh.ops.dissolve_limit(s.bm, angle_limit=np.radians((0, 1.5, 6, 9)[lod]), use_dissolve_boundaries=False, verts=s.bm.verts[:], edges=s.bm.edges[:], delimit={'MATERIAL'})
        bmesh.ops.triangulate(s.bm, faces=s.bm.faces[:]); s.bm.normal_update(); out = []
        P = np.array([[v.co[:] for v in q.verts] for q in s.bm.faces], 'f8'); K = [q[s.kind] for q in s.bm.faces]; big = np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1) > 2e-7
        P, K = P[big], np.array(K)[big]; F = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]); F /= np.linalg.norm(F, axis=1, keepdims=True); at = P + (P.mean(1, keepdims=True) - P) * .12; e = 3e-3
        for i in set(K.tolist()):                                                                            # a pane reflects as one sheet: the rounded edge it is cut from must not crease it
            if s.kinds[i] != GLASS: continue
            for g in (-1, 1):
                q = (K == i) & (np.sign(P.mean(1)[:, 0]) == g) if np.abs(F[K == i][:, 0]).mean() > .6 else (K == i) if g > 0 else np.zeros(len(K), bool)
                if q.any(): c = (P[q].min((0, 1)) + P[q].max((0, 1))) / 2; at[q] = c + (P[q] - c) * .72
        N = np.stack([s.field(*(at + e * np.eye(3)[k]).reshape(-1, 3).T) - s.field(*(at - e * np.eye(3)[k]).reshape(-1, 3).T) for k in range(3)], -1).reshape(-1, 3, 3); N /= np.maximum(np.linalg.norm(N, axis=-1, keepdims=True), 1e-9)
        bad = (N * F[:, None]).sum(-1) < .55; N[bad] = np.repeat(F[:, None], 3, 1)[bad]                      # exact normals, but never across a hard edge
        return P, N, np.array([s.kinds[k] for k in K], 'f8')


class Kit:
    """Everything else: boxes, lathed parts, bars. Collects triangles."""
    def __init__(s): s.P, s.N, s.C = [], [], []
    def add(s, P, N, C): s.P.append(np.asarray(P, 'f8')); s.N.append(np.asarray(N, 'f8')); s.C.append(np.broadcast_to(np.asarray(C, 'f8'), (len(P), 4)))
    def quad(s, a, b, c, d, n, col):
        a, b, c, d = (np.array(q, 'f8') for q in (a, b, c, d)); n = np.array(n, 'f8'); n = n / np.linalg.norm(n); T = [(a, b, c), (a, c, d)]
        T = [t if np.dot(np.cross(t[1] - t[0], t[2] - t[0]), n) > 0 else t[::-1] for t in T]; s.add(T, np.broadcast_to(n, (2, 3, 3)), col)
    def box(s, lo, hi, col, cut=0., skip=''):
        lo, hi = np.array(lo, 'f8'), np.array(hi, 'f8'); m, h = (lo + hi) / 2, (hi - lo) / 2; cut = min(cut, h.min() * .9)
        if cut > 0:
            for g in np.ndindex(2, 2, 2):                                             # the eight corners
                e = np.array(g) * 2 - 1; T = [m + e * (h - cut * (1 - np.eye(3)[q])) for q in range(3)]; T = T if np.dot(np.cross(T[1] - T[0], T[2] - T[0]), e) > 0 else T[::-1]; s.add([T], [[e / 3 ** .5] * 3], col)
        for k in range(3):
            u, w = (k + 1) % 3, (k + 2) % 3
            for g in (-1, 1):
                if '-+'[g > 0] + 'xyz'[k] in skip: continue
                def P(a, b): p = np.zeros(3); p[k] = g * h[k]; p[u] = a * (h[u] - cut); p[w] = b * (h[w] - cut); return m + p
                s.quad(P(-1, -1), P(1, -1), P(1, 1), P(-1, 1), np.eye(3)[k] * g, col)
            if cut <= 0: continue
            for g in (-1, 1):
                for t in (-1, 1):
                    def P(a, first): p = np.zeros(3); p[k] = a * (h[k] - cut); p[u] = g * (h[u] if first else h[u] - cut); p[w] = t * (h[w] - cut if first else h[w]); return m + p
                    n = np.zeros(3); n[u], n[w] = g, t; s.quad(P(-1, 1), P(1, 1), P(1, 0), P(-1, 0), n, col)
        return s
    def lathe(s, mid, prof, col, seg, side):
        """Turned round the x axis. prof: (out from the middle, radius); cols may differ per step."""
        a = np.arange(seg + 1) * 2 * np.pi / seg; c, z = np.cos(a), np.sin(a); prof = np.array(prof, 'f8')
        for k in range(len(prof) - 1):
            (x0, r0), (x1, r1) = prof[k], prof[k + 1]; n = np.array([r1 - r0, -(x1 - x0)]); n = n / max(np.hypot(*n), 1e-9); co = col[k] if isinstance(col, list) else col
            R = lambda x, r, i: np.array([mid[0] + side * x, mid[1] + r * c[i], mid[2] + r * z[i]]); M = lambda i: np.array([side * -n[0], -n[1] * c[i], -n[1] * z[i]])
            for i in range(seg):
                p = [R(x0, r0, i), R(x1, r1, i), R(x1, r1, i + 1), R(x0, r0, i + 1)]; q = [M(i), M(i), M(i + 1), M(i + 1)]
                for t in ((0, 1, 2), (0, 2, 3)):
                    A = [p[j] for j in t]; B = [q[j] for j in t]; f = np.cross(A[1] - A[0], A[2] - A[0])
                    if np.linalg.norm(f) < 1e-9: continue
                    if np.dot(f, B[0] + B[1] + B[2]) < 0: A, B = A[::-1], B[::-1]
                    s.add([A], [B], co)
        return s
    def wheel(s, x, z, r, w, lod, style=0):
        side = np.sign(x); m = np.array([x, r, z]); seg = (22, 14, 10, 7)[lod]; rim = r * .69
        if lod > 1: s.lathe(m, [(-w, r), (0, r), (0, rim), (0, 0)], [RUBBER, RUBBER, (.20, .20, .22, .5)], seg, side); return      # spokes and the dark between them, averaged
        # Tyre with a rounded shoulder, then a dished rim.
        tyre = [(-w, r * .93), (-w * .90, r), (-w * .12, r), (-.012, r * .975), (.004, r * .90), (.004, r * .80), (-.004, rim + .006)]
        if lod == 1: s.lathe(m, [(-w, r), (-.02, r), (0, r * .92), (0, rim), (-.05, rim * .9), (-.055, 0)], [RUBBER, RUBBER, RUBBER, ALLOY, (.030, .030, .034, .75)], seg, side)
        else: s._rim(m, tyre, rim, seg, side)
        n = 5 if style == 0 else 8
        for k in range(n):
            for pair in ((-.13, .13) if style == 0 else (0,)):
                a = 2 * np.pi * k / n; d = lambda t, rr, xx: m + np.array([side * xx, rr * np.cos(t), rr * np.sin(t)]); b = a + pair * 1.5; wd0, wd1 = (.17, .085) if style == 0 else (.24, .11)
                p = [d(a + pair - wd0, rim * .22, .004), d(a + pair + wd0, rim * .22, .004), d(b + wd1, rim * .95, -.002), d(b - wd1, rim * .95, -.002)]; s.quad(*p, (side, 0, 0), ALLOY)
                if lod: continue
                for e, f, g in ((p[1], p[2], 1), (p[0], p[3], -1)): t = np.array([0, -np.sin(a), np.cos(a)]) * g; s.quad(e, f, f - np.array([side * .035, 0, 0]), e - np.array([side * .035, 0, 0]), t, (.20, .20, .22, .5))
        s.lathe(m, [(-.02, rim * .26), (.006, rim * .24), (.012, rim * .12), (.012, 0)], [ALLOY, ALLOY, TRIM], (10, 6)[lod], side)
    def _rim(s, m, tyre, rim, seg, side):
        s.lathe(m, tyre, RUBBER, seg, side)
        s.lathe(m, [(-.004, rim + .006), (.006, rim), (-.004, rim * .93), (-.075, rim * .88)], [ALLOY, ALLOY, (.16, .16, .18, .5)], seg, side)
        s.lathe(m, [(-.075, rim * .88), (-.080, 0)], (.030, .030, .034, .75), seg, side); s.lathe(m, [(-.070, rim * .62), (-.066, rim * .60), (-.066, .05)], (.24, .23, .25, .5), 12, side)      # well, brake disc


def arches(f, X, Y, Z, zs, r, w, side, low, lip=.016, k=.02):
    """Wheel wells, with a soft flare that follows the flank. side: distance from the flank."""
    for z in zs:
        d = np.hypot(Y - r, Z - z); f = smin(f, np.maximum(np.maximum(np.abs(d - r - .080) - .030, side - lip * step(low, low + .22, Y)), low + .03 - Y), .045)
        f = smax(f, np.minimum(r + .055 - d, 1e9) * 1., k) if k else np.maximum(f, r + .055 - d)
        f = np.where(np.abs(X) < w - .34, np.minimum(f, np.maximum(np.maximum(np.abs(X) - w + .34, d - r - .1), .3 - Y)), f)
    return f


def sedan_field(p):
    """A saloon or an estate, from one set of curves."""
    def f(X, Y, Z):
        ax = np.abs(X); belt = smooth(Z, *p['belt']); crown = smooth(Z, *p['crown']); taper = 1 - p['nose'] * step(1.35, 2.45, -Z) ** 1.5 - p['tail'] * step(1.3, 2.45, Z) ** 1.5
        crease = p['crease'] + .022 * Z; low = p['w'] - .055 * np.clip((crease - Y) / (crease - .22), 0, 1.4) ** 2; high = p['w'] - .012 - .30 * (Y - crease) - .35 * np.clip(Y - crease, 0, 1) ** 2
        W = (np.where(Y < crease, low, high) - .012 * step(.10, .02, np.abs(Y - crease - .11)) * step(1.7, 1.2, np.abs(Z)) + .012 * np.exp(-((np.abs(Z) - 1.45) / .45) ** 2)) * taper
        side = ax - W; top = Y - (belt + crown * (1 - (ax / p['w']) ** 2)); u = ax / p['w']
        front = -(Z - (p['f'] + .20 * u ** 2.4 + .50 * np.clip(Y - p['lip'], 0, 1) ** 1.35 + .35 * np.clip(.36 - Y, 0, 1))); rear = Z - (p['r'] - .15 * u ** 2.6 - p['lean'] * np.clip(Y - p['lip'] - .12, 0, 1) ** 1.3 - .45 * np.clip(.40 - Y, 0, 1))
        body = smax(smax(side, top, .055), smax(front, rear, .05), .075); body = smax(body, p['low'] - Y, .04)
        g = p['cabin']; yb = g['base']; H = g['roof'] - yb; h = (Y - yb) / H
        gw = ax - (g['w'] - g['tumble'] * h - .030 * h * h + .012); roof = Y - (smooth(Z, *g['line']) - .055 * (ax / g['w']) ** 2)
        a, b = g['screen']; c, d = g['back']; s1 = np.hypot(1, (b - a) / H); s2 = np.hypot(1, (c - d) / H)
        scr = -(Z - (a + (b - a) * h + .17 * (ax / g['w']) ** 2.2 - .025 * np.sin(np.pi * np.clip(h, 0, 1)))) / s1; bk = (Z - (c + (d - c) * h - .10 * (ax / g['w']) ** 2.4 + .02 * np.sin(np.pi * np.clip(h, 0, 1)))) / s2
        cab = smax(smax(gw, smax(scr, bk, .03), .06), roof, .07); cab = np.maximum(cab, yb - .06 - Y)
        return arches(smin(body, cab, .030), X, Y, Z, (-1.45, 1.45), p['wheel'], p['w'] - .005, side, p['low'], k=.012)
    return f


SEDAN = dict(w=.905, f=-2.30, r=2.31, lip=.56, lean=.62, low=.205, crease=.70, nose=.085, tail=.075, wheel=.335,
             belt=([-2.35, -2.05, -1.5, -.95, -.2, .8, 1.6, 2.1, 2.35], [.655, .720, .785, .850, .895, .915, .930, .955, .930]), crown=([-2.35, -1.6, -.9, .8, 1.7, 2.35], [.045, .090, .090, .06, .055, .035]),
             cabin=dict(base=.88, roof=1.425, w=.800, tumble=.185, screen=(-1.02, -.20), back=(1.86, 1.02), line=([-.5, -.05, .35, .9, 1.4], [1.360, 1.412, 1.425, 1.395, 1.31])))
WAGON = dict(w=.955, f=-2.36, r=2.37, lip=.66, lean=.22, low=.275, crease=.84, nose=.075, tail=.055, wheel=.375,
             belt=([-2.4, -2.05, -1.5, -.95, -.2, .8, 1.6, 2.4], [.830, .905, .955, .995, 1.025, 1.045, 1.060, 1.070]), crown=([-2.4, -1.6, -.9, .8, 2.4], [.050, .085, .075, .04, .03]),
             cabin=dict(base=1.01, roof=1.715, w=.862, tumble=.170, screen=(-1.12, -.42), back=(2.36, 2.02), line=([-.7, -.25, .3, 1.2, 2.2], [1.645, 1.700, 1.715, 1.705, 1.655])))


def grow(poly, d):
    """The polygon with every edge moved out by d."""
    P = np.array(poly, 'f8'); s = np.sign(np.sum(P[:, 0] * np.roll(P[:, 1], -1) - np.roll(P[:, 0], -1) * P[:, 1])); e = np.roll(P, -1, 0) - P; n = np.stack([e[:, 1], -e[:, 0]], -1) * s; n /= np.linalg.norm(n, axis=1, keepdims=True); m = np.roll(n, 1, 0)
    return P + (n + m) * (d / (1 + (n * m).sum(1)))[:, None]


def saloon(kind, lod):
    est = kind == 'Wagon'; p = WAGON if est else SEDAN; w, r = p['w'], p['wheel']; g = p['cabin']; low = p['low']
    b = Body(sedan_field(p), (-1.06, .1, -2.5), (1.06, g['roof'] + .08, 2.5), (3400, 1400, 420, 150)[lod], (.020, .022, .030, .040)[lod]); k = Kit()
    up = lambda q, n: q.y > g['base'] - .02
    yb, yt = g['base'] + .045, g['roof'] - .095
    # Side windows: the rubber round them first, then the panes, then the posts.
    if est: sides = [[(-.80, yb), (.37, yb + .012), (.37, yt), (-.13, yt - .015), (-.30, yt - .07)], [(.45, yb + .012), (1.30, yb + .02), (1.30, yt - .005), (.45, yt)], [(1.40, yb + .02), (2.02, yb + .055), (1.90, yt - .035), (1.40, yt - .008)]]
    else: sides = [[(-.70, yb), (.36, yb + .012), (.36, yt + .012), (.02, yt - .004), (-.14, yt - .045)], [(.44, yb + .012), (1.42, yb + .030), (1.36, yb + .075), (1.04, yt - .055), (.82, yt - .010), (.44, yt + .011)]]
    if lod < 3: b.mark('side', grow([(sides[0][0][0] - .03, yb), sides[-1][1], sides[-1][2], *sides[-1][3:-1], *( [(1.30, yt - .005)] if est else []), (.40, yt + (.0 if est else .012)), *sides[0][3:]], .020), BLACK, up, .3)
    for q in sides: b.mark('side', q, GLASS, up, .3)
    fx, bx = g['w'] - .115, g['w'] - .13; tx = g['w'] - g['tumble'] - .085
    scr = [(-fx, yb + .010), (fx, yb + .010), (tx, g['roof'] - .080), (-tx, g['roof'] - .080)]; back = [(-bx, yb + (.10 if est else .075)), (bx, yb + (.10 if est else .075)), (tx - .02, g['roof'] - .115), (-tx + .02, g['roof'] - .115)]
    for q, s in ((scr, -1), (back, 1)):
        at = lambda c, n, s=s: up(c, n) and n.z * s > .22 and (c.z < .1 if s < 0 else .5 < c.z and (est or c.z < 1.735))
        if lod < 3: b.mark('front', grow(q, .022), BLACK, at, .22)
        b.mark('front', q, GLASS, at, .22)
    nose, tail = (lambda q, n: q.z < -1.72 and n.z < .2), (lambda q, n: q.z > 1.72 and n.z > -.2)
    y = p['lip']; yl = y + (.115 if est else .075)
    # Face: grille, intake, lamps.
    gr = [(-.36, y - .10), (.36, y - .10), (.44, y + .045), (.40, y + .085), (-.40, y + .085), (-.44, y + .045)] if not est else [(-.42, y - .07), (.42, y - .07), (.48, y + .06), (.44, y + .15), (-.44, y + .15), (-.48, y + .06)]
    if lod < 2: b.mark('front', grow(gr, .016), CHROME, nose)
    b.mark('front', gr, BLACK, nose)
    if lod < 3: b.mark('front', [(-.58, .235 + (low - .2)), (.58, .235 + (low - .2)), (.64, .345 + (low - .2)), (-.64, .345 + (low - .2))], BLACK, nose)
    if lod < 2:
        for t in np.linspace(gr[0][1] + .030, gr[3][1] - .030, 5 if est else 4): b.mark('front', [(-.40, t - .005), (.40, t - .005), (.40, t + .005), (-.40, t + .005)], (.20, .20, .22, .5), nose)
        b.mark('front', [(.68, .33 + (low - .2)), (.80, .35 + (low - .2)), (.82, .47 + (low - .2)), (.72, .45 + (low - .2))], BLACK, nose, both=True)
    lamp = [(.485, yl - .035), (.52, yl - .055), (.80, yl - .030), (.93, yl + .035), (.93, yl + .070), (.72, yl + .055), (.50, yl + .012)]
    if lod < 2: b.mark('front', grow(lamp, .012), BLACK, nose, .05, both=True); b.mark('front', lamp, LENS, nose, .05, both=True); b.mark('front', [(.52, yl - .030), (.66, yl - .018), (.66, yl + .018), (.52, yl + .002)], HEAD, nose, .05, both=True); b.mark('front', [(.68, yl + .036), (.90, yl + .052), (.90, yl + .062), (.68, yl + .047)], HEAD, nose, .05, both=True)
    else:
        if lod == 2: b.mark('front', lamp, LENS, nose, .05, both=True)
        b.mark('front', [(.52, yl - .030), (.74, yl - .012), (.74, yl + .026), (.52, yl + .004)], HEAD, nose, .05, both=True)
    # Back: lamps, a dark strip between them, the lower panel.
    ty = smooth(2.2, *p['belt']) - (.17 if not est else .22); rear = [(.44, ty - .045), (.94, ty - .035), (.94, ty + .060), (.44, ty + .042)] if not est else [(.62, ty - .10), (.98, ty - .08), (.98, ty + .16), (.72, ty + .15)]
    if lod < 2: b.mark('front', [(-.45, ty - .030), (.45, ty - .030), (.45, ty + .034), (-.45, ty + .034)], BLACK, tail); b.mark('front', grow(rear, .010), BLACK, tail, .05, both=True)
    if lod < 3: b.mark('front', rear, WINE, tail, .05, both=True)
    q = np.array(rear); m = q.mean(0); b.mark('front', [tuple(m + (a - m) * (.80, .42)) for a in q], TAIL, tail, .05, both=True)
    if lod < 2:
        b.mark('front', [(-.66, low + .02), (.66, low + .02), (.72, low + .17), (-.72, low + .17)], BLACK, tail)
        b.line('front', [(-.72, ty - .10), (.72, ty - .10)], .010, where=tail)
    # Sills, gaps, handles.
    wells = lambda: [b.well(z, r, r + .0615, (26, 18, 12, 8)[lod]) for z in (-1.45, 1.45)]
    if lod < 3: b.mark('side', [(-1.45, low - .05), (1.45, low - .05), (1.45, low + (.12 if est else .065)), (-1.45, low + (.12 if est else .065))], TRIM if est else BLACK)
    if est and lod < 2:
        for z in (-1.45, 1.45):
            a = np.linspace(-.18, np.pi + .18, (15, 9)[lod]); R0, R1 = r + .05, r + .115
            for a0, a1 in zip(a, a[1:]): b.mark('side', [(z + R0 * np.cos(a0), r + R0 * np.sin(a0)), (z + R1 * np.cos(a0), r + R1 * np.sin(a0)), (z + R1 * np.cos(a1), r + R1 * np.sin(a1)), (z + R0 * np.cos(a1), r + R0 * np.sin(a1))], TRIM, lambda q, n: q.y < 1.0, .3)
    if lod < 2:
        d = lambda q, n: q.y < g['base'] + .06; top, bot = g['base'] + .035, low + (.13 if est else .085); gap = .011
        b.line('side', [(-.84, top - .01), (-.90, .62), (-.86, bot)], gap, where=d); b.line('side', [(.405, top), (.41, bot)], gap, where=d); b.line('side', [(-.86, bot), (.98, bot)], gap, where=d)
        b.line('side', [(1.50 if not est else 1.36, top + .02), (1.33, .82), (1.12, .62), (.98, bot)], gap, where=d)
        if lod == 0: b.line('top', [(.70, -2.02), (.755, -1.6), (.74, -1.02)], .010, where=lambda q, n: q.y > .6, both=True); b.line('front', [(-.72, y + (.125 if not est else .20)), (.72, y + (.125 if not est else .20))], .009, where=nose)
        if not est and lod == 0: b.line('top', [(.70, 1.80), (.70, 2.22)], .010, where=lambda q, n: q.y > .8, both=True)
    if lod < 3:
        k.box((-.26, .385 + low - .2, p['f'] - .018), (.26, .495 + low - .2, p['f'] + .03), PLATE, 0 if lod else .004); zz = np.linspace(2.0, 2.45, 400); o = np.zeros(400); z = zz[np.argmax(sedan_field(p)(o + .1, o + ty - .19, zz) > 0)]; k.box((-.26, ty - .245, z - .04), (.26, ty - .135, z + .012), PLATE, 0 if lod else .004)
    if lod < 2:
        for s in (-1, 1):
            for z in (.18, 1.10): x = s * (w - .022); k.box((min(x, x + s * .030), p['crease'] + .10, z - .09), (max(x, x + s * .030), p['crease'] + .125, z + .09), PAINT if not est else CHROME, 0 if lod else .008)
            if est: k.box((s * .66 - .02, g['roof'] - .035, -.25), (s * .66 + .02, g['roof'] - .008, 1.85), CHROME, 0 if lod else .008)
        for s in (-1, 1) if lod == 0 else (): k.box((s * .20 - .008, yb - .012, -.98), (s * .20 + .30, yb + .0, -.96), BLACK)
    wells()
    for s in (-1, 1):
        x, z, ym = s * (g['w'] + .01), sides[0][0][0] + .10, yb + .055
        if lod == 0: k.box((min(x, x + s * .06), ym - .05, z - .015), (max(x, x + s * .06), ym - .02, z + .03), BLACK)
        if lod < 3: k.box((min(x + s * .035, x + s * .215), ym - .045, z - .045), (max(x + s * .035, x + s * .215), ym + .085, z + .050), PAINT, (.032, .025, 0)[lod]); k.quad((x + s * .05, ym - .03, z + .052), (x + s * .20, ym - .03, z + .052), (x + s * .20, ym + .07, z + .052), (x + s * .05, ym + .07, z + .052), (0, 0, 1), GLASS)
        for z in (-1.45, 1.45): k.wheel(s * (w - .012), z, r, .225, lod, 1 if est else 0)
    if kind == 'Cab':
        k.box((-.27, g['roof'] - .01, .20), (.27, g['roof'] + .155, .38), (1., .80, .42, .25), .03 if lod < 2 else 0)
        if lod == 2: b.mark('side', [(-.84, .80), (1.30, .80), (1.30, .89), (-.84, .89)], (.32, .31, .29, .75), lambda c, n: c.y < .93)      # the band below, seen from too far to count
        if lod < 2:                                                                     # a chequered band along the doors
            n = 26; q = lambda i: -.84 + i * 2.14 / n; h = .045
            for i in range(n):
                for j in range(2): b.mark('side', [(q(i), .80 + j * h), (q(i + 1), .80 + j * h), (q(i + 1), .80 + j * h + h), (q(i), .80 + j * h + h)], BLACK if (i + j) % 2 else (.62, .60, .55, .75), lambda c, n: c.y < .93)
    k.add(*b.triangles(lod)); return k


def truck(lod):
    def f(X, Y, Z):
        ax = np.abs(X); h = np.clip((Y - 1.22) / .95, 0, 1); side = ax - (1.0 - .07 * h ** 1.6 - .03 * step(.75, .45, Y)); fr = -(Z - (-3.37 + .10 * (ax / 1.) ** 3 + .30 * h ** 1.35 + .03 * step(.8, .5, Y))); c = smax(smax(side, fr, .09), smax(Z + 1.62, Y - 2.24 + .03 * ax ** 2, .05), .08)
        return arches(smax(c, .50 - Y, .04), X, Y, Z, (-2.42,), .45, .99, side, .50, k=.012)
    b = Body(f, (-1.15, .3, -3.5), (1.15, 2.4, -1.45), (1300, 640, 260, 220)[lod], (.020, .022, .030, .030)[lod]); k = Kit()
    b.well(-2.42, .45, .512, (24, 16, 12, 8)[lod])
    nose = lambda q, n: n.z < -.15; scr = [(-.86, 1.32), (.86, 1.32), (.80, 2.02), (-.80, 2.02)]
    if lod < 3: b.mark('front', grow(scr, .025), BLACK, nose)
    b.mark('front', scr, GLASS, nose); win = [(-3.02, 1.36), (-2.02, 1.36), (-2.02, 1.98), (-2.84, 1.98)]
    if lod < 3: b.mark('side', grow(win, .022), BLACK, lambda q, n: q.y > 1.2, .4)
    b.mark('side', win, GLASS, lambda q, n: q.y > 1.2, .4)
    b.mark('front', [(-.95, .52), (.95, .52), (.95, .74), (-.95, .74)], TRIM, nose)
    lamp = [(.56, .82), (.93, .82), (.95, .99), (.60, .99)]
    if lod < 2: b.mark('front', grow(lamp, .015), BLACK, nose, .05, both=True)
    if lod < 3: b.mark('front', lamp, LENS, nose, .05, both=True)
    b.mark('front', [(.62, .85), (.78, .85), (.78, .96), (.62, .96)], HEAD, nose, both=True)
    b.mark('front', [(-.46, .82), (.46, .82), (.52, 1.04), (-.52, 1.04)], BLACK, nose)
    if lod < 2:
        for t in (.87, .92, .97): b.mark('front', [(-.44, t - .008), (.44, t - .008), (.44, t + .008), (-.44, t + .008)], GREY, nose)
        d = lambda q, n: q.y < 2.1; b.line('side', [(-3.06, 1.34), (-3.02, 1.10), (-2.98, .92)], .012, where=d); b.line('side', [(-1.94, 2.02), (-1.94, .62)], .012, where=d); b.line('front', [(-.86, 1.14), (.86, 1.14)], .010, where=nose)
        for s in (-1, 1): k.box((min(s * .985, s * 1.015), 1.16, -2.22), (max(s * .985, s * 1.015), 1.19, -2.04), BLACK, .005); k.box((s * .3 - .02, 1.30, -3.33), (s * .3 + .38, 1.315, -3.30), BLACK)
    # The box behind: panels, rails, a rolling door.
    body = (.66, .64, .61, .75); rail = (.34, .33, .35, .75); k.box((-1.10, .74, -1.46), (1.10, 3.02, 3.42), body, 0 if lod > 1 else .035, '-x+x')
    # the sides in panels: one big one would take its light from its corners alone
    zs = [-1.44, *(np.arange(-1.0, 3.4, .49) + .245), 3.39] if lod == 0 else np.linspace(-1.44, 3.39, 8 - 2 * lod) if lod < 3 else (-1.46, 1., 3.42); ys = (.85, 1.1, 1.9, 2.7, 2.92) if lod < 3 else (.74, 1.2, 3.02)
    for s in (-1, 1):
        for z0, z1 in zip(zs, zs[1:]):
            for a0, a1 in zip(ys, ys[1:]): k.quad((s * 1.10, a0, z0), (s * 1.10, a0, z1), (s * 1.10, a1, z1), (s * 1.10, a1, z0), (s, 0, 0), body)
    if lod < 3:
        for s in (-1, 1):
            for y0, y1 in ((.74, .84), (2.93, 3.03)): k.box((min(s * 1.095, s * 1.115), y0, -1.47), (max(s * 1.095, s * 1.115), y1, 3.43), rail)
            if lod < 2:
                for z in np.arange(-1.0, 3.4, .49): k.box((min(s * 1.095, s * 1.108), .84, z - .012), (max(s * 1.095, s * 1.108), 2.93, z + .012), body)
                for z in np.arange(-1.2, 3.4, 1.1): k.box((min(s * 1.11, s * 1.122), .77, z - .04), (max(s * 1.11, s * 1.122), .81, z + .04), AMBER)
            k.box((min(s * .86, s * 1.12), .70, 3.40), (max(s * .86, s * 1.12), 3.03, 3.45), rail)
        for y0, y1 in ((.70, .80), (2.88, 3.03)): k.box((-1.1, y0, 3.40), (1.1, y1, 3.45), rail)
        for q in range(9 if lod < 2 else 0): k.box((-.87, .80 + q * .232, 3.405), (.87, 1.032 + q * .232, 3.432), (.52, .51, .50, .75), .012)
        if lod == 2: k.quad((-.859, .801, 3.43), (.859, .801, 3.43), (.859, 2.879, 3.43), (-.859, 2.879, 3.43), (0, 0, 1), (.70, .69, .67, .75))      # its corners must show beside the frame, or pack() takes it for hidden; they are in its shade, hence the light paint
    k.box((-.5, .46, -1.5), (.5, .74, 3.3), BLACK)
    if lod < 3:
        k.box((-1.05, .46, 3.36), (1.05, .56, 3.44), TRIM, 0 if lod else .01)
        for s in (-1, 1): k.box((s * .72 - .28, .40, -.75), (s * .72 + .28, .72, .25), ALLOY if s > 0 else TRIM, .05 if lod < 2 else 0); k.box((min(s * .90, s * 1.0), 1.42, -3.22), (max(s * .90, s * 1.0), 1.46, -3.17), BLACK); k.box((min(s * 1.0, s * 1.20), 1.34, -3.27), (max(s * 1.0, s * 1.20), 1.80, -3.17), BLACK, .03 if lod < 2 else 0)
    for s in (-1, 1): k.box((s * .92 - .11, .60, 3.42), (s * .92 + .11, .70, 3.46), TAIL)
    for s in (-1, 1):
        k.wheel(s * .985, -2.42, .45, .28, lod, 1); k.wheel(s * 1.055, 1.95, .45, .52, lod, 1)
    k.add(*b.triangles(lod)); return k


def bus(lod):
    def f(X, Y, Z):
        ax = np.abs(X); side = ax - (1.245 - .035 * np.clip((Y - 1.3) / 1.8, 0, 1) ** 2); fr = -(Z - (-5.68 + .16 * (ax / 1.25) ** 3 + .10 * np.clip((Y - 1.1) / 2, 0, 1) ** 2)); re = Z - (5.68 - .10 * (ax / 1.25) ** 3); c = smax(smax(side, fr, .12), smax(re, Y - 3.06 + .05 * ax ** 2, .10), .13)
        return arches(smax(c, .34 - Y, .04), X, Y, Z, (-3.55, 3.05), .48, 1.245, side, .34, lip=.0, k=.012)
    b = Body(f, (-1.4, .2, -5.85), (1.4, 3.25, 5.85), (1800, 900, 330, 130)[lod], (.030, .032, .038, .045)[lod]); k = Kit()
    nose, tail = (lambda q, n: n.z < -.12), (lambda q, n: n.z > .12)
    y0, y1 = 1.34, 2.56; band = [(-5.10, y0 - .03), (5.10, y0 - .03), (5.10, y1 + .03), (-5.10, y1 + .03)]; b.mark('side', band, BLACK if lod < 3 else GLASS, None, .5)
    if lod < 3:
        for q in range(8): z = -5.06 + q * 1.27; b.mark('side', [(z, y0), (z + 1.215, y0), (z + 1.215, y1), (z, y1)], GLASS, None, .5)
        if lod < 2:
            for q in range(8): z = -5.06 + q * 1.27; b.line('side', [(z + .01, y1 - .34), (z + 1.205, y1 - .34)], .022, BLACK, lambda q, n: abs(n.x) > .5)
        # Doors, on the kerb side only.
        for z in (-5.10, -.62):
            at = lambda q, n: q.x > 0
            b.mark('side', [(z, .42), (z + 1.26, .42), (z + 1.26, 2.62), (z, 2.62)], BLACK, at, .4)
            for e in (0, 1): b.mark('side', [(z + .05 + e * .60, .52), (z + .61 + e * .60, .52), (z + .61 + e * .60, 2.55), (z + .05 + e * .60, 2.55)], GLASS, at, .4)
        b.mark('side', [(-5.75, .30), (5.75, .30), (5.75, .50), (-5.75, .50)], TRIM)
    if lod < 3: b.mark('side', [(-5.75, .96), (5.75, .96), (5.75, 1.10), (-5.75, 1.10)], (.80, .42, .10, .75), lambda q, n: not (q.x > 0 and (-5.12 < q.z < -3.82 or -.64 < q.z < .66)), .3)
    else: [k.quad((x, .96, z0), (x, .96, z1), (x, 1.10, z1), (x, 1.10, z0), (x, 0, 0), (.80, .42, .10, .75)) for x, z0, z1 in ((-1.262, -5.4, 5.5), (1.262, -3.82, -.64), (1.262, .66, 5.5))]      # laid on: cut into so coarse a side it tears
    scr = [(-1.08, 1.12), (1.08, 1.12), (1.04, 2.48), (-1.04, 2.48)]
    if lod < 3: b.mark('front', grow(scr, .035), BLACK, nose)
    b.mark('front', scr, GLASS, nose); b.mark('front', [(-1.0, 2.60), (1.0, 2.60), (.98, 2.92), (-.98, 2.92)], BLACK, nose); b.mark('front', [(-1.15, .34), (1.15, .34), (1.15, .62), (-1.15, .62)], TRIM, nose); b.mark('front', [(-1.15, .34), (1.15, .34), (1.15, .62), (-1.15, .62)], TRIM, tail)
    b.mark('front', [(-.92, 1.60), (.92, 1.60), (.90, 2.48), (-.90, 2.48)], GLASS, tail)
    if lod > 1: b.mark('front', [(-.70, .72), (.70, .72), (.70, 1.32), (-.70, 1.32)], (.56, .56, .56, 1.), tail)                    # the vents, run together
    if lod < 2:
        b.line('front', [(0, 1.12), (0, 2.48)], .03, where=nose); r = np.random.default_rng(5)
        for q in range(14):                                                    # the route, in dots
            if r.random() < .85: x = -.80 + q * .118; b.mark('front', [(x, 2.67), (x + .08, 2.67), (x + .08, 2.85), (x, 2.85)], (1., .52, .10, .25), nose)
        for q in range(6): b.mark('front', [(-.70, .72 + q * .11), (.70, .72 + q * .11), (.70, .77 + q * .11), (-.70, .77 + q * .11)], BLACK, tail)
    else: b.mark('front', [(-.8, 2.68), (.8, 2.68), (.8, 2.84), (-.8, 2.84)], (.58, .30, .06, .25), nose)                    # the same dots, run together
    if lod < 3: b.mark('front', [(.62, .70), (1.12, .70), (1.12, .94), (.66, .94)], BLACK, nose, .05, both=True)
    b.mark('front', [(.70, .75), (1.02, .75), (1.02, .89), (.70, .89)], HEAD, nose, .05, both=True); b.mark('front', [(.96, .80), (1.14, .80), (1.14, 1.22), (.96, 1.22)], TAIL, tail, .05, both=True)
    [b.well(z, .48, .542, (24, 16, 12, 8)[lod]) for z in (-3.55, 3.05)]
    k.box((-.95, 3.02, -3.2), (.95, 3.22, 1.0), (.50, .50, .51, .75), 0 if lod > 1 else .05)
    if lod < 2:
        for z in np.arange(-2.9, .8, .3): k.box((-.80, 3.215, z), (.80, 3.228, z + .16), TRIM)
    else: k.quad((-.80, 3.222, -2.9), (.80, 3.222, -2.9), (.80, 3.222, .66), (-.80, 3.222, .66), (0, 1, 0), (.26, .26, .27, .75))      # the vents, run together
    if lod < 3: k.box((-.7, 3.03, 2.2), (.7, 3.15, 3.6), (.50, .50, .51, .75), .04 if lod < 2 else 0)
    for s in (-1, 1):
        for z in (-3.55, 3.05): k.wheel(s * 1.225, z, .48, .30 if z < 0 else .52, lod, 1)
        if lod < 3: k.box((min(s * 1.12, s * 1.46), 2.36, -5.78), (max(s * 1.12, s * 1.46), 2.40, -5.70), BLACK); k.box((min(s * 1.34, s * 1.52), 1.96, -5.82), (max(s * 1.34, s * 1.52), 2.38, -5.72), BLACK, .04 if lod < 2 else 0)
    k.add(*b.triangles(lod)); return k


def pack(k, name, rays):
    P, N, C = np.concatenate(k.P), np.concatenate(k.N), np.concatenate(k.C).copy(); P, N, C = P.reshape(-1, 3), N.reshape(-1, 3), np.repeat(C, 3, 0)
    key = np.concatenate([np.round(P * 2000), np.round(N * 60), np.round(C * 250)], 1).astype('i4'); _, first, idx = np.unique(key, axis=0, return_index=True, return_inverse=True); idx = idx.reshape(-1); p, n, c = P[first], N[first], C[first]
    # Daylight reaching each corner, with the road below it; corners nothing reaches are inside and go.
    tri = idx.reshape(-1, 3); g = 40.; v = [Vector(q) for q in p] + [Vector((-g, -.01, -g)), Vector((g, -.01, -g)), Vector((g, -.01, g)), Vector((-g, -.01, g))]; m = len(p); tree = BVHTree.FromPolygons(v, [tuple(map(int, t)) for t in tri] + [(m, m + 1, m + 2), (m, m + 2, m + 3)])
    r = np.random.default_rng(1); u, t = r.random(rays), r.random(rays) * 2 * np.pi; h = np.stack([np.sqrt(u) * np.cos(t), np.sqrt(u) * np.sin(t), np.sqrt(1 - u)], -1); ao = np.zeros(m)
    for q in range(m):
        z = n[q] / max(np.linalg.norm(n[q]), 1e-6); x = np.cross([0, 1, 0] if abs(z[1]) < .9 else [1, 0, 0], z); x /= np.linalg.norm(x); D = h @ np.stack([x, np.cross(z, x), z]); o = Vector(p[q] + z * .015); s = 0.
        for d in D:
            hit = tree.ray_cast(o, Vector(d)); s += 1. if hit[0] is None else (.30 if hit[2] >= len(tri) else min(hit[3] / 1.2, 1.) * .5)
        ao[q] = s / rays
    keep = ao[tri].max(1) > .012; tri = tri[keep]; used, inv = np.unique(tri, return_inverse=True); p, n, c, ao = p[used], n[used], c[used], ao[used]; tri = inv.reshape(-1, 3)
    c[:, :3] *= np.where(np.abs(c[:, 3:] - .25) < .05, 1, np.clip(.22 + 1.0 * ao, 0, 1)[:, None])
    order = np.argsort(p[tri].mean(1)[:, 2], kind='stable'); tri = tri[order][:, ::-1]          # Unity's front is clockwise
    print(f'{name:12s} {len(tri):5d} triangles {len(p):5d} corners', flush=True)
    s = name.encode(); return struct.pack('<B', len(s)) + s + struct.pack('<ii', len(p), tri.size) + tri.astype('<u2').tobytes() + p.astype('<f4').tobytes() + n.astype('<f4').tobytes() + np.clip(c * 255 + .5, 0, 255).astype('u1').tobytes()


MAKE = {'Sedan': lambda l: saloon('Sedan', l), 'Wagon': lambda l: saloon('Wagon', l), 'Cab': lambda l: saloon('Cab', l), 'Truck': truck, 'Bus': bus}
def one(name): bpy.ops.wm.read_factory_settings(use_empty=True); return [pack(MAKE[name](l), f'{name} {l}', (56, 48, 40, 32)[l]) for l in range(4)]
def split(data):
    """The packed meshes of a file, by name."""
    out, at = {}, 8
    for _ in range(struct.unpack('<i', data[4:8])[0]):
        n = data[at]; name = data[at + 1:at + 1 + n].decode(); nv, ni = struct.unpack('<ii', data[at + 1 + n:at + 9 + n]); end = at + 9 + n + ni * 2 + nv * 28; out[name] = data[at:end]; at = end
    return out
if __name__ == '__main__':
    from concurrent.futures import ProcessPoolExecutor
    names = sys.argv[1:] or list(MAKE); have = split(open(OUT, 'rb').read()) if sys.argv[1:] and os.path.exists(OUT) else {}
    sys.path[:] = PATH
    with ProcessPoolExecutor(4) as ex:
        for name, r in zip(names, ex.map(one, names)): have.update({f'{name} {l}': q for l, q in enumerate(r)})
    parts = [have[f'{n} {l}'] for n in MAKE for l in range(4)]; open(OUT, 'wb').write(b'DSKC' + struct.pack('<i', len(parts)) + b''.join(parts))
