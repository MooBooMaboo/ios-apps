"""An athletic body from MakeHuman's base mesh and shape targets (both CC0), as a smooth distance grid.

Everything is in game space: metres, +Y up, -Z forwards, +X the wearer's right. Only the right half is kept.
Get the data with:  git clone --depth 1 https://github.com/makehumancommunity/makehuman   and set MAKEHUMAN to that folder."""
import json, os
import numpy as np
from scipy.ndimage import gaussian_filter, distance_transform_edt, map_coordinates, spline_filter, label, grey_closing, binary_fill_holes
from scipy.spatial import cKDTree
DATA = os.path.join(os.environ.get('MAKEHUMAN', '/home/user/makehumancommunity/makehuman'), 'makehuman/data/')
CACHE = os.environ.get('HERO_CACHE', '/tmp/duskline_hero'); EYES = 1.655
SHAPE = [('african', .34), ('asian', .26), ('caucasian', .40)]
EXTRA = [('torso/torso-vshape-incr', .42), ('torso/torso-muscle-pectoral-incr', .35), ('stomach/stomach-tone-incr', .9)] + [(f'armslegs/{s}-{n}', w) for s in 'lr' for n, w in (('upperarm-shoulder-muscle-incr', .35), ('upperleg-muscle-incr', .35), ('lowerleg-muscle-incr', .3))]
smooth = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))

def person(muscle=.90, weight=.30, height=.58):
    """Corners, faces (as lists), joints by name, and skin weights by bone."""
    v, f, g = [], [], []; group = None
    for l in open(DATA + '3dobjs/base.obj'):
        if l.startswith('v '): v.append([float(x) for x in l.split()[1:4]])
        elif l.startswith('g '): group = l.split()[1]
        elif l.startswith('f '): f.append([int(a.split('/')[0]) - 1 for a in l.split()[1:]]); g.append(group)
    v = np.array(v)
    def add(name, w):
        if not w: return
        for l in open(DATA + 'targets/' + name + '.target'):
            if l[0] != '#' and l.strip(): i, x, y, z = l.split(); v[int(i)] += np.array([float(x), float(y), float(z)]) * w
    for r, w in SHAPE: add(f'macrodetails/{r}-male-young', w)
    for a, b in (('averagemuscle', 2 - 2 * muscle), ('maxmuscle', 2 * muscle - 1)):
        for c, d in (('averageweight', 2 * weight), ('minweight', 1 - 2 * weight)):
            add(f'macrodetails/universal-male-young-{a}-{c}', b * d); add(f'macrodetails/height/male-young-{a}-{c}-maxheight', b * d * (2 * height - 1)); add(f'macrodetails/proportions/male-young-{a}-{c}-idealproportions', b * d * .9)
    for n, w in EXTRA: add(n, w)
    body = sorted({i for q, n in zip(f, g) if n == 'body' for i in q}); v[:, 1] -= v[body, 1].min(); v *= np.array([-1, 1, -1])
    J = {}
    for q, n in zip(f, g):
        if n.startswith('joint-'): J.setdefault(n[6:], set()).update(q)
    J = {n: v[list(s)].mean(0) for n, s in J.items()}; k = EYES / J['r-eye'][1]; J = {n: q * k for n, q in J.items()}
    new = -np.ones(len(v), int); new[body] = np.arange(len(body)); W = {}
    for b, q in json.load(open(DATA + 'rigs/default_weights.mhw'))['weights'].items():
        w = np.zeros(len(v)); 
        for i, x in q: w[int(i)] = x
        W[b] = w[body]
    return v[body] * k, [[int(new[i]) for i in q] for q, n in zip(f, g) if n == 'body'], J, W

def refine(v, f, n):
    """Catmull-Clark, by way of Blender. Returns corners and their normals."""
    import bpy
    m = bpy.data.meshes.new('h'); m.from_pydata([tuple(q) for q in v], [], f); o = bpy.data.objects.new('h', m); bpy.context.scene.collection.objects.link(o)
    s = o.modifiers.new('s', 'SUBSURF'); s.levels = n; e = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    p, q = np.empty(len(e.vertices) * 3, np.float32), np.empty(len(e.vertices) * 3, np.float32); e.vertices.foreach_get('co', p); e.vertices.foreach_get('normal', q); bpy.data.objects.remove(o)
    return p.reshape(-1, 3), q.reshape(-1, 3)

H = .0025; LO = np.array([-.030, -.025, -.260]); N = np.array([212, 744, 184])
def near(p, n, band=.015):
    """Signed distance grid from a dense cloud of surface points with normals: exact in a band, rough further out."""
    i = np.round((p - LO) / H).astype(int); k = ((i >= 0) & (i < N)).all(1); shell = np.zeros(N, bool); shell[tuple(i[k].T)] = True; rough = distance_transform_edt(~shell).astype(np.float32) * H
    hot = np.argwhere(rough < band); q = (LO + hot * H).astype(np.float32); d, j = cKDTree(p).query(q, workers=-1); s = ((q - p[j]) * n[j]).sum(1); w = smooth(.006, .011, d)
    out = np.full(N, np.nan, np.float32); out[tuple(hot.T)] = s * (1 - w) + np.sign(s) * d * w
    lab, _ = label(rough >= band); sea = lab == lab[-1, -1, -1]; far = np.isnan(out); return np.where(far, np.where(sea, rough, -rough), out)

class Grid:
    """A distance field on a grid, read back smoothly."""
    def __init__(self, d): self.raw = d.astype(np.float32); self.c = spline_filter(self.raw, 3, output=np.float32)
    def __call__(self, p):
        q = p.copy(); q[:, 0] = np.abs(q[:, 0]); return map_coordinates(self.c, ((q - LO) / H).T, order=3, mode='nearest', prefilter=False).astype(np.float32)
    def grad(self, p, e=.0012):
        g = np.stack([self(p + k) - self(p - k) for k in np.eye(3, dtype=np.float32) * e], 1); return g / np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-9)

def level(d, step=1):
    """Turn any level set back into a true distance."""
    from skimage.measure import marching_cubes
    v, f, _, _ = marching_cubes(d, 0.); g = np.stack(np.gradient(gaussian_filter(d, 1.)), -1); n = np.stack([map_coordinates(g[..., k], v.T, order=1) for k in range(3)], 1); n /= np.linalg.norm(n, axis=1, keepdims=True)
    mid = v[f].mean(1); nm = n[f].mean(1); nm /= np.linalg.norm(nm, axis=1, keepdims=True); return near((np.concatenate([v, mid]) * H + LO).astype(np.float32), np.concatenate([n, nm]))

def build():
    """body grid (head smoothed as if under a mask, toes under a boot), joints, and weights to look up."""
    os.makedirs(CACHE, exist_ok=True); path = CACHE + '/human.npz'
    if not os.path.exists(path):
        import bpy; bpy.ops.wm.read_factory_settings(use_empty=True)
        v, f, J, W = person(); p, n = refine(v, f, 3); k = p[:, 0] > -.05; p, n = p[k], n[k]
        d = near(p, n); print('distances', flush=True); Y = (LO[1] + H * np.arange(N[1]))[None, :, None]
        # The head, seen from its middle, as a smooth relief: no ears, no eye sockets, no lips.
        c = np.array([0, EYES + .012, J['head'][2] - .018]); h = p[(p[:, 1] > EYES - .150 + .42 * (p[:, 2] + .110)) & (np.abs(p[:, 0]) < .092)]; u = h - c; r = np.linalg.norm(u, axis=1); el = np.arcsin(u[:, 1] / r); az = np.arctan2(u[:, 0], -u[:, 2])
        ear = (np.abs(h[:, 0]) > .060) & (np.abs(h[:, 1] - EYES + .008) < .050) & (np.abs(u[:, 2] - .010) < .045); eye = np.hypot(np.abs(h[:, 0]) - .031, h[:, 1] - EYES) < .017
        ok = ~ear & ~eye & (az > -.35); G = np.full((181, 361), np.nan); a, b = np.round(np.degrees(el[ok]) + 90).astype(int), np.round(np.degrees(az[ok]) + 180).astype(int) % 360; R = np.zeros((181, 361)); np.maximum.at(R, (a, b), r[ok])
        R[:, 360] = R[:, 0]; R = np.maximum(R, R[:, ::-1]); have = R > 0; w = have.astype(float)
        for s in (1.2, 2.5, 5, 10):                                                          # fill the gaps from what is round them
            m = gaussian_filter(w, s, mode=('nearest', 'wrap')); g_ = gaussian_filter(R * w, s, mode=('nearest', 'wrap')) / np.maximum(m, 1e-9); k = (w == 0) & (m > .02); R[k] = g_[k]; w[k] = 1
        R = np.maximum(gaussian_filter(grey_closing(R, (13, 13), mode=('nearest', 'wrap')), 2.2, mode=('nearest', 'wrap')), 0); y0 = int((EYES - .16 - LO[1]) / H); q = np.stack(np.meshgrid(*[LO[i] + H * np.arange(N[i]) for i in range(3)], indexing='ij'), -1)[:, y0:].reshape(-1, 3); g = q - c; rr = np.linalg.norm(g, axis=1); e = np.degrees(np.arcsin(np.clip(g[:, 1] / np.maximum(rr, 1e-6), -1, 1))) + 90; a = np.degrees(np.arctan2(g[:, 0], -g[:, 2])) + 180
        hd = (rr - map_coordinates(R, [e, a], order=1, mode='nearest')).reshape(N[0], -1, N[2]); k = smooth(-.022, .022, Y[:, y0:] - (EYES - .098 + .42 * (LO[2] + H * np.arange(N[2])[None, None] + .110))); d[:, y0:] = d[:, y0:] * (1 - k) + np.clip(hd, -.05, .05) * k; print('head', flush=True)
        # Stretch cloth over the hollows it would bridge: between the toes, the navel, down the spine.
        def close(d, r):                                                                         # with room under the feet, or the closing would fill the floor
            k = int(r / H) + 4; d = np.concatenate([d[:, :1] + (H * np.arange(k, 0, -1))[None, :, None], d], 1); t = r - distance_transform_edt(d < r) * H; return gaussian_filter(np.where(d < r, t, np.maximum(d, 0)), 1.2)[:, k:]
        low = smooth(.13, .07, Y); body = np.minimum(d, close(d, .012)); foot = gaussian_filter(close(np.minimum(d, close(d, .012)), .038), 2.5); foot -= .0035 * smooth(-.135, -.165, LO[2] + H * np.arange(N[2])[None, None]); d = np.where(low > 0, body * (1 - low) + np.minimum(foot, body) * low, body)
        lab, _ = label(d > 0); d = np.where((lab != lab[-1, -1, -1]) & (d > 0), -.002, d); d = gaussian_filter(d, 1.)
        print('cloth', flush=True)                                                            # Then bring the muscles out.
        t = gaussian_filter(np.clip(d, -.03, .03), 2.2); sharp = np.clip((t - gaussian_filter(t, 6)) * .95 + (t - gaussian_filter(t, 12)) * .35, -.0045, .0035); k = smooth(.12, .22, Y) * smooth(EYES - .10, EYES - .17, Y); leg = smooth(.95, .88, Y); d = gaussian_filter(d, 1.2) * (1 - leg) + gaussian_filter(np.clip(d, -.05, .05), 4.) * leg * smooth(.13, .20, Y) + d * leg * smooth(.20, .13, Y) + sharp * k
        d = level(gaussian_filter(d, .8)); names = sorted(W); np.savez(path, d=d, v=v, w=np.stack([W[b] for b in names], 1), names=names, joints=json.dumps({a: list(map(float, b)) for a, b in J.items()}))
    z = np.load(path); return Grid(z['d']), {a: np.array(b, np.float32) for a, b in json.loads(str(z['joints'])).items()}, z['v'], z['w'], list(z['names'])

if __name__ == '__main__':
    import time; t = time.time(); g, J, v, w, names = build(); print(round(time.time() - t, 1), 's'); [print(n, J['r-' + n].round(4)) for n in ('eye', 'clavicle', 'shoulder', 'elbow', 'hand', 'upper-leg', 'knee', 'ankle', 'foot-1', 'toe-2-1')]; [print(n, J[n].round(4)) for n in ('head', 'neck', 'pelvis', 'spine-1', 'spine-2', 'spine-3', 'spine-4')]
