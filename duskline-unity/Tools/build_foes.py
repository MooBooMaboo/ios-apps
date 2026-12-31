"""The Night Crew: everybody you fight, and what they carry. Writes Resources/Models/foe.bytes and Resources/Textures/foe_*.png.

    python Tools/build_foes.py                    everything (needs numpy, scipy, pillow and bpy; a few minutes the first time, for the cloth)
    python Tools/build_foes.py Runner Gunner      only these; the others keep what they had
    python Tools/build_foes.py gear               only what they carry

foe_people.py says who wears what. foe_cloth.py makes the bodies and lets their clothes fall on them, foe_paint.py turns that into one light skinned
mesh each, with a colour and a form texture; what they carry shares one pair. Webs and rotors are plain painted shapes: uv.x says which part of the outfit a point belongs to
(PARTS), uv.y how polished it is; FoeView picks the colours. Metres, +Y up, -Z forwards. Bones rest unturned."""
import os, subprocess, sys, tempfile
WHO = 'Runner Gunner Cutter Shield Spotter Loader helm gear'.split(); SIZE = 2048; HERE = os.path.dirname(os.path.abspath(__file__)); KEEP = os.path.join(tempfile.gettempdir(), 'duskline-foes'); PAINT = os.path.join(HERE, '..', 'Assets', 'Duskline', 'Resources', 'Textures')
os.makedirs(KEEP, exist_ok=True)

if len(sys.argv) > 2 and sys.argv[1] == '-one':                 # one of them, in a program of its own
    from foe_people import *
    who = sys.argv[2]; r = PEOPLE[who]().build(SIZE if who != 'helm' else SIZE // 2, os.path.join(KEEP, 'foe_' + who.lower())); np.savez(os.path.join(KEEP, who + '.npz'), v=r[0], n=r[1], t=r[2], uv=r[3], W=r[4], f=r[5]); sys.exit()
ask = sys.argv[1:] or WHO; todo = [w for w in WHO if w in ask or not os.path.exists(os.path.join(KEEP, w + '.npz'))]; busy = []
while todo or busy:                                             # three at a time: each of them keeps a few cores busy
    while todo and len(busy) < 3: w = todo.pop(0); busy.append((w, subprocess.Popen([sys.executable, os.path.abspath(__file__), '-one', w], stdout=subprocess.DEVNULL)))
    w, q = busy.pop(0)
    if q.wait(): sys.exit(w + ' failed')
    for k in ('albedo', 'normal'): open(os.path.join(PAINT, 'foe_%s_%s.png' % (w.lower(), k)), 'wb').write(open(os.path.join(KEEP, 'foe_%s_%s.png' % (w.lower(), k)), 'rb').read())
    print(w, 'done', flush=True)

from foe_cloth import *
PARTS = 'mask skin coat legs boots gloves vest accent metal dark glow web'.split(); P = {n: i for i, n in enumerate(PARTS)}

# --- simple shapes ------------------------------------------------------------------------------------------------------
class Kit:
    """Triangles with a part, a polish and a bone each. Hard edges where shapes ask for them."""
    def __init__(k): k.v, k.n, k.uv, k.W, k.f = [], [], [], [], []; k.count = 0
    def add(k, v, f, part, bone=None, W=None, shine=.1, flat=False, n=None):
        v = np.asarray(v, float); f = np.asarray(f); part = np.broadcast_to([P[part]] if isinstance(part, str) else part, len(f))
        if n is None: n = normals(v, f)
        if W is None: W = np.zeros((len(v), len(BONES))); W[:, B[bone or 'hips']] = 1
        shine = np.broadcast_to(np.asarray(shine, float), len(f))
        for q in np.unique(part):                             # parts share no points: their colours must not run
            g = f[part == q]; s = shine[part == q][0]
            if flat: i = g.reshape(-1); vv, ww = v[i], W[i]; g = np.arange(len(i)).reshape(-1, 3); nn = np.repeat(unit(np.cross(vv[1::3] - vv[::3], vv[2::3] - vv[::3])), 3, 0)
            else: i, g = np.unique(g, return_inverse=True); g = g.reshape(-1, 3); vv, nn, ww = v[i], n[i], W[i]
            k.v.append(vv); k.n.append(nn); k.W.append(ww); k.uv.append(np.tile([(q + .5) / 16, s], (len(vv), 1))); k.f.append(g + k.count); k.count += len(vv)
    def box(k, c, size, part, bone=None, turn=(0, 0, 0), shine=.1, taper=1.):
        s = np.array(size) / 2; v = np.array([[x, y, z] for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)], float); v[:, [0, 2]] *= np.where(v[:, 1:2] > 0, taper, 1); v *= s
        q = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]; f = [t for a, b, c_, d in q for t in ((a, b, c_), (a, c_, d))]
        k.add(Rotation.from_euler('xyz', turn).apply(v) + c, f, part, bone, shine=shine, flat=True)
    def rod(k, a, b, ra, rb, part, bone=None, sides=10, shine=.2, caps=True):
        a, b = V(*a), V(*b); d = unit(b - a); u = unit(np.cross(d, V(.3, .1, 1) if abs(d[2]) < .9 else V(1, 0, 0))); w = np.cross(d, u); t = np.arange(sides) * 2 * np.pi / sides
        ring = np.cos(t)[:, None] * u + np.sin(t)[:, None] * w; v = np.concatenate([a + ring * ra, b + ring * rb]); i = np.arange(sides); j = (i + 1) % sides
        k.add(v, np.concatenate([np.stack([i, j, j + sides], 1), np.stack([i, j + sides, i + sides], 1)]), part, bone, shine=shine, n=np.concatenate([ring, ring]))
        if caps:
            for c, r, g in ((a, ra, -1), (b, rb, 1)):
                if r > .002: fan = np.stack([np.full(sides, sides), i, j][::1], 1); k.add(np.concatenate([c + ring * r, [c]]), fan if g > 0 else fan[:, ::-1], part, bone, shine=shine, n=np.tile(d * g, (sides + 1, 1)))
    def ball(k, c, size, part, bone=None, turn=(0, 0, 0), shine=.1, rings=7, sides=10, power=1.):
        t = np.linspace(0, np.pi, rings + 1)[1:-1]; a = np.arange(sides) * 2 * np.pi / sides
        v = [[0, 1, 0]] + [[np.sin(q) * np.cos(s), np.cos(q), np.sin(q) * np.sin(s)] for q in t for s in a] + [[0, -1, 0]]; v = np.array(v); v = np.sign(v) * abs(v) ** power
        f = [(0, 1 + (i + 1) % sides, 1 + i) for i in range(sides)]; m = len(v) - 1; last = 1 + (rings - 2) * sides
        for r in range(rings - 2):
            for i in range(sides): p, q = 1 + r * sides + i, 1 + r * sides + (i + 1) % sides; f += [(p, q, q + sides), (p, q + sides, p + sides)]
        f += [(m, last + i, last + (i + 1) % sides) for i in range(sides)]
        k.add(Rotation.from_euler('xyz', turn).apply(v * size) + c, f, part, bone, shine=shine)
    def done(k): return tuple(np.concatenate(q) for q in (k.v, k.n, k.uv, k.W, k.f))

# --- the plain things -----------------------------------------------------------------------------------------------------
def rotor(): k = Kit(); [k.box((s * .065, 0, 0), (.125, .004, .020), 'dark', turn=(s * .16, 0, 0)) for s in (-1, 1)]; k.rod((0, -.006, 0), (0, .010, 0), .012, .008, 'metal', None, 8); return k
def coil(rx, rz, y0, y1, turns, r=.013, seed=1):
    """Web wound round somebody."""
    k = Kit(); q = np.random.default_rng(seed)
    for _ in range(3):
        a = np.linspace(0, turns * 2 * np.pi, turns * 14) + q.uniform(0, 6); y = np.linspace(y0, y1, len(a)) + .03 * np.sin(a * 1.0 + q.uniform(0, 6)); s = 1 + .03 * np.sin(a * 2.3); p = np.stack([np.cos(a) * rx * s, y, np.sin(a) * rz * s], 1)
        d = unit(np.gradient(p, axis=0)); u = unit(np.stack([np.cos(a) / rx, a * 0, np.sin(a) / rz], 1)); w = np.cross(d, u); c = np.arange(4) * np.pi / 2; ring = np.cos(c)[None, :, None] * u[:, None] + np.sin(c)[None, :, None] * w[:, None] * 1.6
        i = np.arange((len(a) - 1) * 4); j = i - i % 4 + (i + 1) % 4; f = np.concatenate([np.stack([i, j, j + 4], 1), np.stack([i, j + 4, i + 4], 1)]); v = (p[:, None] + ring * r).reshape(-1, 3)
        if np.sum(np.cross(v[f[0, 1]] - v[f[0, 0]], v[f[0, 2]] - v[f[0, 0]]) * ring.reshape(-1, 3)[f[0, 0]]) < 0: f = f[:, ::-1]
        k.add(v, f, 'web', shine=.25, n=unit(ring.reshape(-1, 3)))
    return k
# --- write it --------------------------------------------------------------------------------------------------------------
def shade(v, n, f):
    """How much sky a point sees past the thing itself."""
    tree = BVHTree.FromPolygons(v.tolist(), f.tolist()); r = np.random.default_rng(5); d = unit(r.normal(size=(40, 3))); o = np.zeros(len(v))
    for i in range(len(v)):
        up = d[d @ n[i] > .1]; o[i] = np.mean([tree.ray_cast(Vector(v[i] + n[i] * .006), Vector(q), .35)[0] is None for q in up]) if len(up) else 1
    return .35 + .65 * o
def word(s): return bytes([len(s)]) + s.encode()
def mesh(name, v, n, t, uv, ao, f, W=None):
    out = word(name) + struct.pack('<3i', len(v), f.size, W is not None) + f[:, ::-1].astype('<i4').tobytes()          # clockwise, as the game's other models are
    for a in (v, n, t, uv, ao): out += a.astype('<f4').tobytes()
    if W is not None: j = np.argsort(-W, 1)[:, :4]; w = np.take_along_axis(W, j, 1); w /= w.sum(1, keepdims=True); out += j.astype('u1').tobytes() + w.astype('<f4').tobytes()
    print('%-8s %5d points %5d triangles' % (name, len(v), len(f))); return out
def person(name):
    z = np.load(os.path.join(KEEP, name + '.npz')); own = name == 'helm'; v = z['v'] - (REST['head'] if own else 0); return mesh(name, v, z['n'], z['t'], z['uv'], np.ones(len(v)), z['f'], None if own else z['W'])          # the helmet sits on the head's joint
def carried(z, i):
    """One thing out of the picture they share."""
    from foe_people import CARRY, SPOT
    on = np.round(z['v'][:, 0] / 3).astype(int) == i; new = np.cumsum(on) - 1; f = z['f'][on[z['f'][:, 0]]]; return mesh(CARRY[i], z['v'][on] - SPOT(i), z['n'][on], z['t'][on], z['uv'][on], np.ones(on.sum()), new[f])
def thing(name, k): v, n, uv, W, f = k.done(); return mesh(name, v, n, np.tile([1., 0, 0, 1], (len(v), 1)), uv, shade(v, n, f), f)

plain = dict(rotor=rotor, bound=lambda: coil(.285, .205, .98, 1.38, 3), hobble=lambda: coil(.150, .115, .24, .46, 3, seed=2))
data = struct.pack('<2i', 827020100, len(BONES)) + b''.join(word(n) + struct.pack('<i3f4f', -1, *REST[n], 0, 0, 0, 1) for n in BONES) + struct.pack('<i', len(WHO) - 1 + 6 + len(plain))
box = np.load(os.path.join(KEEP, 'gear.npz')); data += b''.join(person(n) for n in WHO if n != 'gear') + b''.join(carried(box, i) for i in range(6)) + b''.join(thing(n, g()) for n, g in plain.items())
out = os.path.join(MODELS, 'foe.bytes'); open(out, 'wb').write(data); print(os.path.normpath(out), len(data))
