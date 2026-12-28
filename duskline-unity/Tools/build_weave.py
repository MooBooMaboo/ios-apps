"""Draws what the suit is made of, as one strip of three square pages: slope x, slope y, height.
python Tools/build_weave.py     Writes Assets/Duskline/Resources/Textures/weave_orm.png. Page 0: a pebbled mesh knit. Page 1: a fine ribbed knit.
Page 2: the perforated foil of the lenses. One page covers 36 mm. Which one goes where is the alpha of a suit's _orm texture:
0 pebbled, 0.25 lens, 0.5 ribbed, 1 none."""
import os
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter
N, SS, TILE = 256, 4, .0360
M = N * SS; X, Y = np.meshgrid((np.arange(M) + .5) / M, (np.arange(M) + .5) / M)
smooth = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))

def pebbled(nx=8, ny=12):
    """Fat little ovals in staggered rows, each a bundle of three threads."""
    h = np.zeros((M, M))
    for row in (0, 1):                                                                  # even and odd rows overlap a little
        u = X * nx + .5 * row; v = (Y * ny - row) / 2; dx = u - np.floor(u) - .5; dy = (v - np.floor(v) - .5) * 2
        d = np.clip(1 - (np.abs(dx) / .53) ** 2.0 - (np.abs(dy) / .64) ** 2.0, 0, 1) ** .56; h = np.maximum(h, d * (1 - .13 * smooth(.2, .9, np.cos(dy * 2 * np.pi / .40)) * smooth(.45, .2, np.abs(dx))))
    return h, .00046

def ribbed(nx=12, ny=14):
    """Columns of small V stitches."""
    u = X * nx; f = u - np.floor(u) - .5; rib = np.clip(1 - (np.abs(f) / .5) ** 2.6, 0, 1) ** .55; v = Y * ny + np.abs(f) * 1.1; g = np.abs(v - np.floor(v) - .5) * 2
    return rib * (1 - .42 * smooth(.62, 1., g)) * (1 - .16 * smooth(.10, .0, np.abs(f))), .00030

def foil(nx=28, ny=32):
    """Small round holes, close together."""
    h = np.ones((M, M))
    for row in (0, 1):
        u = X * nx + .5 * row; v = (Y * ny - row) / 2; r = np.hypot((u - np.floor(u) - .5) * TILE / nx, (v - np.floor(v) - .5) * 2 * TILE / ny) / (TILE / nx); h = np.minimum(h, smooth(.22, .36, r))
    return h, .00016

pages = []
for h, tall in (pebbled(), ribbed(), foil()):
    h = gaussian_filter(h, SS * .8, mode='wrap'); px = TILE / M; gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * tall / (2 * px); gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * tall / (2 * px)
    small = [a.reshape(N, SS, N, SS).mean((1, 3)) for a in (gx, gy, h)]; print('slope', np.abs(small[0]).max().round(2), np.abs(small[1]).max().round(2), 'mean height', small[2].mean().round(3))
    pages.append(np.stack([np.clip(small[0] * .5 + .5, 0, 1), np.clip(small[1] * .5 + .5, 0, 1), small[2]], -1)[::-1])                             # first row of the file is the top
out = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../Assets/Duskline/Resources/Textures/weave_orm.png'); Image.fromarray((np.concatenate(pages, 1) * 255 + .5).astype('u1')).save(out)
