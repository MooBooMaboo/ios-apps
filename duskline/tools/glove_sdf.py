"""The glove as a signed distance field: anatomy, sculpted detail and armour plates.

Right hand, metres, WebXR grip space: +X is the back of the hand, -Y the fingers, -Z the thumb.
Joint positions follow the MIT-licensed WebXR generic-hand; everything else is built here."""
import numpy as np

V = lambda *a: np.array(a, np.float32)
FINGERS = ['index', 'middle', 'ring', 'pinky', 'thumb']
J = {  # base, knuckle, middle joint, end joint, tip
    'index':  [V(.032, .027, -.001), V(.032, -.033, -.0145), V(.0295, -.078, -.0135), V(.0265, -.102, -.0125), V(.0262, -.1165, -.0110)],
    'middle': [V(.033, .027, .006), V(.0365, -.036, .0070), V(.0325, -.082, .0120), V(.0293, -.110, .0152), V(.0288, -.1255, .0168)],
    'ring':   [V(.033, .029, .017), V(.0330, -.029, .0272), V(.0285, -.071, .0362), V(.0253, -.096, .0420), V(.0243, -.1110, .0454)],
    'pinky':  [V(.030, .022, .032), V(.0255, -.018, .0445), V(.0212, -.052, .0530), V(.0184, -.071, .0585), V(.0172, -.0845, .0622)],
    'thumb':  [V(.020, .026, -.016), V(.0050, -.003, -.0360), V(-.0050, -.027, -.0580), V(-.0050, -.027, -.0580), V(-.0125, -.0420, -.0745)],
}
THUMB = [V(.020, .020, -.019), V(.0050, -.003, -.0360), V(-.0050, -.027, -.0580), V(-.0120, -.0415, -.0735)]
R = {'index': (.0104, .0099, .0090, .0080), 'middle': (.0106, .0101, .0092, .0081), 'ring': (.0102, .0097, .0088, .0077), 'pinky': (.0091, .0084, .0077, .0068)}
THUMB_R = (.0150, .0124, .0114, .0093)
unit = lambda v: v / (np.linalg.norm(v, axis=-1, keepdims=True) + 1e-9)
THUMB_PAD = unit(V(-.79, -.23, .57))
smooth = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
gauss = lambda x, w: np.exp(-(x / w) ** 2)


def cone(p, a, b, ra, rb):
    ab = b - a
    t = np.clip(((p - a) @ ab) / (ab @ ab), 0, 1)
    return np.linalg.norm(p - a - t[:, None] * ab, axis=1) - (ra + (rb - ra) * t)

def smin(a, b, k):
    h = np.maximum(k - np.abs(a - b), 0) / k
    return np.minimum(a, b) - h * h * h * k / 6

def smax(a, b, k): return -smin(-a, -b, k)

def ellipsoid(p, c, r):
    q = (p - c) / r; k0 = np.linalg.norm(q, axis=1); k1 = np.linalg.norm(q / r, axis=1)
    return k0 * (k0 - 1) / (k1 + 1e-6)

def finger(p, f):
    _, a, b, c, t = J[f]; r = R[f]; X = V(1, 0, 0)
    d = smin(cone(p, a, b, r[0], r[1]), cone(p, b, c, r[1], r[2]), .0025)
    d = smin(d, cone(p, c, t, r[2], r[3]), .0025)
    # Finger pads: soft bellies on the palm side of each bone; slim waists stay at the joints.
    for u, v, k in ((a, b, .92), (b, c, .90), (c, t, .92)):
        d = smin(d, cone(p, u + (v - u) * .30 - X * .0021, u + (v - u) * .72 - X * .0021, r[1] * k, r[2] * k), .0035)
    for j, k in ((b, r[1]), (c, r[2])):
        d = smin(d, np.linalg.norm(p - j - X * .0014, axis=1) - k * .93, .004)
    return d

def body(p):
    """The smooth gloved hand, before any surface detail."""
    X = V(1, 0, 0)
    fingers = finger(p, 'index')
    for f in ('middle', 'ring', 'pinky'): fingers = smin(fingers, finger(p, f), .0022)
    m = None
    for f, r0, r1 in (('index', .0135, .0118), ('middle', .0135, .0122), ('ring', .0132, .0116), ('pinky', .0125, .0106)):
        d = cone(p, J[f][0] - X * .003, J[f][1] - X * .0012, r0, r1)
        m = d if m is None else smin(m, d, .010)
    m = smin(m, ellipsoid(p, V(.0225, .004, .017), V(.0125, .043, .034)), .010)
    m = smin(m, cone(p, V(.0185, .036, .026), V(.0165, -.010, .0415), .0135, .0105), .010)       # heel, little-finger side
    m = smin(m, cone(p, V(.0140, -.017, -.004), V(.0140, -.012, .036), .0080, .0075), .010)      # pads under the knuckles
    q = (p - V(.0355, .066, .0095)) * V(1, 1, .72)
    wrist = smax(np.hypot(q[:, 0], q[:, 2]) - .0192, np.abs(q[:, 1]) - .034, .006)
    m = smin(m, wrist, .016)
    c, k, e, t = THUMB; r = THUMB_R
    th = smin(cone(p, c, k, r[0], r[1]), cone(p, k, e, r[1], r[2]), .004)
    th = smin(th, cone(p, e, t, r[2], r[3]), .003)
    th = smin(th, cone(p, e + (t - e) * .25 + THUMB_PAD * .0022, e + (t - e) * .8 + THUMB_PAD * .0022, r[2] * .93, r[3] * .98), .004)
    th = smin(th, cone(p, V(.0170, .036, -.003), V(.0095, .003, -.0270), .0150, .0135), .009)    # ball of the thumb
    web = cone(p, V(.0150, .004, -.0235), V(.0235, -.0205, -.0165), .0068, .0060)
    th = smin(th, web, .014)
    return smin(smin(m, th, .012), fingers, .0062)

def normal(p, f=body, e=2e-4):
    g = np.stack([f(p + V(*(e if i == k else 0 for i in range(3)))) - f(p - V(*(e if i == k else 0 for i in range(3)))) for k in range(3)], 1)
    return unit(g)

def chain(p, f):
    """Along-finger coordinate from the knuckle, distance to the bone, and the joint stations."""
    pts = (THUMB if f == 'thumb' else J[f][1:])
    s0, best, bs = 0., None, None; st = [0.]
    for a, b in zip(pts[:-1], pts[1:]):
        ab = b - a; L = np.linalg.norm(ab); t = ((p - a) @ ab) / (L * L)
        lo = -9 if s0 == 0 else 0
        t = np.clip(t, lo, 1.4 if b is pts[-1] else 1)
        d = np.linalg.norm(p - a - np.clip(t, 0, 1)[:, None] * ab, axis=1)
        if best is None: best, bs = d, s0 + t * L
        else: m = d < best; best = np.where(m, d, best); bs = np.where(m, s0 + t * L, bs)
        s0 += L; st.append(s0)
    return bs, best, st

def noise(p, scale, seed=0):
    r = np.random.RandomState(seed); q = p / scale; out = 0.
    for _ in range(5): k = unit(r.randn(3).astype(np.float32)) * r.uniform(.7, 1.6); out = out + np.sin(q @ k * 6.28 + r.uniform(0, 6.28) + 1.3 * np.sin(q @ np.roll(k, 1) * 4.1))
    return out / 5

# Colours are linear albedo.
KNIT, GUSSET, GRIP, RUBBER = V(.085, .040, .125), V(.300, .105, .215), V(.050, .078, .100), V(.030, .028, .042)
BONE, BONE_DARK, GUN, BRASS = V(.700, .600, .480), V(.330, .260, .240), V(.090, .085, .115), V(.560, .330, .130)

def detail(p, n):
    """Height in metres, albedo and (roughness, metal, glow) for points on the smooth glove."""
    N = len(p); h = np.zeros(N, np.float32)
    ch = {f: chain(p, f) for f in FINGERS}
    names = ['index', 'middle', 'ring', 'pinky']
    D = np.stack([ch[f][1] - R[f][0] * .1 for f in names], 1); fi = D.argmin(1)
    s = np.stack([ch[f][0] for f in names], 1)[np.arange(N), fi]
    st = np.array([ch[f][2] for f in names])[fi]
    is_thumb = smooth(.004, -.004, ch['thumb'][1] - np.minimum(D.min(1), .05)) * smooth(-.006, .006, ch['thumb'][0] - .012)
    ts, tst = ch['thumb'][0], ch['thumb'][2]
    out = unit(V(1, 0, 0)[None] * (1 - is_thumb[:, None]) - THUMB_PAD[None] * is_thumb[:, None])
    th = np.arccos(np.clip((n * out).sum(1), -1, 1))
    inner = smooth(-.0260, -.0205, p[:, 1]) * smooth(.050, .044, p[:, 1]) * smooth(-.0215, -.0160, p[:, 2]) * smooth(.0445, .0390, p[:, 2]) * smooth(.0215, .0165, p[:, 0])
    th = np.maximum(th, inner * 2.5); arc = (th - 1.80) * .0098            # signed distance to the side seam
    on_finger = np.where(is_thumb > .5, ts > tst[1] - .004, (s > .010))
    along = np.where(is_thumb > .5, ts, np.where(s > 0, s, -p[:, 1]))
    J1 = np.where(is_thumb > .5, tst[1], st[:, 1]); J2 = np.where(is_thumb > .5, tst[2], st[:, 2]); end = np.where(is_thumb > .5, tst[3], st[:, 3])
    dorsal, palmar = smooth(.0004, -.0004, arc), smooth(.0020, .0028, arc)
    gus = (1 - dorsal) * (1 - palmar)

    col = KNIT[None] * dorsal[:, None] + GUSSET[None] * gus[:, None] + GRIP[None] * palmar[:, None]
    rough = .86 * dorsal + .80 * gus + .62 * palmar; metal = np.zeros(N); glow = np.zeros(N)

    # Seams: two piped edges with a row of stitches on the cloth side
    for e in (0., .0024): h -= .00030 * gauss(arc - e, .00032)
    dash = smooth(-.25, .1, np.sin(along * 6.283 / .0026)); row = gauss(arc + .0013, .00034) * dash
    h += .00026 * row; col = col * (1 - row[:, None] * .8) + V(.62, .42, .40)[None] * row[:, None] * .8

    # Stretch ribs over every joint, on the back
    for j, reach in ((J1, .0068), (J2, .0056)):
        w = smooth(reach, reach * .72, np.abs(along - j)) * dorsal * on_finger * smooth(1.62, 1.38, th)
        rib = np.cos((along - j) * 6.283 / .0021)
        h += w * (.00034 * rib - .0001); col = col * (1 - (w * (.30 - .30 * rib))[:, None])
    # Creases on the palm side of every joint
    for j in (J1, J2, np.where(is_thumb > .5, 9., .0065)):
        for o in (-.0009, .0009): h -= .00042 * gauss(along - j - o, .00045) * palmar * on_finger
    # Padded finger bellies with moulded grip dots
    q = np.stack([p[:, 1] * 1000 / 2.1, (p[:, 2] + p[:, 0] * .4) * 1000 / 2.1], 1); q[:, 1] += .5 * np.floor(q[:, 0]) % 1
    dot = smooth(.40, .24, np.linalg.norm(q - np.floor(q) - .5, axis=1))
    belly = np.zeros(N)
    for a, b in ((np.where(is_thumb > .5, 9., .0095), J1 - .0035), (J1 + .0035, J2 - .0030)):
        belly = np.maximum(belly, smooth(0, .0011, along - a) * smooth(0, .0011, b - along))
    belly = belly * smooth(.0046, .0058, arc) * on_finger
    # Palm cushions
    y, z = p[:, 1], p[:, 2]; pal = palmar * (~on_finger)
    def cushion(cy, cz, ry, rz, a, e=.0012):
        dy, dz = y - cy, z - cz; u, v = dy * np.cos(a) + dz * np.sin(a), -dy * np.sin(a) + dz * np.cos(a)
        d = (np.sqrt((u / ry) ** 2 + (v / rz) ** 2) - 1) * min(ry, rz); return smooth(0, -e, d)
    pads = np.maximum.reduce([cushion(-.0145, .000, .0085, .0125, 0), cushion(-.0135, .0255, .0085, .0115, .12), cushion(.0140, .0385, .0250, .0110, -.12), cushion(.0205, -.0090, .0215, .0125, .62)]) * pal
    cush = np.maximum(belly, pads)
    h += .00075 * cush + .00022 * dot * cush
    col = col * (1 - cush[:, None]) + (V(.070, .115, .140)[None] * (1 - dot[:, None]) + V(.125, .205, .235)[None] * dot[:, None]) * cush[:, None]
    rough = rough * (1 - cush) + .55 * cush
    h -= .00030 * gauss(np.abs(smooth(0, 1, cush) - .5), .22) * (cush > .02) * .5

    # Moulded rubber fingertips: raised lip, tread on the pad
    cut = J2 + (end - J2) * .40; tip = smooth(0, .0006, along - cut) * on_finger
    h += tip * .00045 - .00035 * gauss(along - cut + .0005, .0004) * on_finger
    tread = tip * smooth(1.75, 2.05, th) * smooth(.0010, .0024, along - cut)
    h -= .00032 * tread * smooth(.25, .75, .5 + .5 * np.cos((along - cut) * 6.283 / .0019 + 2.2 * np.cos(th * 2)))
    col = col * (1 - tip[:, None]) + RUBBER[None] * tip[:, None]; rough = rough * (1 - tip) + .48 * tip
    band = gauss(along - cut - .0016, .00050) * smooth(1.75, 1.6, th) * on_finger                 # lit band
    h -= band * .0002; glow = np.maximum(glow, smooth(.45, .8, band))

    # Cloth folds where the glove bunches: thumb web, between knuckles, wrist
    fold = noise(p * V(1, 2.4, 1), .013, 3)
    bunch = np.maximum.reduce([gauss(np.linalg.norm(p - V(.018, -.002, -.026), axis=1), .015), gauss(y - .052, .013), .45 * gauss(y + .020, .012) * dorsal * (~on_finger)])
    h += bunch * .00055 * fold; h += .00012 * noise(p, .006, 5) * (1 - tip)
    col = col * (1 + .10 * noise(p, .02, 8)[:, None])
    # Knit: offset rows of small loops
    kv = (z + .30 * y) * 6.283 / .00125; ku = (y - .3 * z) * 6.283 / .00170
    knit = np.abs(np.sin(kv * .5)) * (.75 + .25 * np.cos(ku + 2.4 * np.abs(np.sin(kv * .5)))); cloth = np.maximum(dorsal, gus) * (1 - tip)
    h += cloth * .000060 * knit; col = col * (1 - (cloth * (.34 - .40 * knit))[:, None])
    # Wrist strap
    strap = smooth(.0066, .0058, np.abs(y - .0545)); h += .0011 * strap
    h -= .00028 * gauss(np.abs(y - .0545) - .0046, .00035)
    col = col * (1 - strap[:, None]) + V(.150, .070, .135)[None] * strap[:, None]; rough = rough * (1 - strap) + .70 * strap
    return h, np.clip(col, 0, 1), np.stack([rough, metal, glow], 1).astype(np.float32)


# --- armour ------------------------------------------------------------------------------
def poly(q, pts):
    """2-D signed distance to a polygon."""
    pts = np.asarray(pts, np.float32); d = np.full(len(q), 1e9, np.float32); s = np.ones(len(q), np.float32)
    for i in range(len(pts)):
        a, b = pts[i], pts[i - 1]; e = b - a; w = q - a
        k = w - e * np.clip((w @ e) / (e @ e), 0, 1)[:, None]; d = np.minimum(d, (k * k).sum(1))
        c = np.stack([q[:, 1] >= a[1], q[:, 1] < b[1], e[0] * w[:, 1] > e[1] * w[:, 0]])
        s = np.where(c.all(0) | (~c).all(0), -s, s)
    return s * np.sqrt(d)

class Plate:
    """A shell that follows the glove: outline in local (across, along), lifted by gap, thick."""
    def __init__(s, name, bone, o, along, up, lo, hi, field, step=.00030): s.name, s.bone, s.o, s.lo, s.hi, s.field, s.step = name, bone, o, lo, hi, field, step; s.y = unit(along); s.z = unit(up - s.y * (up @ s.y)); s.x = np.cross(s.y, s.z)
    def local(s, p): d = p - s.o; return np.stack([d @ s.x, d @ s.y, d @ s.z], 1)

def rivet(q, c, r=.00105):
    d = np.linalg.norm(q - np.asarray(c, np.float32), axis=1); return d - r

def plates():
    out = []
    def finger_plate(f, k, bone):
        a, b = J[f][k], J[f][k + 1]; L = np.linalg.norm(b - a); r = R[f][k - 1]; g = r / .0103
        t = .53 if k == 1 else .52; o = a + (b - a) * t; hl = L * (.285 if k == 1 else .245); w = .0074 * g if k == 1 else .0066 * g
        outline = [(-w * .52, -hl), (w * .52, -hl), (w, -hl * .52), (w * .90, hl * .62), (w * .40, hl), (-w * .40, hl), (-w * .90, hl * .62), (-w, -hl * .52)]
        inner = [(x * .60, y * .66 - hl * .03) for x, y in outline]
        def field(p, q, B):
            ax = np.arctan2(q[:, 0], q[:, 2] + 1e-6) * r; uv = np.stack([ax, q[:, 1]], 1)
            e, i = poly(uv, outline), poly(uv, inner)
            lift = .0021 + .0007 * smooth(.0004, -.0010, i)                                       # raised centre panel
            d = smax(smax(B - lift, .0003 - B, .0003), e, .0011)
            d = np.maximum(d, -(np.abs(i - .0005) - .00022 + np.maximum(0, lift - .0009 - B) * 3))   # panel line
            slot = np.hypot(np.maximum(np.abs(uv[:, 1] + hl * .04) - hl * .26, 0), uv[:, 0]) - .00072 if k == 1 else np.full(len(q), 1.)
            d = np.maximum(d, -np.maximum(slot, .0021 - B))
            screws = np.minimum(rivet(uv, (0, hl * .80), .00078), rivet(uv, (0, -hl * .80), .00078))
            d = np.maximum(d, -np.maximum(np.abs(screws) - .00016, .0014 - B))
            col = np.where((screws < 0)[:, None], BRASS, np.where((i < .0002)[:, None], BONE, BONE * .92)); mrg = np.tile(V(.40, 0, 0), (len(q), 1))
            mrg[screws < 0] = (.32, 1, 0); lit = (slot < .0002) & (B < .0024); mrg[lit] = (.4, 0, 1); col = np.where((np.abs(i - .0005) < .0003)[:, None] & (B < .0022)[:, None], BONE_DARK * .4, col)
            return d, col, mrg
        out.append(Plate(f'{f}{k}', bone, o, b - a, V(1, 0, 0), V(-.0125, -hl - .002, .002), V(.0125, hl + .002, .0145), field))
    for f in ('index', 'middle', 'ring', 'pinky'):
        finger_plate(f, 1, f + '_1'); finger_plate(f, 2, f + '_2')
        a, b = J[f][1], J[f][2]; g = R[f][0] / .0104
        def knuckle(p, q, B, g=g):
            r = .0080 * g; uv = q[:, :2]; hexa = np.maximum(np.abs(uv[:, 0]) * .866 + np.abs(uv[:, 1]) * .5, np.abs(uv[:, 1])) - r
            dome = .0030 + .0012 * np.sqrt(np.maximum(0, 1 - (uv ** 2).sum(1) / (r * 1.25) ** 2))
            d = smax(smax(B - dome, .0002 - B, .0003), hexa, .0016); rad = np.linalg.norm(uv, axis=1)
            d = np.maximum(d, -np.maximum(np.abs(rad - .0044 * g) - .00026, .0022 - B))
            d = np.maximum(d, -np.maximum(rad - .0021 * g, .0030 - B))
            col = np.where((rad < .0044 * g)[:, None], GUN, BONE); mrg = np.tile(V(.40, 0, 0), (len(q), 1)); mrg[rad < .0044 * g] = (.36, .9, 0); ring = (rad > .0021 * g) & (rad < .0030 * g); col[ring] = BRASS; mrg[ring] = (.30, 1, 0)
            return d, col, mrg
        out.append(Plate(f + '_k', f + '_1h', a + V(0, .0005, 0), b - a, V(1, 0, 0), V(-.0105, -.0105, .003), V(.0105, .0105, .0170), knuckle))
    # Thumb plate
    a, b = THUMB[1], THUMB[2]
    def thumb(p, q, B):
        r = .0118; uv = np.stack([np.arctan2(q[:, 0], q[:, 2]) * r, q[:, 1]], 1); w, hl = .0082, .0098
        o = [(-w * .5, -hl), (w * .5, -hl), (w, -hl * .4), (w * .86, hl * .6), (w * .4, hl), (-w * .4, hl), (-w * .86, hl * .6), (-w, -hl * .4)]; i = poly(uv, [(x * .6, y * .62) for x, y in o])
        lift = .0021 + .0008 * smooth(.0004, -.0010, i); d = smax(smax(B - lift, .0003 - B, .0003), poly(uv, o), .0011)
        d = np.maximum(d, -(np.abs(i - .0005) - .00022 + np.maximum(0, lift - .0009 - B) * 3)); sc = np.minimum(rivet(uv, (0, .0078)), rivet(uv, (0, -.0078))); d = np.maximum(d, -np.maximum(np.abs(sc) - .00017, .0014 - B))
        col = np.where((sc < 0)[:, None], BRASS, BONE); mrg = np.tile(V(.40, 0, 0), (len(q), 1)); mrg[sc < 0] = (.32, 1, 0); return d, col, mrg
    out.append(Plate('thumb1', 'thumb_1', a + (b - a) * .54, b - a, -THUMB_PAD, V(-.013, -.013, .002), V(.013, .013, .0165), thumb))
    # Shield on the back of the hand: two layers, three light channels, vents, five screws
    outer = [(-.0135, -.0215), (.0125, -.0215), (.0205, -.0120), (.0225, .0035), (.0150, .0190), (.0075, .0235), (-.0085, .0235), (-.0165, .0180), (-.0225, .0020), (-.0205, -.0120)]
    top = [(-.0098, -.0165), (.0088, -.0165), (.0150, -.0085), (.0158, .0025), (.0098, .0140), (.0046, .0178), (-.0056, .0178), (-.0112, .0130), (-.0162, .0014), (-.0152, -.0085)]
    def shield(p, q, B):
        uv = q[:, :2]; e, i = poly(uv, outer), poly(uv, top); lift = .0024 + .0019 * smooth(.0006, -.0011, i)
        d = smax(smax(B - lift, .0003 - B, .0003), e, .0014)
        d = np.maximum(d, -np.maximum(np.abs(i - .0021) - .00026, .0013 - B))
        lamp = np.full(len(q), 1.)
        for c, a, l in ((-.0070, -.20, .0062), (0, 0, .0092), (.0070, .20, .0062)):
            x, y = uv[:, 0] - c * (1 - .2 * 0), uv[:, 1] + .0015; u, v = x * np.cos(a) - y * np.sin(a), x * np.sin(a) + y * np.cos(a)
            lamp = np.minimum(lamp, np.hypot(np.maximum(np.abs(v) - l, 0), u) - .00125)
        d = np.maximum(d, -np.maximum(lamp - .0006, .0036 - B)); d = np.maximum(d, -np.maximum(lamp, .0031 - B))
        vent = np.full(len(q), 1.)
        for k in range(4): vent = np.minimum(vent, np.maximum(np.abs(uv[:, 0]) - .0044 + k * .0006, np.abs(uv[:, 1] - .0125 - k * .0013) - .00036))
        d = np.maximum(d, -np.maximum(vent, .0028 - B))
        sc = np.minimum.reduce([rivet(uv, c, .0013) for c in ((-.0186, -.0080), (.0186, -.0080), (-.0150, .0150), (.0140, .0150))])
        d = np.maximum(d, -np.maximum(np.abs(sc) - .00020, .0012 - B)); d = np.maximum(d, -np.maximum(np.maximum(np.abs(uv[:, 0] - np.round(uv[:, 0] / .0186) * .0186) - .00022, sc + .0003), .0019 - B))
        col = np.where((i < .0004)[:, None], BONE, BONE * .90); mrg = np.tile(V(.38, 0, 0), (len(q), 1))
        frame = (lamp < .0007) & (lamp > 0) & (B < .0044); col[frame] = GUN; mrg[frame] = (.4, .8, 0); lit = (lamp <= .0001) & (B < .0034); mrg[lit] = (.4, 0, 1)
        col[(np.abs(i - .0021) < .0003) & (B < .0020)] = BONE_DARK * .4; col[(vent < .0002) & (B < .0040)] = GUN * .5; col[sc < 0] = BRASS; mrg[sc < 0] = (.30, 1, 0)
        return d, col, mrg
    out.append(Plate('shield', 'hand', V(.0335, .0005, .0125), V(-.004, -1, .10), V(1, .04, .02), V(-.025, -.025, .001), V(.025, .026, .026), shield, .00038))
    return out

# --- skinning -----------------------------------------------------------------------------
WRIST = V(.0362, .052, .0095)
BONES = ['hand', 'cuff'] + [f'{f}_{k}{h}' for f in ('index', 'middle', 'ring', 'pinky', 'thumb') for k in (1, 2, 3) for h in ('', 'h')]

def joints(f): return THUMB if f == 'thumb' else J[f][1:]

def weights(p):
    """Each joint has a half-turn helper bone, so knuckles keep their volume when they bend."""
    W = np.zeros((len(p), len(BONES)), np.float32); own = []
    fs = ['index', 'middle', 'ring', 'pinky', 'thumb']; ch = [chain(p, f) for f in fs]
    d = np.stack([c[1] / (THUMB_R[1] if f == 'thumb' else R[f][0]) for c, f in zip(ch, fs)], 1)
    share = np.exp(-(d - d.min(1, keepdims=True)) * 9); share[:, 4] *= .002 + smooth(.0385, .0270, p[:, 0])      # the thumb never drags the back of the hand
    share /= share.sum(1, keepdims=True)
    hand = np.zeros(len(p), np.float32)
    for i, f in enumerate(fs):
        s, _, st = ch[i]; m = share[:, i]
        for k in (1, 2, 3):
            r = (.0125 if f == 'thumb' else .0095) if k == 1 else .0068; r *= 1.0 if f != 'pinky' else .86
            t = np.clip((s - st[k - 1]) / r, -1, 1); t = np.sin(t * np.pi / 2) * .5 + t * .5
            before, half, after = np.maximum(-t, 0), 1 - np.abs(t), np.maximum(t, 0)
            if k == 1: hand += m * before; W[:, BONES.index(f'{f}_1h')] += m * half; rest = m * after
            else: W[:, BONES.index(f'{f}_{k-1}')] += rest * before; W[:, BONES.index(f'{f}_{k}h')] += rest * half; rest = rest * after
        W[:, BONES.index(f'{f}_3')] += rest
    W[:, 0] += hand
    # The cuff follows the forearm, so the wrist bends like cloth
    k = smooth(.038, .066, p[:, 1])[:, None]; W *= 1 - k; W[:, 1] += k[:, 0]
    # Four strongest, normalised
    cut = np.sort(W, 1)[:, -4][:, None]; W = np.where(W >= cut, W, 0); return W / W.sum(1, keepdims=True)
