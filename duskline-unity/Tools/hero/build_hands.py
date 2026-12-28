"""Gloves, forearms and shooters for the hero: the shapes of duskline/tools/{glove,arm}_sdf.py in spandex instead of armour.
python Tools/hero/build_hands.py paint out_dir [texture size]     Writes glove_{left,right}.glb and {glove,arm}_{albedo,orm,normal}.png."""
import importlib, os, sys; HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.dirname(sys.argv[1]) or '.', os.path.join(HERE, '../../../duskline/tools')]
import numpy as np
import glove_sdf as G, arm_sdf as A
from glove_sdf import V, smooth, smax
P = importlib.import_module(os.path.basename(sys.argv[1]).replace('.py', '')); OUT = sys.argv[2] + '/'; os.makedirs(OUT, exist_ok=True); sys.argv = [sys.argv[0]] + sys.argv[3:4]
G.detail = P.glove; G.plates = lambda: []                                                       # cloth all over, no plates
END = .290                                                                                      # the elbow, measured from the middle of the hand
A.rad = lambda y: np.interp(y, [.04, .07, .10, .14, .18, .22, .26, .30], [.0236, .0238, .0262, .0308, .0346, .0374, .0405, .0415]).astype(np.float32)
A.rad = (lambda raw: lambda y: (raw(y - .012) + 2 * raw(y) + raw(y + .012)) / 4)(A.rad)
def polar(p):                                                                                   # flat at the wrist, round at the elbow
    x, y, z = p[:, 0] - A.CX, p[:, 1], p[:, 2] - A.CZ; k = smooth(.17, .28, y); return x, y, z, np.hypot(x / (.88 + .12 * k), z / (1.10 - .10 * k)), np.arctan2(z, x)
A.polar = polar
def sleeve(y, r, a, R):
    h, c, rough = P.sleeve(a, y, R); m = np.zeros((len(y), 3), np.float32); m[:, 0] = rough; m[:, 2] = -getattr(P, 'KNIT', 0); return np.maximum(np.hypot(r, np.maximum(y - END + .012, 0)) - R, .050 - y) - h, c, m
A.sleeve = sleeve; steel = P.STEEL; A.BONE = steel; A.BONE_DARK = steel * .3; A.GUN = V(.050, .050, .060); _arm = A.arm
def arm(p):
    d, c, m = _arm(p); knit = m[:, 2] < 0; m[knit, 2] = 0; q = c / steel; k = (q.max(1) - q.min(1) < .02) & (q[:, 0] > .5) & (m[:, 2] < .5); m[k, 1] = .85; m[k, 0] = .36; s = np.abs(c / V(.150, .070, .135) - 1).max(1) < .02; c[s] = V(.030, .029, .034); return d, c, np.concatenate([m, np.where(knit, 0, 1)[:, None]], 1).astype(np.float32)          # the cloth of the sleeve is knitted, the gear is not
A.arm = arm
import build_gloves as B; B.OUT = OUT; _surface = B.surface
def surface(pool, part, lo, hi, h, P_=None):
    if part == 'arm': lo, hi = (-.014, .046, -.042), (.090, .325, .062)
    return _surface(pool, part, lo, hi, h, P_)
B.surface = surface
if __name__ == '__main__': B.main()
