"""Makes the tiling surfaces walls, roofs and streets are covered with: every one starts as a height field, and its
relief, shading, wear and colour all follow from that. Needs numpy, scipy and pillow. python build_surfaces.py [layer...]
Two strips of 1024 px layers come out: surface_look.jpg (colour round mid grey, cavities darkened) and
surface_form_orm.png (normal x, normal y, roughness). Unity cuts them into texture arrays."""
import os, sys
import numpy as np
from concurrent.futures import ProcessPoolExecutor
from scipy import ndimage as nd
from PIL import Image
N = 1024
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../Assets/Duskline/Resources/Textures')
Y, X = np.mgrid[0:N, 0:N].astype('f4') / N                                   # y runs up the wall


def noise(seed, beta, lo=1, hi=N // 2, ax=1.0, ay=1.0):
    """Tiling noise with a 1/f^beta spectrum between two frequencies, 0 mean, unit spread. ax < ay stretches it upwards, ax > ay sideways."""
    r = np.random.default_rng(seed); f = np.fft.fft2(r.standard_normal((N, N)))
    fy, fx = np.meshgrid(np.fft.fftfreq(N) * N * ay, np.fft.fftfreq(N) * N * ax, indexing='ij'); q = np.hypot(fx, fy); q[0, 0] = 1
    f *= q ** (-beta) * np.clip((q - lo * .7) / (lo * .6), 0, 1) * np.clip((hi * 1.3 - q) / (hi * .6), 0, 1)
    f[0, 0] = 0; a = np.fft.ifft2(f).real; return (a / a.std()).astype('f4')


def blur(a, s): return nd.gaussian_filter(a, s, mode='wrap')
def step(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def warp(a, dx, dy): return nd.map_coordinates(a, [(Y * N + dy) % N, (X * N + dx) % N], order=1, mode='grid-wrap')


def cells(n, seed, jitter=1.0):
    """Tiling Voronoi: distance to the nearest and second nearest point, and which one it was."""
    r = np.random.default_rng(seed); g = np.arange(n); p = np.stack(np.meshgrid(g, g, indexing='ij'), -1) + .5 + (r.random((n, n, 2)) - .5) * jitter
    py, px = Y * n, X * n; cy, cx = np.floor(py).astype(int), np.floor(px).astype(int); d1 = np.full((N, N), 9., 'f4'); d2 = d1.copy(); who = np.zeros((N, N), int)
    for a in (-1, 0, 1):
        for b in (-1, 0, 1):
            iy, ix = (cy + a), (cx + b); q = p[iy % n, ix % n]; d = np.hypot(q[..., 0] + (iy - iy % n) - py, q[..., 1] + (ix - ix % n) - px)
            near = d < d1; d2 = np.where(near, d1, np.minimum(d2, d)); who = np.where(near, (iy % n) * n + ix % n, who); d1 = np.where(near, d, d1)
    return d1, d2, who


def blocks(rows, per, size, joint, seed, shift=.5, wobble=.0, round_=.012):
    """Masonry: distance to the nearest joint in metres (negative in it), a random number per block, position in it."""
    r = np.random.default_rng(seed); y = Y * rows; k = np.floor(y).astype(int); off = np.where(k % 2 == 1, shift, 0.0)
    x = X * per + off + wobble * r.standard_normal(rows)[k % rows]; j = np.floor(x).astype(int)
    u, v = (x - j) * size / per, (y - k) * size / rows
    d = np.minimum(np.minimum(u, size / per - u), np.minimum(v, size / rows - v)) - joint / 2
    ids = (k % rows) * per + j % per; return d, ids, u, v


def finish(h, col, rough, size, relief=1.0, cavity=1.0):
    """height in metres, colour 0..1 (mid grey = the wall's own tint) -> the two maps."""
    px = size / N; gy, gx = np.gradient(np.pad(h, 2, mode='wrap'), px); gx, gy = gx[2:-2, 2:-2] * relief, gy[2:-2, 2:-2] * relief
    l = np.sqrt(gx * gx + gy * gy + 1); nx, ny = -gx / l, -gy / l
    ao = np.ones((N, N), 'f4')                                               # how far each spot lies below its surroundings, at three scales
    for s, k in ((2, .5), (6, .35), (18, .25)): ao *= 1 - np.clip((blur(h, s) - h) / (s * px) * 2.2 * k * cavity, 0, .75)
    col = np.clip(col * ao[..., None], 0, 1)
    return (col[::-1] * 255 + .5).astype('u1'), (np.stack([nx * .5 + .5, ny * .5 + .5, np.clip(rough, 0, 1)], -1)[::-1] * 255 + .5).astype('u1')


def grey(v): return np.repeat(np.asarray(v, 'f4')[..., None], 3, -1)
def tinted(v, rgb): return grey(v) * np.array(rgb, 'f4')


def brick():
    size = 2.56; dx, dy = noise(1, 1.4, 6, 120) * 1.0, noise(2, 1.4, 6, 120) * 1.0
    d, ids, u, v = blocks(38, 12, size, .010, 3); d = warp(d, dx, dy) + noise(4, .9, 20, 400) * .0011
    r = np.random.default_rng(5); n = 38 * 12; tone, tilt, tiltx, deep = r.random(n), r.standard_normal(n), r.standard_normal(n), r.random(n)
    face = step(-.001, .0045, d); chips = step(1.75, 2.3, noise(6, .8, 12, 200)) * step(.02, .004, d)
    h = face * (.0065 - .0035 * deep[ids]) + face * ((v - .033) * tilt[ids] * .016 + (u - .1) * tiltx[ids] * .005) + face * (noise(7, .7, 40, 512) * .00042 + noise(8, 1.2, 8, 80) * .0005) - chips * .004
    h += (1 - face) * noise(9, .5, 60, 512) * .0006
    t = tone[ids]; c = grey(.44 + .22 * (t - .5))
    c = c * (1 + np.stack([.05 * (deep[ids] - .5), -.05 * (deep[ids] - .5) + .03 * (t - .5), -.09 * (deep[ids] - .5)], -1))
    burnt = (tone[ids] > .93)[..., None]; c = np.where(burnt, c * np.array([.60, .60, .63]), c)
    c *= (1 + .10 * noise(10, 1.1, 4, 200) + .05 * noise(11, .3, 80, 512))[..., None]
    mortar = tinted(.60 + .06 * noise(12, .6, 20, 512), (1.0, .98, .95)); c = c * face[..., None] + mortar * (1 - face)[..., None]
    c = c * (1 - .10 * step(.4, 2, noise(13, 1.6, 1, 12, ax=.25, ay=1.0)))[..., None] + .06 * (step(1.3, 2.4, noise(14, 1.3, 2, 40)))[..., None]     # soot, salts
    return finish(h, c, .80 + .08 * (1 - face) + .04 * noise(15, .5, 20, 400), size)


def stone():
    size = 3.2; d, ids, u, v = blocks(8, 4, size, .006, 21); d = warp(d, noise(22, 1.4, 6, 90) * .8, noise(23, 1.4, 6, 90) * .8)
    r = np.random.default_rng(24); tone, deep = r.random(32), r.random(32); face = step(-.001, .007, d)
    pits = step(1.35, 2.4, noise(25, .55, 40, 420)); beds = noise(26, 1.2, 5, 200, ax=2.4, ay=.5)
    h = face * (.008 + .002 * deep[ids]) + face * (noise(27, .8, 30, 512) * .00035 + beds * .00010) - pits * .0014 * face
    c = grey(.50 + .085 * (tone[ids] - .5) + .007 * beds + .010 * noise(28, .4, 60, 512) - .05 * pits)
    c = c * (1 + np.stack([.05 * (deep[ids] - .5), 0 * deep[ids], -.07 * (deep[ids] - .5)], -1)); c = c * (.80 + .20 * face)[..., None]
    c *= (1 - .06 * step(.2, 2.2, noise(29, 1.7, 1, 14, ax=.22, ay=1.6)))[..., None]
    return finish(h, c, .72 + .06 * pits + .03 * noise(30, .5, 30, 400), size)


def concrete():
    size = 3.0; d, ids, u, v = blocks(2, 2, size, .012, 41, shift=0); face = step(-.002, .004, d)
    r = np.random.default_rng(42); tone = r.random(4); y = v * 1000
    boards = np.cos(v / .1875 * 2 * np.pi); bugs = step(1.9, 2.6, noise(43, .45, 50, 300)); ties = np.zeros((N, N), 'f4')
    for a in (.33, 1.17):
        for b in (.33, 1.17): ties = np.maximum(ties, step(.024, .019, np.hypot(u - a, v - b)))
    h = face * .012 + step(.97, .999, boards) * .0006 + noise(44, 1.5, 3, 60) * .0009 + noise(45, .7, 60, 512) * .00016 - bugs * .0016 - ties * .012
    c = grey(.50 + .05 * (tone[ids] - .5) + .034 * noise(46, 1.5, 2, 60) + .012 * noise(47, .5, 40, 512) - .10 * bugs - .16 * ties)
    c *= (1 - .10 * step(.3, 2.3, noise(48, 1.5, 2, 30, ax=.12, ay=2.0)))[..., None]; c *= (.72 + .28 * face)[..., None]
    c *= np.array([1.0, .995, .985])
    return finish(h, c, .70 + .05 * noise(49, 1.2, 3, 100) + .1 * bugs, size)


def metal():
    size = 2.4; d, ids, u, v = blocks(2, 2, size, .008, 61, shift=0); face = step(0, .003, d); r = np.random.default_rng(62); tone = r.random(4)
    grain = noise(63, .15, 80, 512, ax=1.0, ay=.02); dents = noise(64, 2.2, 1, 6); riv = np.zeros((N, N), 'f4')
    gu, gv = (u + .05) % .3 - .15, np.minimum(v, size / 2 - v) - .03; riv = np.sqrt(np.clip(1 - (gu * gu + gv * gv) / .0055 ** 2, 0, 1))
    h = face * .006 + dents * .0011 + riv * .0022 + grain * .000012; smears = noise(65, 1.6, 2, 30, ax=.15, ay=2.2)
    c = grey(.52 + .03 * (tone[ids] - .5) + .012 * grain + .02 * smears - .03 * step(1, 2.4, smears)); c *= (.55 + .45 * face)[..., None]
    return finish(h, c, .36 + .05 * smears + .03 * grain + .25 * (1 - face), size, cavity=.7)


def plaster():
    size = 3.0; a = noise(81, 1.35, 5, 200); trowel = noise(82, 1.0, 14, 200, ax=1.4, ay=.5); q = noise(83, 1.45, 3, 200); crack = np.abs(q)
    line = step(.035, .008, crack) * step(.5, 1.2, noise(84, 1.6, 1, 8)); h = a * .0007 + trowel * .00045 + noise(85, .5, 90, 512) * .00016 - line * .0025
    c = grey(.51 + .018 * a + .012 * trowel + .010 * noise(86, .4, 70, 512) - .13 * line); c *= (1 - .10 * step(.2, 2.3, noise(87, 1.5, 1, 20, ax=.14, ay=1.8)))[..., None]
    return finish(h, c, .84 + .03 * a, size)


def gravel():
    size = 2.0; d1, d2, who = cells(64, 101); e1, e2, wh2 = cells(38, 102); r = np.random.default_rng(103); t, t2, hue = r.random(64 * 64), r.random(38 * 38), r.random(64 * 64)
    a = np.sqrt(np.clip(1 - (d1 / .62) ** 2, 0, 1)) * (.6 + .5 * t[who]); b = np.sqrt(np.clip(1 - (e1 / .52) ** 2, 0, 1)) * (t2[wh2] > .55)
    top = b * .014 > a * .008; h = np.maximum(a * .008, b * .014) + noise(104, 1.8, 1, 10) * .003
    tone = np.where(top, t2[wh2], t[who]); c = grey(.32 + .40 * tone) * (1 + np.stack([.12 * (hue[who] - .4), .02 * (hue[who] - .5), -.12 * (hue[who] - .5)], -1))
    c = c * (.62 + .38 * step(0, .55, np.maximum(a, b)))[..., None] * (1 + .10 * noise(105, 1.6, 1, 16))[..., None]
    return finish(h, c, .88 + 0 * h, size, relief=.8, cavity=1.2)


def planks():
    size = 1.6; n = 10; x = X * n; k = np.floor(x).astype(int); u = (x - k); d = np.minimum(u, 1 - u) * size / n - .002; face = step(-.001, .004, d)
    r = np.random.default_rng(121); tone, off = r.random(n), r.random(n) * N; g = noise(122, .7, 6, 512, ax=.05, ay=1.0); rings = noise(123, 1.2, 3, 60, ax=.10, ay=1.0)
    g = warp(g, 0, off[k]); rings = warp(rings, 0, off[k]); split = step(1.7, 2.5, g); h = face * .010 + g * .00035 + rings * .0004 - split * .002
    c = tinted(.47 + .16 * (tone[k] - .5) + .045 * g + .05 * rings - .14 * split, (1.05, .99, .93)); c *= (.55 + .45 * face)[..., None]
    for s in (.08, .92): q = np.hypot((u - .5) * size / n, (Y - s) * size); h += .0012 * step(.0045, .0035, q); c *= (1 - .45 * step(.006, .003, q))[..., None]
    return finish(h, c, .78 + .05 * g, size)


def steel():
    size = 2.0; d, ids, u, v = blocks(2, 1, size, .004, 141, shift=0); plate = step(0, .002, d); rust = step(.75, 1.9, noise(142, 1.35, 3, 250) + .35 * noise(143, .5, 40, 400) + 1.2 * step(.03, .0, d))
    gu = (u + .05) % .1 - .05; gv = np.minimum(v, size / 2 - v) - .045; q = (gu * gu + gv * gv) / .013 ** 2; riv = np.sqrt(np.clip(1 - q, 0, 1)); peel = nd.binary_erosion(rust > .5, iterations=2, border_value=0)
    h = plate * .004 + riv * .008 + noise(144, 1.7, 2, 40) * .0006 + (1 - rust) * .0008 + rust * noise(145, .5, 50, 512) * .0003
    paint = grey(.52 + .02 * noise(146, 1.2, 3, 200)); bare = np.stack([.40 + .06 * noise(147, .8, 10, 400), .25 + .035 * noise(148, .8, 10, 400), .17 + .02 * noise(149, .8, 10, 400)], -1)
    streak = blur(rust, 3); streak = np.maximum.reduce([np.roll(streak, -s, 0) * (1 - s / 90) for s in range(0, 90, 6)]) * step(-.3, 1.2, noise(150, .8, 10, 200, ax=.08, ay=1))
    c = paint * (1 - rust[..., None]) + bare * rust[..., None]; c = c * (1 - .30 * streak[..., None] * (1 - rust[..., None]) * np.array([.4, .8, 1.1]))
    return finish(h, c, .50 + .35 * rust + .04 * noise(151, 1, 5, 200), size)


def asphalt():
    size = 3.0; K = 270; d1, d2, who = cells(K, 161, .95); r = np.random.default_rng(162); t, hue = r.random(K * K), r.random(K * K); s = np.sqrt(np.clip(1 - (d1 / .60) ** 2, 0, 1)) * (t[who] > .32)
    worn = noise(163, 1.5, 1, 20); h = s * .0011 * (1 + .3 * worn) + noise(164, .6, 100, 512) * .00035 + noise(165, 1.9, 1, 8) * .0012
    q = noise(166, 1.6, 2, 160); gate = step(.4, 1.1, noise(167, 1.7, 1, 5)); crack = step(.030, .006, np.abs(q)) * gate; h -= crack * .006
    c = grey(.36 + .15 * s * (t[who] - .1) + .035 * worn + .02 * noise(168, .4, 80, 512)) * (1 + np.stack([.10 * (hue[who] - .5), .02 * (hue[who] - .5), -.08 * (hue[who] - .5)], -1)); c *= (1 - .55 * crack)[..., None]
    oil = step(1.5, 2.6, noise(169, 1.5, 2, 12)); c *= (1 - .28 * oil)[..., None]
    return finish(h, c, .80 - .10 * s - .20 * oil, size, relief=.9)


def paving():
    size = 3.6; d, ids, u, v = blocks(2, 2, size, .010, 181, shift=0); r = np.random.default_rng(182); tone, tx, ty = r.random(4), r.standard_normal(4), r.standard_normal(4)
    d = d + noise(183, 1.1, 10, 300) * .0022; face = step(-.002, .010, d); q = noise(184, 1.6, 2, 200); crack = step(.028, .006, np.abs(q)) * step(1.0, 1.6, noise(185, 1.7, 1, 5))
    broom = noise(186, .3, 60, 400, ax=1.0, ay=.05); d1, d2, who = cells(230, 187, .9); sand = np.random.default_rng(188).random(230 * 230)[who]; speck = (sand - .5) * step(.6, .2, d1)
    h = face * .011 + face * ((u - .9) * tx[ids] + (v - .9) * ty[ids]) * .0016 + broom * .00018 + speck * .0005 - crack * .004 + noise(189, 1.6, 2, 30) * .0008
    c = grey(.52 + .07 * (tone[ids] - .5) + .022 * noise(190, 1.4, 2, 60) + .07 * speck + .008 * broom); c *= (.55 + .45 * face)[..., None] * (1 - .4 * crack)[..., None]
    g = np.random.default_rng(191); gum = np.zeros((N, N), 'f4')
    for _ in range(46):
        a, b, s = g.random(), g.random(), .008 + .012 * g.random(); dx, dy = (X - a + .5) % 1 - .5, (Y - b + .5) % 1 - .5; gum = np.maximum(gum, step(s, s * .75, np.hypot(dx, dy * (1 + .4 * g.random())) * size) * (.5 + .5 * g.random()))
    c *= (1 - .38 * gum)[..., None]; h += gum * .0008; stain = step(.9, 2.2, noise(192, 1.6, 1, 14)); c *= (1 - .13 * stain)[..., None]
    return finish(h, c, .82 - .12 * gum - .10 * stain, size)


def grass():
    size = 1.5; r = np.random.default_rng(201); h = np.zeros((N, N), 'f4'); t = np.zeros((N, N), 'f4'); im = np.zeros((N, N), 'f4'); m = 15000
    px, py, a, l, z, tone = r.random(m) * N, r.random(m) * N, r.random(m) * 6.283, 18 + 26 * r.random(m), np.sort(r.random(m)), r.random(m)
    for s in np.linspace(0, 1, 46):
        bend = a + s * (r.random(m) - .5) * .0; w = 2.2 * (1 - s) + .4
        for o in (-1, 0, 1):
            qx, qy = (px + np.cos(bend) * l * s - np.sin(bend) * o * w * .8) % N, (py + np.sin(bend) * l * s + np.cos(bend) * o * w * .8) % N; iy, ix = qy.astype(int) % N, qx.astype(int) % N; hh = z * .55 + .45 * np.sin(s * 2.2) * z + .02 * (1 - abs(o))
            better = hh > h[iy, ix]; h[iy[better], ix[better]] = hh[better]; t[iy[better], ix[better]] = tone[better]; im[iy[better], ix[better]] = s
    h = blur(h, .6); c = np.stack([.30 + .30 * t + .10 * im, .44 + .20 * t + .12 * im, .20 + .10 * t], -1) * (.35 + .85 * h)[..., None]; c *= (1 + .12 * noise(202, 1.5, 1, 12))[..., None]
    return finish(h * .02, c, .86 + 0 * h, size, relief=.6, cavity=.7)


def bark():
    size = 1.2; a = noise(221, 1.0, 5, 120, ax=.22, ay=1.0); w = warp(a, noise(222, 1.4, 3, 40) * 14, 0); ridge = 1 - np.clip(np.abs(w) * 1.3, 0, 1); h = -ridge * .013 + noise(223, .8, 20, 400) * .0008
    c = tinted(.56 - .24 * ridge + .04 * noise(224, .7, 20, 400), (1.05, .98, .90)); c *= (1 + .12 * noise(225, 1.5, 1, 10))[..., None]
    return finish(h, c, .92 + 0 * h, size)


def granite():
    size = 1.2; d1, d2, w1 = cells(170, 241); d3, d4, w2 = cells(90, 242); r = np.random.default_rng(243); t, u = r.random(170 * 170), r.random(90 * 90); d, ids, bu, bv = blocks(2, 1, size, .007, 244, shift=0); face = step(-.001, .006, d)
    c = grey(.50 + .26 * (t[w1] - .5) + .14 * (u[w2] - .5)); c = np.where((t[w1] > .90)[..., None], .22, c) * np.array([1.01, .985, 1.0]); c *= (.6 + .4 * face)[..., None] * (1 + .05 * noise(245, 1.5, 1, 20))[..., None]
    h = face * .007 + noise(246, .8, 20, 512) * .0006 + (t[w1] - .5) * .0003
    return finish(h, c, .60 + .1 * (t[w1] > .9), size)


def tiles():
    size = 1.2; d, ids, u, v = blocks(12, 6, size, .004, 261); r = np.random.default_rng(262); t, a, b = r.random(72), r.standard_normal(72), r.standard_normal(72); face = step(-.0005, .003, d)
    h = face * .004 + face * ((u - .1) * a[ids] + (v - .05) * b[ids]) * .008; craze = step(.02, .004, np.abs(noise(263, 1.2, 12, 300))) * (t[ids] > .7)
    c = grey(.54 + .10 * (t[ids] - .5) - .05 * craze); c = c * face[..., None] + .40 * (1 - face)[..., None]; c *= (1 + .03 * noise(264, 1.2, 3, 100))[..., None]
    return finish(h, c, .16 + .6 * (1 - face) + .05 * craze, size)


# The order is the layer number the shaders use (Surface.hlsl) and the size is how many metres one tile covers.
LAYERS = [brick, stone, concrete, metal, plaster, gravel, planks, steel, asphalt, paving, grass, bark, granite, tiles]


def make(i): return i, *LAYERS[i]()


def clouds():
    """cloud_orm.png for the sky: heaps, wisps and billows, all tiling."""
    def puffs(n, seed): d1, d2, _ = cells(n, seed); return 1 - np.clip(d1, 0, 1)
    base = noise(301, 1.55, 2, 14); heap = step(-1.6, 2.4, base); puff = .46 * puffs(11, 302) + .28 * puffs(23, 303) + .16 * puffs(47, 304) + .10 * puffs(95, 312); puff = (puff - puff.min()) / (puff.max() - puff.min())
    heap = np.clip(heap * (.42 + .85 * puff) + .30 * (puff - .55) * step(.2, .5, heap), 0, 1)
    dx, dy = noise(305, 1.7, 2, 20) * 9, noise(306, 1.7, 2, 20) * 9; wisp = warp(noise(307, 1.2, 2, 400, ax=2.2, ay=.35), dx, dy); wisp = step(-.6, 2.6, wisp) * step(-.8, 1.2, noise(308, 1.8, 1, 6))
    fine = np.clip(.5 * puffs(24, 309) + .3 * puffs(52, 310) + .2 * puffs(110, 311), 0, 1); fine = (fine - fine.min()) / (fine.max() - fine.min())
    Image.fromarray((np.stack([heap, wisp, fine], -1) * 255 + .5).astype('u1')).save(f'{OUT}/cloud_orm.png')


def leaves():
    """leaves_orm.png: four sprigs. r: light and shade, g: how much light comes through, b: how far towards yellow, a: the shape."""
    from PIL import ImageDraw
    K = 2048; H = K // 2; sheet = Image.new('RGBA', (K, K), (110, 120, 90, 0))
    for q in range(4):
        r = np.random.default_rng(700 + q); im = Image.new('RGBA', (H, H), (110, 120, 90, 0)); d = ImageDraw.Draw(im); P = []
        def leaf(x, y, ang, size, tone, hue):
            t = np.linspace(0, 1, 15); w = np.sin(np.pi * t ** .78) * (1 - .25 * t) * size * (.27 + .05 * r.random()); bend = (r.random() - .5) * .5; ax, ay = np.cos(ang), np.sin(ang)
            cx, cy = x + ax * t * size - ay * bend * t * t * size * .4, y + ay * t * size + ax * bend * t * t * size * .4; nx, ny = -ay, ax
            left, right, mid = [(a + nx * b, c + ny * b) for a, c, b in zip(cx, cy, w)], [(a - nx * b, c - ny * b) for a, c, b in zip(cx, cy, w)], list(zip(cx, cy))
            f = lambda k, g: (int(np.clip(tone * k, 0, 255)), int(np.clip(g, 0, 255)), int(hue), 255)
            d.polygon(left + mid[::-1], fill=f(1.10, 150)); d.polygon(right + mid[::-1], fill=f(.86, 125))
            for j in range(2, 13, 2): d.line([mid[j], left[min(j + 2, 14)]], fill=f(1.22, 95), width=2); d.line([mid[j], right[min(j + 2, 14)]], fill=f(1.02, 80), width=2)
            d.line(mid, fill=f(1.36, 70), width=4)
        jobs = []
        def shoot(x, y, a, steps, stride, size, forks):
            path = [(x, y)]
            for j in range(steps):
                a += (r.random() - .5) * .26; x += np.cos(a) * stride; y += np.sin(a) * stride; path.append((x, y)); side = 1 if j % 2 else -1
                if j > 0: jobs.append((x, y, a + side * (.7 + .5 * r.random()), size * (.8 + .4 * r.random())))
                if j in forks: shoot(x, y, a + side * (.65 + .35 * r.random()), 7, stride * .80, size * .9, ())
            jobs.append((x, y, a, size)); d.line(path, fill=(70, 20, 60, 255), width=8 if forks else 5)
        shoot(H * .5, H * .98, -np.pi / 2 + (r.random() - .5) * .16, 15, H * .050, H * .165, (2, 3, 5, 6, 9)); r.shuffle(jobs)
        jobs.sort(key=lambda q: -q[1] * .4 + r.random() * H * .5)
        for j, (lx, ly, la, ls) in enumerate(jobs): leaf(lx, ly, la, ls, 88 + 75 * j / len(jobs) + 45 * r.random(), 60 + 130 * r.random())
        sheet.paste(im, ((q % 2) * H, (q // 2) * H))
    a = np.array(sheet, 'f4'); m = a[..., 3:] / 255
    solid = m[..., 0] > .5; near = nd.distance_transform_edt(~solid, return_distances=False, return_indices=True); a[..., :3] = a[near[0], near[1]][..., :3]      # colour bleeds out past the edges, so that small mips do not go dark
    half = lambda x: x.reshape(K // 2, 2, K // 2, 2, -1).mean((1, 3)); Image.fromarray(half(a).clip(0, 255).astype('u1')).save(f'{OUT}/leaves_orm.png')


if __name__ == '__main__':
    if sys.argv[1:] == ['leaves']: leaves(); sys.exit()
    if sys.argv[1:] == ['clouds']: clouds(); sys.exit()
    if not sys.argv[1:]: clouds(); leaves()
    want = [i for i, f in enumerate(LAYERS) if not sys.argv[1:] or f.__name__ in sys.argv[1:]]; done = {}
    with ProcessPoolExecutor(4) as ex:
        for i, a, b in ex.map(make, want): done[i] = (a, b); print(LAYERS[i].__name__, a.mean((0, 1)).round(0), flush=True)
    os.makedirs(OUT, exist_ok=True)
    for name, k in (('surface_look.jpg', 0), ('surface_form_orm.png', 1)):
        f = f'{OUT}/{name}'; sheet = np.array(Image.open(f)) if os.path.exists(f) and len(want) < len(LAYERS) else np.zeros((N, N * len(LAYERS), 3), 'u1')
        for i in want: sheet[:, i * N:(i + 1) * N] = done[i][k]
        Image.fromarray(sheet).save(f, quality=94, subsampling=0)
        if k == 0: a = sheet.astype('f4') / 255; a = np.where(a <= .04045, a / 12.92, ((a + .055) / 1.055) ** 2.4); print('GAIN', ', '.join('%.2f' % (1 / a[:, i * N:(i + 1) * N].mean()) for i in range(len(LAYERS))))
