"""Where a point is on the body: joints, limb coordinates, and lines drawn at an even width whatever they follow."""
import os, sys; sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../../duskline/tools'))
import numpy as np
from glove_sdf import V, unit, smooth, gauss, noise, poly, smin, smax
from human import build
GRID, J, HUMAN_V, HUMAN_W, HUMAN_N = build()
SHOULDER, ELBOW0 = J['r-shoulder'], J['r-elbow']; ARM = unit(ELBOW0 - SHOULDER); UPPER = .29; ELBOW = SHOULDER + ARM * UPPER; OUT = V(-ARM[1], ARM[0], 0)
HIP, KNEE, ANKLE, BALL = J['r-upper-leg'], J['r-knee'], J['r-ankle'], V(J['r-foot-1'][0], .028, J['r-foot-1'][2])
PELVIS, SPINE, CHEST, NECK, SKULL = V(0, .968, .008), V(0, 1.055, .020), V(0, 1.185, .025), V(0, 1.475, .005), V(0, 1.595, -.032)
EYE = V(0, 1.655, -.130); HEAD = V(0, 1.667, -.055)
COLLAR = lambda p: p[:, 1] - 1.480 - .42 * p[:, 2] - 1.1 * (np.sqrt(p[:, 0] ** 2 + .030 ** 2) - .030)                                           # below zero is the body, above it the mask

def fold(p): q = p.copy(); q[:, 0] = np.abs(q[:, 0]); return q
def on_arm(p):
    u = (p - SHOULDER) @ ARM; r = np.linalg.norm(p - SHOULDER - np.outer(u, ARM), axis=1); return u, r
def base(p):
    """Skin-tight distance. The upper arm is drawn out to the game's arm length and rounded off at the elbow."""
    p = fold(p); u, r = on_arm(p); near = smooth(.105, .070, r); L = np.linalg.norm(ELBOW0 - SHOULDER); k = (L - .03) / (UPPER - .03)
    q = p + np.outer(np.where(u > .03, (u - .03) * (k - 1), 0) * near, ARM); d = GRID(q.astype(np.float32))
    end = np.linalg.norm(p - SHOULDER - np.outer(np.minimum(u, UPPER - .006), ARM), axis=1) - .0415 - .030 * smooth(UPPER - .035, UPPER - .115, u); k = (u > UPPER - .15) & (p[:, 0] > .24) & (r < .25); return np.where(k, smax(d, end, .012), d)
def normal(p, e=.0011, f=base): return unit(np.stack([f(p + k) - f(p - k) for k in np.eye(3, dtype=np.float32) * e], 1))

B = V(.197, .170, -.128); RC = .1120
def boot(p):
    """Round the leg (0 at the front), and along it: down the shin, round the ankle, out to the toes."""
    x, y, z = p.T; dy, dz = y - B[1], z - B[2]; psi = np.arctan2(-dy, dz); mid = (dy < 0) & (dz > 0); r = np.where(dy >= 0, dz, np.where(dz <= 0, -dy, np.hypot(dy, dz)))
    v = np.where(dy >= 0, -dy, np.where(mid, psi * RC, np.pi / 2 * RC - dz)); t = np.clip((KNEE[1] - y) / (KNEE[1] - ANKLE[1]), 0, 1); c = KNEE[0] + (ANKLE[0] - KNEE[0]) * t
    return np.arctan2(x - c, RC - .034 * np.clip(dy, 0, .4) + .034 * smooth(0, 1.5, np.where(dy >= 0, 0, np.where(dz <= 0, 1.6, psi))) - r), v
def round_arm(p): u, _ = on_arm(p); return np.arctan2(p[:, 2] - SHOULDER[2] - .002, (p - SHOULDER) @ OUT), u
def round_body(p): return np.arctan2(p[:, 0], -(p[:, 2] - .010))
def strap(p):
    """Up the front, over the shoulder, down the back."""
    y, z = p[:, 1] - 1.360, p[:, 2] + .015; return np.where(y > 0, .085 * (np.arctan2(z, y) + np.pi / 2), np.where(z < 0, y, .085 * np.pi - y))
def face(p):
    """Round the bridge of the nose (0 is up), and away from it."""
    q = p - HEAD; f = unit(V(0, -.13, -1)); up = unit(V(0, 1, 0) - f * f[1]); n = np.linalg.norm(q, axis=1); c = np.clip((q @ f) / np.maximum(n, 1e-6), -1, 1)
    return np.arctan2(q[:, 0], q @ up), .088 * np.arccos(c) + np.maximum(0, n - .105) * .8

def tangents(n): t = unit(np.cross(n, V(.31, .2, 1))); return t, np.cross(n, t)
def slope(f, p, t, b, e=4e-4): return np.hypot(f(p + t * e) - f(p - t * e), f(p + b * e) - f(p - b * e)) / (2 * e)
def rule(f, p, t, b):
    """Distance to the nearest whole number of f, in metres on the surface."""
    a = f(p); return np.abs(a - np.round(a)) / np.maximum(slope(f, p, t, b), 1e-3)
def curve(pts, n=7):
    """A smooth closed outline through a few points."""
    q = np.asarray(pts, np.float32); out = []
    for i in range(len(q)):
        a, b, c, d = q[i - 1], q[i], q[(i + 1) % len(q)], q[(i + 2) % len(q)]
        for k in range(n): t = k / n; out.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return np.array(out, np.float32)
def stroke(q, a, b, ra, rb): a, b = V(*a), V(*b); ab = b - a; t = np.clip(((q - a) @ ab) / (ab @ ab), 0, 1); return np.linalg.norm(q - a - t[:, None] * ab, axis=1) - (ra + (rb - ra) * t)

# --- hand and forearm, in the glove's own space (glove_sdf) ---------------------------------------------------
import glove_sdf as G
def digit(p):
    """The nearest finger: which one, how far past the knuckle, round it (0 on the back), and how far from its bone."""
    best = None
    for i, f in enumerate(G.FINGERS):
        pts = G.THUMB[0:] if f == 'thumb' else G.J[f][1:]; out = -G.THUMB_PAD if f == 'thumb' else V(1, 0, 0); s0 = -np.linalg.norm(pts[1] - pts[0]) if f == 'thumb' else 0.; fd = None
        for a, b in zip(pts[:-1], pts[1:]):
            ab = b - a; L = np.linalg.norm(ab); y = ab / L; t = (p - a) @ y; k = np.clip(t, 0 if s0 > 0 else -.02, L if b is not pts[-1] else L + .01); q = p - a - np.outer(k, y); d = np.linalg.norm(q, axis=1); o = unit(out - y * (out @ y)); w = np.cross(y, o); ang = np.arctan2(q @ w, q @ o); s = s0 + k; s0 += L
            fd = (d, s, ang) if fd is None else tuple(np.where(d < fd[0], u, v) for u, v in zip((d, s, ang), fd))
        r = G.THUMB_R[1] if f == 'thumb' else G.R[f][0]; score = fd[0] / r; best = (score, np.full(len(p), i), fd[1], fd[2], fd[0]) if best is None else tuple(np.where(score < best[0], u, v) for u, v in zip((score, i, fd[1], fd[2], fd[0]), best))
    return best[1], best[2], best[3], best[4]
def fan(p):
    """The back of the hand and the palm: spreading from the wrist."""
    dy, dz = .112 - p[:, 1], p[:, 2] - .0100; return np.arctan2(dz, dy), np.hypot(dz, dy)
