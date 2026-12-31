"""Paint and bake for the Night Crew: what cloth, metal and rubber look like, and how a fine model's detail gets onto a light one."""
from foe_cloth import *

# --- noise ----------------------------------------------------------------------------------------------------------------
def noise(p, size, seed=0):
    q = p / size + 100.; i = np.floor(q).astype(np.int64); t = q - i; t = t * t * (3 - 2 * t); o = np.zeros(len(p))
    for a in (0, 1):
        for b in (0, 1):
            for c in (0, 1):
                h = ((i[:, 0] + a) * 73856093 ^ (i[:, 1] + b) * 19349663 ^ (i[:, 2] + c) * 83492791 ^ seed * 2654435) & 0x7fffffff; h = (h * 1103515245 + 12345) & 0x7fffffff
                o += (h % 10007) / 10007. * np.abs(1 - a - t[:, 0]) * np.abs(1 - b - t[:, 1]) * np.abs(1 - c - t[:, 2])
    return o * 2 - 1
def rough(p, size, seed=0, octaves=3): return sum(noise(p, size / 2 ** k, seed + k) / 2 ** k for k in range(octaves)) / 1.6

# --- marks: each one says where it is (0..1), and what is there -------------------------------------------------------------
class Spot:
    """Where a bit of paint goes. q: the point as the garment was cut; n: which way it faces; m, s, off: which arm, how far down it, how far from its middle."""
    def __init__(k, q, n): k.q, k.n = q, n; k.x, k.y, k.z = q.T; k.ax = abs(k.x); k.m, k.s, k.off = along(q); k.arm = (k.s > .03) & (k.off < .13) & (k.y < 1.47) & (k.ax > .165); k.front = n[:, 2] < 0
soft = lambda d, w, e=.0012: 1 - ease(w - e, w + e, d)
def seam(where, wide=.0016, twin=.0):
    """A sewn line: where(k) gives metres to it. Two rows of stitches beside it when twin is set."""
    def f(k):
        d = abs(where(k)); h = -.0011 * soft(d, wide, .0012) + .0006 * soft(abs(d - .0045), .003, .002); a = soft(d, wide * .8) * .35
        for o in ((twin,) if twin else ()): run = (k.y * 1.0 + k.s * .7 + k.z * .6) / .0052; dash = soft(abs(d - o), .0009, .0008) * (np.sin(run * 6.28) > -.2); h = h + .0007 * dash; a = np.maximum(a, -.25 * dash)
        return None, a, None, h
    return f
def patch(where, colour, rough=None, high=0., glow=0., edge=.0012):
    """Something with a colour of its own, where where(k) is above zero (metres inside its edge)."""
    def f(k): d = where(k); w = ease(-edge, edge, d); return (np.array(colour, float), glow), w, rough, high * ease(-edge, edge * 2, d)
    return f
def ribs(where, step=.0055, high=.0011, across=None):
    def f(k):
        w = ease(-.002, .002, where(k)); a = across(k) if across else np.arctan2(k.z + .02, k.x) * .13; s = np.sin(a / step * 6.28); return None, w * (.12 - .16 * s), None, w * high * s
    return f
def moon(cx, cy, r, side=1, colour=(.9, .85, .75), wear=.35):
    """The crew's mark: a crescent, worn off a little."""
    def f(k): d1 = r - np.hypot(k.x - cx, k.y - cy); d2 = np.hypot(k.x - cx - r * .42 * side, k.y - cy - r * .18) - r * .80; d = np.minimum(d1, d2); d = np.where((k.z > 0) == (side > 0), d, -1); return (np.array(colour, float), 0.), ease(-.0008, .0008, d) * np.clip(1.15 - wear * 2 * np.clip(noise(k.q, .010, 9) + .4 * noise(k.q, .003, 8), 0, 1), 0, 1), .75, .0003 * ease(-.001, .001, d)
    return f
def hazard(where, step=.045, a=(.95, .55, .06), b=(.035, .035, .04), rough=.5):
    def f(k): w = ease(-.001, .001, where(k)); s = np.sin((k.x + k.y + k.s * .3) / step * 6.28) > 0; return (np.where(s[:, None], np.array(a), np.array(b)), 0.), w * np.clip(1.2 - 1.6 * np.clip(rough_(k.q, .02, 5) - .15, 0, 1), 0, 1), rough, 0.
    return f
rough_ = rough

class Stuff:
    """What a piece is made of."""
    def __init__(k, colour, rough=.85, weave=.0004, blotch=.10, worn=.22, metal=0., marks=(), size=.0024): k.colour, k.rough, k.weave, k.blotch, k.worn, k.metal, k.marks, k.size = np.array(colour, float), rough, weave, blotch, worn, metal, marks, size
    def high(k, s):
        h = k.weave * (noise(s.q, k.size, 3) + .7 * noise(s.q, k.size * 2.6, 4)); return h + sum((m(s)[3] for m in k.marks), 0.)
    def look(k, s, sky, bump):
        """Colour, glow, roughness, metal. bump: above zero on ridges, below in creases."""
        c = k.colour[None] * (1 + k.blotch * (rough(s.q, .11, 1) * .8 + .5 * noise(s.q, .012, 2)))[:, None]; g = np.zeros(len(c)); r = np.full(len(c), float(k.rough)) + .06 * noise(s.q, .03, 6); mt = np.full(len(c), float(k.metal))
        for m in k.marks:
            what, w, ro, _ = m(s); w = np.broadcast_to(w, len(c))
            if what is None: c = c * np.clip(1 - w, 0, 2)[:, None]
            else: c = c * (1 - w[:, None]) + what[0] * (1 + .25 * k.blotch * noise(s.q, .02, 7))[:, None] * w[:, None]; g = g * (1 - w) + what[1] * w; mt = mt * (1 - w)
            if ro is not None: r = r * (1 - w) + ro * w
        lift = np.clip(bump, 0, 1) * k.worn * (.75 + .5 * np.clip(noise(s.q, .016, 12), -.5, .5)); c = c * (1 + 1.3 * lift[:, None]) + .035 * lift[:, None]; c = c * (1 - .50 * np.clip(-bump, 0, 1))[:, None]
        if k.metal > 0: chip = np.clip(bump * 1.6 - .5 + .5 * noise(s.q, .006, 11), 0, 1) * k.worn; r = r + .12 * chip
        dirt = np.clip(1 - s.y / .55, 0, 1) * np.clip(.35 + rough(s.q, .06, 21), 0, 1) * .35; c = c * (1 - dirt[:, None]) + np.array([.30, .26, .22]) * .5 * dirt[:, None]          # the street, up to the knees
        return np.clip(c, 0, 1), g, np.clip(r, .05, 1), mt

# --- a character: pieces, then one light mesh with one set of textures -------------------------------------------------------
class Figure:
    def __init__(k, name): k.name, k.parts = name, []
    def add(k, v, f, stuff, faces, W=None, rest=None, bone=None, scale=1., hem=0.):
        v = np.asarray(v, float); rest = v if rest is None else rest
        if bone is not None: W = np.zeros((len(v), len(BONES))); W[:, B[bone]] = 1
        elif W is None: W = bind(rest)
        if hem:                                                                          # cloth has an edge: folded in, and the inside of it dark
            n = even(f, normals(v, f), 6); edge = [tuple(e) for e in rim(f).tolist()]; own = sorted({i for e in edge for i in e}); new = {i: len(v) + j for j, i in enumerate(own)}; deep = {i: len(v) + len(own) + j for j, i in enumerate(own)}
            inner = v[own] - n[own] * hem; c = even(f, v, 8)[own]; into = c - v[own]; into = into / np.maximum(np.linalg.norm(into, axis=1, keepdims=True), .004); lower = inner + into * .010 - n[own] * hem * .4
            f = np.concatenate([f, [t for a, b in edge for t in ((b, a, new[a]), (b, new[a], new[b]), (new[b], new[a], deep[a]), (new[b], deep[a], deep[b]))]]); v = np.concatenate([v, inner, lower]); rest = np.concatenate([rest, rest[own], rest[own]]); W = np.concatenate([W, W[own], W[own]])
        k.parts.append(dict(v=v, f=f, rest=rest, W=W, stuff=stuff, faces=faces, scale=scale, hem=len(own) if hem else 0))
    def cloth(k, c, stuff, faces, scale=1., hem=.005): k.add(c.v, c.f, stuff, faces, c.W, c.rest, scale=scale, hem=hem); return c

    def build(k, res, out):
        """The light mesh, unwrapped, and its two pictures: colour with light in alpha; slopes, roughness and sky. Returns v, n, tangent, uv, sky, W, f."""
        for p in k.parts: p['n'] = normals(p['v'], p['f'])
        # How open each point is, and whether it is a ridge or a crease.
        allv = np.concatenate([p['v'] for p in k.parts]); base = np.cumsum([0] + [len(p['v']) for p in k.parts]); allf = np.concatenate([p['f'] + b for p, b in zip(k.parts, base)]); cv, cf = fewer(allv, allf, 60000); tree = BVHTree.FromPolygons(cv.tolist(), cf.tolist()); r = np.random.default_rng(5); d = unit(r.normal(size=(28, 3))); dirs = [Vector(q) for q in d]
        for p in k.parts:
            v, n, f = p['v'], p['n'], p['f']; step = max(1, len(v) // 6000); pick = np.arange(0, len(v), step); o = np.empty(len(pick)); up = d @ n[pick].T > .15
            for j, i in enumerate(pick): a = Vector(v[i] + n[i] * .012); u = np.flatnonzero(up[:, j]); o[j] = np.mean([tree.ray_cast(a, dirs[q], .30)[0] is None for q in u]) if len(u) else 1
            dist, near = cKDTree(v[pick]).query(v, k=min(4, len(pick))); near = near.reshape(len(v), -1); dist = dist.reshape(len(v), -1); w = 1 / (dist + .002); p['sky'] = (o[near] * w).sum(1) / w.sum(1)
            fine = ((v - even(f, v, 3)) * n).sum(1); broad = ((v - even(f, v, 24)) * n).sum(1); p['bump'] = np.clip(fine / .0011 * .6 + broad / .0045 * .6, -1.2, 1.2)
        # Light versions, unwrapped together.
        low = []; 
        for i, p in enumerate(k.parts):
            keep = None
            if p['hem']: keep = np.zeros(len(p['v'])); keep[-2 * p['hem']:] = .35; keep[rim_of(p)] = .35
            v, f = fewer(p['v'], p['f'], p['faces'], keep); _, near = cKDTree(p['v']).query(v, k=3); low.append((v, f, p['W'][near].mean(1), np.full(len(f), i)))
        base = np.cumsum([0] + [len(q[0]) for q in low]); v = np.concatenate([q[0] for q in low]); f = np.concatenate([q[1] + b for q, b in zip(low, base)]); W = np.concatenate([q[2] for q in low]); own = np.concatenate([q[3] for q in low])
        uv = unwrap(v, f, np.array([p['scale'] for p in k.parts])[own], res)
        n = np.concatenate([normals(q[0], q[1]) for q in low]); corner = f.reshape(-1); key = np.round(np.concatenate([corner[:, None], uv.reshape(-1, 2) * 65535], 1)).astype(np.int64); _, first, back = np.unique(key, axis=0, return_index=True, return_inverse=True)
        idx = corner[first]; v, n, W, uv, f = v[idx], n[idx], W[idx], uv.reshape(-1, 2)[first], back.reshape(-1, 3); t = tangents(v, n, uv, f)
        k.paint(v, n, t, uv, f, own, res, out); return v, n, t, uv, W, f

    def paint(k, v, n, t, uv, f, own, res, out):
        tri, bary, px, py = raster(uv, f, res); P = lambda a: (a[f[tri]] * bary[..., None]).sum(1); p, m, tan = P(v), unit(P(n)), P(t); side = np.sign(tan[:, 3]); T_ = unit(tan[:, :3] - m * (tan[:, :3] * m).sum(1, keepdims=True)); B_ = np.cross(m, T_) * side[:, None]; which = own[tri]
        look = np.zeros((len(p), 4)); form = np.zeros((len(p), 4)); metal = np.zeros(len(p))
        for i, q in enumerate(k.parts):
            g = np.flatnonzero(which == i)
            if not len(g): continue
            tree = BVHTree.FromPolygons(q['v'].tolist(), q['f'].tolist(), all_triangles=True); face = np.empty(len(g), int); hit = np.empty((len(g), 3)); a = p[g] + m[g] * .03; e = -m[g]
            for j in range(len(g)):
                h, _, ff, _ = tree.ray_cast(Vector(a[j]), Vector(e[j]), .06)
                if h is None or (h - Vector(p[g[j]])).length > .022: h, _, ff, _ = tree.find_nearest(Vector(p[g[j]]))
                face[j] = ff; hit[j] = h
            A, C, D = (q['v'][q['f'][face, c]] for c in range(3)); area = np.cross(C - A, D - A); den = np.maximum((area ** 2).sum(1), 1e-18); w1 = (np.cross(hit - A, D - A) * area).sum(1) / den; w2 = (np.cross(C - A, hit - A) * area).sum(1) / den; b = np.clip(np.stack([1 - w1 - w2, w1, w2], 1), 0, 1); b /= b.sum(1, keepdims=True)
            G_ = lambda z: (z[q['f'][face]] * (b[..., None] if z.ndim > 1 else b)).sum(1); N = unit(G_(q['n'])); rest = G_(q['rest']); sky, bump = G_(q['sky']), G_(q['bump']); stuff = q['stuff']; s = Spot(rest, N); h0 = stuff.high(s); eps = .0007
            hx = (stuff.high(Spot(rest + T_[g] * eps, N)) - h0) / eps; hy = (stuff.high(Spot(rest + B_[g] * eps, N)) - h0) / eps; N = unit(N - T_[g] * hx[:, None] - B_[g] * hy[:, None])
            c, glow, ro, mt = stuff.look(s, sky, np.clip(bump + h0 / .0016, -1.3, 1.3)); shade = .62 + .38 * sky; c = np.where(glow[:, None] > .5, c, c * shade[:, None])
            look[g, :3] = c; look[g, 3] = 1 - glow; loc = np.stack([(N * T_[g]).sum(1), (N * B_[g]).sum(1), (N * m[g]).sum(1)], 1); loc[:, 2] = np.maximum(loc[:, 2], .25); loc = unit(loc); form[g, :2] = loc[:, :2] * .5 + .5; form[g, 2] = np.where(mt > .5, ro * .49, .5 + ro * .5); form[g, 3] = sky          # below a half: metal
        def picture(a, name, fill):
            im = np.tile(np.array(fill, 'f4'), (res, res, 1)); got = np.zeros((res, res), bool); im[py, px] = a; got[py, px] = True
            for _ in range(10):                                                          # past the edge of each piece, so nothing bleeds in when it is far away
                s = np.zeros_like(im); c = np.zeros((res, res)); 
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)): s += np.roll(im * got[..., None], (dy, dx), (0, 1)); c += np.roll(got, (dy, dx), (0, 1))
                new = ~got & (c > 0); im[new] = s[new] / c[new][:, None]; got |= new
            save(im, name)
        look[:, :3] = np.where(look[:, :3] <= .0031308, look[:, :3] * 12.92, 1.055 * np.maximum(look[:, :3], 1e-6) ** (1 / 2.4) - .055)
        picture(look, out + '_albedo.png', (.1, .1, .1, 1)); picture(form, out + '_normal.png', (.5, .5, .9, 1))

def rim_of(p): n = len(p['v']) - 2 * p['hem']; return rim(p['f'][(p['f'] < n).all(1)]).reshape(-1)
def save(im, name):
    from PIL import Image
    Image.fromarray((np.clip(im[::-1], 0, 1) * 255 + .5).astype('u1'), 'RGBA').save(name)

def unwrap(v, f, scale, res):
    ob = put(v, f, 'u'); me = ob.data; me.uv_layers.new(name='uv'); bpy.context.view_layer.objects.active = ob; ob.select_set(True); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=1.22, island_margin=0., area_weight=.6, correct_aspect=False); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.average_islands_scale(); bpy.ops.object.mode_set(mode='OBJECT')
    uv = np.empty(len(f) * 6); me.uv_layers[0].uv.foreach_get('vector', uv); uv = uv.reshape(-1, 3, 2) * scale[:, None, None]; me.uv_layers[0].uv.foreach_set('vector', uv.reshape(-1)); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.pack_islands(margin=6 / res, margin_method='FRACTION', rotate=True, shape_method='CONCAVE'); bpy.ops.object.mode_set(mode='OBJECT')
    me.uv_layers[0].uv.foreach_get('vector', (o := np.empty(len(f) * 6))); drop(ob); return o.reshape(-1, 3, 2)
def tangents(v, n, uv, f):
    a, b, c = f.T; e1, e2 = v[b] - v[a], v[c] - v[a]; d1, d2 = uv[b] - uv[a], uv[c] - uv[a]; r = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]; r = np.where(abs(r) < 1e-12, 1e-12, r); s = (e1 * d2[:, 1:2] - e2 * d1[:, 1:2]) / r[:, None]; q = (e2 * d1[:, :1] - e1 * d2[:, :1]) / r[:, None]; size = np.linalg.norm(np.cross(e1, e2), axis=1)[:, None]; T_, Q = np.zeros_like(v), np.zeros_like(v)
    for k in range(3): np.add.at(T_, f[:, k], unit(s) * size); np.add.at(Q, f[:, k], unit(q) * size)
    t = T_ - n * (T_ * n).sum(1, keepdims=True); bad = np.linalg.norm(t, axis=1) < 1e-9; t[bad] = np.cross(n[bad], V(.3, .8, .5)); t = unit(t); return np.concatenate([t, np.where((np.cross(n, t) * Q).sum(1) < 0, -1., 1.)[:, None]], 1)
def raster(uv, f, res):
    T_, Bc, X, Y = [], [], [], []
    for i, (a, b, c) in enumerate(uv[f] * res - .5):
        x0, y0 = np.floor(np.minimum(np.minimum(a, b), c)).astype(int) - 1; x1, y1 = np.ceil(np.maximum(np.maximum(a, b), c)).astype(int) + 1; d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(d) < 1e-9: continue
        x, y = np.meshgrid(np.arange(max(x0, 0), min(x1, res - 1) + 1), np.arange(max(y0, 0), min(y1, res - 1) + 1)); u = ((x - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (y - a[1])) / d; w = ((b[0] - a[0]) * (y - a[1]) - (x - a[0]) * (b[1] - a[1])) / d; pad = .75 * max(np.hypot(*(b - a)), np.hypot(*(c - a)), np.hypot(*(c - b))) / abs(d); g = (u > -pad) & (w > -pad) & (u + w < 1 + pad)
        if g.any(): q = np.stack([1 - u[g] - w[g], u[g], w[g]], 1); T_.append(np.full(len(q), i)); Bc.append(q); X.append(x[g]); Y.append(y[g])
    T_, Bc, X, Y = np.concatenate(T_), np.concatenate(Bc), np.concatenate(X), np.concatenate(Y); inside = Bc.min(1); o = np.lexsort((inside, Y * res + X)); key = (Y * res + X)[o]; last = np.r_[key[1:] != key[:-1], True]; o = o[last]; return T_[o], np.clip(Bc[o], -.2, 1.2), X[o], Y[o]
