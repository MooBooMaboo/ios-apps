"""Letters for the menus and the speedometer: one distance-field sheet from two weights of Barlow Semi Condensed.
python make_font.py SemiBold.ttf Medium.ttf out_folder      (pip install numpy scipy pillow)"""
import sys, numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import distance_transform_edt as edt
EM, UP, PAD, W, H = 52, 8, 6, 1024, 512                       # pixels per em, oversampling, spread in pixels
CHARS = [chr(c) for c in range(32, 127)] + list('·×°–—’…')
sheet = np.zeros((H, W), np.uint8); lines = []; x = y = row = 0
for face, path in enumerate(sys.argv[1:3]):
    f = ImageFont.truetype(path, EM * UP); up, down = f.getmetrics()
    for ch in CHARS:
        l, t, r, b = f.getbbox(ch, anchor='ls'); adv = f.getlength(ch) / (EM * UP)
        if r <= l or b <= t: lines.append(f'{face} {ord(ch)} 0 0 0 0 0 0 0 0 {adv:.5f}'); continue
        w, h = (int(np.ceil((v) / UP)) + 2 * PAD for v in (r - l, b - t)); im = Image.new('L', (w * UP, h * UP)); ImageDraw.Draw(im).text((PAD * UP - l, PAD * UP - t), ch, 255, font=f, anchor='ls')
        a = np.asarray(im) > 127; d = (edt(a) - edt(~a)) / UP; d = d.reshape(h, UP, w, UP).mean((1, 3)); q = np.clip(d / (2 * PAD) + .5, 0, 1)
        if x + w > W: x = 0; y += row; row = 0
        assert y + h <= H, 'sheet is full'
        sheet[y:y + h, x:x + w] = (q * 255).round(); row = max(row, h)
        lines.append(f'{face} {ord(ch)} {x / W:.6f} {1 - (y + h) / H:.6f} {(x + w) / W:.6f} {1 - y / H:.6f} {(l / UP - PAD) / EM:.5f} {-(t / UP - PAD + h) / EM:.5f} {w / EM:.5f} {h / EM:.5f} {adv:.5f}'); x += w
Image.fromarray(sheet).save(f'{sys.argv[3]}/letters.png'); open(f'{sys.argv[3]}/letters.txt', 'w').write('\n'.join(lines)); print(y + row, 'rows of', H)
