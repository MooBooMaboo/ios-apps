"""The hero's own suit: teal stretch cloth, chalk-white wraps, and orange cord wherever two colours meet."""
import numpy as np
from frames import *
import glove_sdf as G
TEAL, BONE, CORD, INK, GLASS = V(.008, .088, .092), V(.60, .60, .54), V(.70, .175, .018), V(.010, .012, .015), V(.95, .46, .06)
SOLE = V(.030, .034, .036); STEEL = V(.150, .165, .172)
VISOR = curve([(.0090, 1.6530), (.0200, 1.6400), (.0480, 1.6330), (.0760, 1.6400), (.1010, 1.6560), (.0980, 1.6690), (.0700, 1.6720), (.0360, 1.6690), (.0150, 1.6640)])
def eye2(p): return np.stack([np.arctan2(p[:, 0], -(p[:, 2] - HEAD[2])) * .088, p[:, 1]], 1)

def rope(s, l, w, pitch):
    """A laid rope: s from its middle, l along it. Height (0 to w), how deep in a groove, and whether it covers this point."""
    q = np.clip(s / w, -1, 1); a = l / pitch + .42 * q; f = np.abs(a - np.round(a)); on = smooth(1.0, .90, np.abs(s) / w)
    return w * np.sqrt(np.clip(1 - q * q, 0, 1)) * on, smooth(.16, .03, f) * on, on

def lines(p):
    """Below zero where the suit is white; and the cords: from the middle, along, half width."""
    x, y, z = p.T; u, r = on_arm(p); arm = (u > .06) & (r < .11) & (x > .19); ang = round_body(p); f, _ = boot(p); a, _ = round_arm(p); low = y < .60
    yoke = (1.243 + .80 * x + .012 * smooth(-.02, .05, z) - y) / 1.28; elbow = (.212 - u); top = np.where(arm, smax(-smax(-yoke, -elbow, .004), np.full(len(p), -1.), .001), yoke); shoe = (y - .345 - .016 * np.cos(f)) * .98
    d = np.where(low, shoe, np.where(y > 1.02, top, .05)); l = np.where(low, f * .050, np.where(arm & (np.abs(elbow) < np.abs(yoke)), a * .042, ang * .165)); s, w = d, np.where(low, .0050, .0056)
    for k in (-1, 0, 1): b = y - .990 - .010 * np.cos(ang) - k * .0112; near = (np.abs(b) < .0070) & ~arm & (x < .25); s, l, w = np.where(near, b, s), np.where(near, ang * .165 + k * .004, l), np.where(near, .0060, w)
    return d.astype(np.float32), s, l, w

def cloth(p, n):
    w = np.abs(n) ** 4; w /= w.sum(1, keepdims=True); k = 2 * np.pi / .0026
    return sum(w[:, i] * (np.cos(p[:, (i + 1) % 3] * k) * np.cos(p[:, (i + 2) % 3] * k) + .5 * np.cos((p[:, (i + 1) % 3] + p[:, (i + 2) % 3]) * k * .5)) for i in range(3))
def hook(q):
    """The badge, right half: a climber's hook with a coil of cord on its shaft."""
    ring = np.abs(np.hypot(q[:, 0], q[:, 1] - .0420) - .0095) - .0030; shaft = np.maximum(np.abs(q[:, 0]) - .0040, np.abs(q[:, 1] + .0040) - .0365); coil = np.minimum.reduce([stroke(q, (0, k - .0015), (.0088, k + .0015), .0027, .0027) for k in (.0230, .0165, .0100)])
    a = np.arctan2(q[:, 1] + .0060, q[:, 0] + 1e-6); t = np.clip((a + np.pi / 2) / (np.pi / 2), 0, 1); arm = np.where(a < 0, np.abs(np.hypot(q[:, 0], q[:, 1] + .0060) - .0360) - (.0052 - .0012 * t), 1.); tip = np.minimum(stroke(q, (.0360, -.0070), (.0400, .0170), .0040, .0004), stroke(q, (.0365, .0010), (.0255, -.0060), .0032, .0004))
    return np.minimum.reduce([ring, shaft, coil, arm, tip])

def bulk(p, part):
    """How far things stand off the skin: part of the mesh itself."""
    p = fold(p); x, y, z = p.T
    if part == 'mask': e = poly(eye2(p), VISOR); rim = .0034 * np.sqrt(np.clip(1 - ((e - .0036) / .0040) ** 2, 0, 1)); return np.where(z < .02, np.maximum(rim, (.0010 + .0016 * smooth(0, -.012, e)) * smooth(.0004, -.0004, e)), 0)
    ab = (z < 0) * smooth(1.030, 1.050, y) * smooth(1.225, 1.200, y); mid = smooth(.078, .060, x); _, s, _, w = lines(p)
    return ab * (-.0022 * gauss(x, .0065) - .0016 * mid * sum(gauss(y - k + .10 * x, .0060) for k in (1.092, 1.142, 1.192)) - .0016 * gauss(x - .070, .008)) + .0024 * smooth(.0125, .0105, y) + .0016 * np.sqrt(np.clip(1 - (s / w) ** 2, 0, 1))

def paint(p, n, part):
    """Relief too fine for the mesh, colour, and (roughness, metal, light)."""
    p = fold(p); x, y, z = p.T; N = len(p); weave = cloth(p, n); tone = 1 + .06 * noise(p, .045, 3) + .03 * noise(p, .012, 5) + .03 * weave; m = np.stack([.52 + .04 * weave, np.zeros(N), np.zeros(N)], 1); h = .000018 * weave
    if part == 'body': d, s, l, w = lines(p); k, g, on = rope(s, l, w, .0085)
    else:
        _, v = face(p); d = np.full(N, 1.); k, g, on = rope(np.where((z > -.142) & (y > 1.60), x, 1.), v, .0050 * smooth(-.142, -.110, z) + .0004, .0085)      # one braid from the brow over the top
    b = smooth(.0003, -.0003, d)[:, None]; col = (BONE[None] * b + TEAL[None] * (1 - b)) * tone[:, None]
    if part == 'body':                                                                                     # wraps: long flat turns of tape on the boots
        f, v = boot(p); a = v / .030 + f / (2 * np.pi); a -= np.floor(a); step = smooth(.0, .05, a) * (y < .345) * b[:, 0]; h += .00045 * a * step; col *= (1 - .45 * smooth(.05, 0, a) * (y < .345) * b[:, 0])[:, None]
        side = np.abs(f - np.pi / 2) * .070; pipe = smooth(.0042, .0036, side) * (y > .36) * (y < .955) * (x > .15); col = col * (1 - pipe[:, None]) + CORD[None] * pipe[:, None]; h += .0003 * smooth(.0046, .0030, side) * pipe
        e = np.where(z < 0, hook(np.stack([x, y - 1.340], 1) / 1.10) * 1.10, 1.); q = smooth(.0003, -.0003, e); col = col * (1 - q[:, None]) + INK[None] * q[:, None]; h += .0008 * smooth(.0004, -.0012, e)
    col = col * (1 - on[:, None]) + (CORD[None] * (1 - .72 * g)[:, None]) * on[:, None]; h = h + (.0006 * (1 - g) if part == 'body' else k * .35 * (1 - .5 * g)) * on; m[:, 0] += .14 * on
    if part == 'body': sole = smooth(.0128, .0118, y); lug = sole * smooth(.3, .6, np.sin(z * 6.283 / .011)) * smooth(-.4, -.8, n[:, 1]); h += .0012 * lug; col = col * (1 - sole[:, None]) + SOLE[None] * sole[:, None]; m[:, 0] = m[:, 0] * (1 - sole) + .8 * sole
    else:
        e = np.where(z < .02, poly(eye2(p), VISOR), 1.); lens, rim = smooth(.0002, -.0002, e), smooth(.0078, .0072, e) * smooth(-.0002, .0002, e); col = col * (1 - rim[:, None]) + INK[None] * rim[:, None]; fade = np.clip((y - 1.633) / .040, 0, 1); col = col * (1 - lens[:, None]) + (GLASS[None] * (.55 + .6 * fade[:, None])) * lens[:, None]; h = h * smooth(.0074, .0086, e); m[:, 0] = np.where(e < .0075, np.where(e < 0, .12, .36), m[:, 0])
        hem = smooth(.0030, .0022, COLLAR(p))[:, None]; col = col * (1 - hem) + INK[None] * hem
    return h.astype(np.float32), np.clip(col, 0, 1), m.astype(np.float32)

# --- hands ------------------------------------------------------------------------------------------------------
def glove(p, n):
    i, s, a, d = digit(p); N = len(p); w = np.abs(n) ** 4; w /= w.sum(1, keepdims=True); k = 2 * np.pi / .00115; weave = sum(w[:, j] * np.cos(p[:, (j + 1) % 3] * k) * np.cos(p[:, (j + 2) % 3] * k) for j in range(3)); palm = smooth(.25, -.35, n[:, 0]); finger = np.where(i == 4, s > .004, s > .0045)
    round_, y = np.arctan2(p[:, 2], p[:, 0] - .004), p[:, 1]; turn = y / .0135 + round_ / (2 * np.pi); f = turn - np.floor(turn); band = smooth(.0145, .0150, y) * smooth(.0705, .0700, y) * ~finger; ring = smooth(.0050, .0054, s) * smooth(.0196, .0192, s) * finger * (i != 4); ft = s / .0072; ft -= np.floor(ft); wrap = np.maximum(band, ring); lap = np.where(ring > band, ft, f)
    grip = palm * finger * smooth(.2, .7, np.cos(s * 2 * np.pi / .0032)) * (1 - wrap); h = .000014 * weave + .00032 * wrap * (.4 + lap) + .00022 * grip
    st = np.array([[np.linalg.norm(u - v) for u, v in zip(G.J[q][2:4], G.J[q][1:3])] if q != 'thumb' else [np.linalg.norm(G.THUMB[2] - G.THUMB[1]), 9] for q in G.FINGERS]); J1 = st[i, 0]; J2 = J1 + st[i, 1]
    for j in (J1, J2):
        for o in (-.0011, .0011): h -= .00030 * gauss(s - j - o, .0005) * palm * finger
    col = TEAL[None] * (1 + .06 * noise(p, .018, 8) + .03 * weave)[:, None]; col = col * (1 - .75 * grip)[:, None]; t = BONE[None] * (1 + .05 * noise(p, .010, 4) - .45 * smooth(.10, 0, lap))[:, None]; col = col * (1 - wrap[:, None]) + t * wrap[:, None]; edge = np.maximum(gauss(y - .0150, .0007), gauss(y - .0700, .0007)) * ~finger; col = col * (1 - .9 * edge[:, None]) + CORD[None] * .9 * edge[:, None]
    return h.astype(np.float32), np.clip(col, 0, 1), np.stack([.52 + .04 * weave + .12 * wrap + .15 * grip, np.zeros(N), np.zeros(N)], 1).astype(np.float32)

def sleeve(a, y, R):
    """Colour and relief of the forearm: a goes round it, y along it."""
    t = y / .0240 + a / (2 * np.pi); f = t - np.floor(t); weave = np.cos(a * R * 2 * np.pi / .0016) * np.cos(y * 2 * np.pi / .0016); return .00045 * f * smooth(0, .05, f) + .000014 * weave, BONE[None] * (1 + .03 * weave - .45 * smooth(.05, 0, f))[:, None], .60 + 0 * y
