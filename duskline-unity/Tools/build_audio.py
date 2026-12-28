"""Synthesises every sound in the game.   python tools/build_audio.py      (pip install numpy scipy soundfile)"""
import os, numpy as np, soundfile as sf
from scipy.signal import butter, sosfilt, sosfiltfilt
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'Assets', 'Duskline', 'Resources', 'Sounds'); SR = 44100; rng = np.random.default_rng(7)
t_ = lambda d: np.arange(int(d * SR)) / SR
note = lambda n: 440 * 2 ** ((n - 69) / 12)
noise = lambda d: rng.uniform(-1, 1, int(d * SR))
band = lambda x, lo, hi, o=2: sosfilt(butter(o, [lo, hi], 'band', fs=SR, output='sos'), x)
low = lambda x, f, o=2: sosfilt(butter(o, f, 'low', fs=SR, output='sos'), x)
high = lambda x, f, o=2: sosfilt(butter(o, f, 'high', fs=SR, output='sos'), x)

def env(d, a=.003, k=5.): t = t_(d); return np.minimum(t / a, 1) * np.exp(-k * t / d) * np.minimum((d - t) / .01, 1)
def sweep(f0, f1, d, shape='sine'):
    t = t_(d); p = 2 * np.pi * np.cumsum(f0 * (f1 / f0) ** (t / d)) / SR; s = np.sin(p)
    return s if shape == 'sine' else np.tanh(4 * s) if shape == 'square' else 2 / np.pi * np.arcsin(s)
def swept_noise(f0, f1, d, q=1.2):
    """State-variable band-pass with a moving centre."""
    x = noise(d); y = np.zeros_like(x); lo = bp = 0.; f = 2 * np.sin(np.pi * np.minimum(f0 * (f1 / f0) ** (t_(d) / d), 9000) / SR)
    for i in range(len(x)): hp = x[i] - lo - bp / q; bp += f[i] * hp; lo += f[i] * bp; y[i] = bp
    return y / (np.abs(y).max() + 1e-9)
def mix(*parts):
    n = max(int(at * SR) + len(x) for at, x in parts); o = np.zeros(n)
    for at, x in parts: i = int(at * SR); o[i:i + len(x)] += x
    return o
def save(name, x, peak=.8): x = x / np.abs(x).max() * peak; sf.write(f'{OUT}/{name}.wav', x.astype(np.float32), SR, subtype='PCM_16')
def loop(name, x, fade=.4, peak=.6):
    """Cross-fade the tail into the head so it loops cleanly."""
    n = int(fade * SR); w = np.sqrt(np.linspace(0, 1, n)); w = w if x.ndim == 1 else w[:, None]; y = x[:-n].copy(); y[:n] = y[:n] * w + x[-n:] * w[::-1]; y = y / np.abs(y).max() * peak
    sf.write(f'{OUT}/{name}.ogg', y.astype(np.float32), SR, format='OGG', subtype='VORBIS')

bell = lambda n, d=.9: sum(np.sin(2 * np.pi * note(n) * m * t_(d)) * np.exp(-t_(d) * k) * a for m, k, a in ((1, 4, 1), (2.01, 7, .35), (3.98, 12, .16))) * np.minimum(t_(d) / .003, 1)

# --- the line: valve, steel, cable. Three takes of each, so no two shots sound the same -------------------------------
def pings(d, parts): t = t_(d); return sum(np.sin(2 * np.pi * f * t + p) * np.exp(-t * k) * a for f, k, a, p in parts)
def clicks(d, n, lo, hi, decay=3.):
    """Loose grit: sparse taps, thinning out."""
    x = np.zeros(int(d * SR)); at = np.sort(rng.beta(1, decay, n)) * (d - .01)
    for a in at: i = int(a * SR); m = int(rng.uniform(.0008, .004) * SR); x[i:i + m] += rng.uniform(-1, 1, len(x[i:i + m])) * np.exp(-np.arange(len(x[i:i + m])) / m * 4) * rng.uniform(.3, 1) * (1 - a / d)
    return band(x, lo, hi)
def twang(f0, f1, d, k):
    """A struck cable: high notes run ahead of the low ones."""
    t = t_(d); f = f1 + (f0 - f1) * np.exp(-t * 26); return np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * k) * np.minimum(t / .0008, 1) * np.minimum((d - t) / .06, 1)
def flutter(d, f0, f1, deep): t = t_(d); return 1 - deep + deep * (.5 + .5 * np.sin(2 * np.pi * np.cumsum(f0 * (f1 / f0) ** (t / d)) / SR))
for v, q in enumerate((1., 1.07, .94)):
    pop = low(noise(.05), 900) * env(.05, .0004, 6); snap_ = high(noise(.016), 3500) * env(.016, .0003, 4)
    spit = swept_noise(7600 * q, 1500 * q, .11, 1.1) * env(.11, .0008, 4.5); pay = swept_noise(1500 * q, 3600 * q, .34, 1.6) * env(.34, .02, 4) * flutter(.34, 95 * q, 38, .75)
    zing = pings(.22, [(f * q, k, a, i) for i, (f, k, a) in enumerate(((2140, 26, .5), (3390, 34, .35), (5230, 46, .2)))]) * flutter(.22, 120, 55, .6)
    save(f'fire{v}', mix((0, sweep(150 * q, 46, .09) * env(.09, .0008, 5) * .9), (0, pop * 1.3), (0, snap_ * .8), (.004, spit * 1.0), (.03, pay * .42), (.006, zing * .20)))
    hit = low(noise(.04), 3800) * env(.04, .0003, 6); lock = pings(.10, [(1480 * q, 60, .8, 0), (2710 * q, 75, .6, 1), (4350 * q, 95, .45, 2), (6900 * q, 120, .25, 3)])
    wall = low(noise(.20), 420, 3) * env(.20, .001, 6) * 2.2 + sweep(118 * q, 52, .20) * env(.20, .001, 6)
    save(f'attach{v}', mix((0, hit * 1.1), (0, wall * .8), (.001, lock * .45), (.017, lock[:int(.07 * SR)] * .6), (.018, hit * .5), (.02, twang(5200 * q, 240 * q, .42, 11) * .30), (.05, clicks(.50, 26, 1200, 7000) * .9)))
    crack = high(noise(.012), 2500) * env(.012, .0002, 3); save(f'release{v}', mix((0, lock[:int(.05 * SR)] * .30), (0, swept_noise(900 * q, 5200 * q, .16, 1.0) * np.sin(np.pi * t_(.16) / .16) ** 1.6), (.118, crack * .9), (.12, swept_noise(4200 * q, 700, .16, 1.3) * env(.16, .001, 5) * .5), (.02, twang(1900 * q, 160 * q, .20, 16) * .22)), .62)
hide = lambda f, d: np.tanh(3 * np.sin(2 * np.pi * np.cumsum(f * (1 + .25 * np.sin(2 * np.pi * 31 * t_(d)))) / SR)) * band(noise(d), 500, 2600) * env(d, .006, 3)
save('grip', mix((0, low(noise(.05), 2600) * env(.05, .0005, 4) * 1.2), (0, sweep(170, 74, .09) * env(.09, .0008, 4) * .8), (.003, twang(2600, 210, .16, 20) * .25), (.035, hide(210, .05) * 1.2), (.065, hide(240, .05) * 1.2), (.095, hide(180, .09) * 1.6)))
save('wrap', mix((0, low(noise(.05), 1700) * env(.05, .0006, 5)), (0, sweep(190, 88, .10) * env(.10, .001, 5) * .7), (.004, twang(2300, 170, .26, 13) * .4), (.03, clicks(.22, 9, 1500, 6000) * .6)), .62)
save('miss', mix((0, low(noise(.03), 1400) * env(.03, .0005, 5)), (0, pings(.09, ((1650, 55, .6, 0), (2480, 70, .5, 1)))), (.05, swept_noise(2600, 1200, .16, 2) * env(.16, .004, 5) * flutter(.16, 70, 30, .8) * .5)), .5)
save('slip', mix(*((i * .018, pings(.03, ((1900 + 90 * i, 150, .7, 0), (3300, 170, .4, 1)))) for i in range(4))), .4)

# --- the body ----------------------------------------------------------------------------------------------------------------
save('bump', mix((0, sweep(140, 48, .22) * env(.22, .001, 5)), (0, low(noise(.14), 1800) * env(.14, .001, 6)), (.01, hide(130, .08) * .5)))
save('slap', mix((0, low(noise(.06), 2400) * env(.06, .0004, 5) * 1.3), (0, sweep(210, 90, .07) * env(.07, .0006, 5) * .7), (.012, clicks(.12, 6, 1500, 6000) * .4)), .7)
save('whirl', mix((0, swept_noise(260, 1150, .38, .9) * np.sin(np.pi * t_(.38) / .38) ** 1.8), (.30, swept_noise(1150, 330, .40, .9) * np.sin(np.pi * t_(.40) / .40) ** 1.8 * .8), (.02, band(noise(.60), 1800, 5200, 1) * np.sin(np.pi * t_(.60) / .60) ** 2 * flutter(.60, 26, 17, .8) * .16)), .6)          # a flip: air, and cloth
save('vault', mix((0, low(noise(.07), 1500) * env(.07, .0006, 4)), (.02, hide(150, .10) * .8), (.05, swept_noise(380, 1200, .30, 1.) * np.sin(np.pi * t_(.30) / .30) ** 1.5 * .8)), .65)
for v, q in enumerate((1., 1.12, .9, 1.05)): save(f'step{v}', mix((0, low(noise(.05), 1100 * q) * env(.05, .0010, 6)), (0, sweep(125 * q, 62, .06) * env(.06, .001, 5) * .8), (.028, band(noise(.07), 1300 * q, 5200) * env(.07, .008, 4) * .22)), .5)
save('splash', mix((0, sweep(120, 40, .35) * env(.35, .002, 5)), (0, swept_noise(500, 2600, .9, .8) * env(.9, .004, 4)), (.12, high(noise(1.1), 2200) * env(1.1, .05, 4) * .5)), .8)

# --- the street -----------------------------------------------------------------------------------------------------------------
def horn(a, b, d): t = t_(d); s = sum(np.sin(2 * np.pi * f * j * t) / j ** 1.1 for f in (a, b) for j in range(1, 9)); return low(np.tanh(s * .9), 3200) * np.minimum(t / .012, 1) * np.minimum((d - t) / .03, 1)
save('horn0', mix((0, horn(415, 523, .16)), (.24, horn(415, 523, .42))), .6); save('horn1', horn(311, 392, .55), .6)
save('doors', mix((0, bell(76, .7) * .8), (.28, bell(72, .9) * .8), (.55, swept_noise(900, 2400, .45, 1.4) * np.sin(np.pi * t_(.45) / .45) * .5), (.98, low(noise(.05), 900) * env(.05, .001, 4))), .5)

# --- the rest ------------------------------------------------------------
# The catch: a slap of line into a glove, three finger creaks, a fist closing
slap = low(noise(.05), 2600) * env(.05, .0006, 4); creak = lambda f, d: np.tanh(3 * np.sin(2 * np.pi * np.cumsum(f * (1 + .25 * np.sin(2 * np.pi * 31 * t_(d)))) / SR)) * band(noise(d), 500, 2600) * env(d, .006, 3)
save('boost', mix((0, swept_noise(260, 1700, .55, 1) * np.sin(np.pi * t_(.55) / .55) ** 1.4), (0, sweep(note(62), note(74), .35) * env(.35, .03, 3) * .22)), .7)
save('land', mix((0, sweep(98, 36, .28) * env(.28, .002, 4)), (0, low(noise(.22), 700) * env(.22, .001, 6) * 1.4), (.045, high(noise(.12), 1800) * env(.12, .01, 5) * .15)))
save('grab', mix((0, low(noise(.07), 1500) * env(.07, .001, 4)), (.02, creak(160, .06))), .6)
save('jump', swept_noise(420, 1300, .20, 1.2) * np.sin(np.pi * t_(.20) / .20), .5)
save('click', sweep(980, 720, .05) * env(.05, .001, 4), .4)
for i in range(5): save(f'gate{i}', mix(*((j * .05, bell(74 + s + [0, 2, 3, 5, 7][i])) for j, s in enumerate((0, 7, 12)))), .55)
save('finish', mix(*((i * .09, bell(62 + s, 1.6)) for i, s in enumerate((0, 4, 7, 11, 14, 19)))), .7)

# Loops
d = 6.4; gust = 1 + .35 * np.sin(2 * np.pi * t_(d) / 6 * 2) + .2 * np.sin(2 * np.pi * t_(d) / 6 * 5)
loop('wind', np.stack([band(noise(d), 180, 900, 1) * gust, band(noise(d), 180, 900, 1) * gust], 1))
loop('hiss', np.stack([high(noise(d), 2600, 1), high(noise(d), 2600, 1)], 1), peak=.4)
far = low(noise(d), 160) * 3 + band(noise(d), 300, 700, 1) * .12 * (1 + .6 * np.sin(2 * np.pi * t_(d) / 3)); loop('city', far, peak=.5)

def whine(d, f, wob): t = t_(d); return sum(np.sin(2 * np.pi * f * j * t + wob * np.sin(2 * np.pi * 5 / d * t)) * a for j, a in ((1, .5), (2, .42), (3, .30), (5, .16), (8, .10)))
d = 1.2; t = t_(d); teeth = np.maximum(0, np.sin(2 * np.pi * 45 * t)) ** 24; loop('winch', whine(d, 130, .5) * .45 + band(noise(d), 1100, 4600) * teeth * 1.5 + band(noise(d), 2500, 7000, 1) * .10, .1, .5)
# A cable under load creaks: it sticks and slips, and each slip rings the steel.
d = 3.4; x = np.zeros(int(d * SR)); at = 0.
while at < d - .06:
    i = int(at * SR); g = pings(.05, ((410 + 60 * np.sin(at * 5), 60, 1, 0), (930, 80, .7, 1), (1720, 110, .4, 2))); x[i:i + len(g)] += g * rng.uniform(.4, 1); at += 1 / (34 + 16 * np.sin(2 * np.pi * at / d * 2) + rng.uniform(-6, 6))
loop('strain', x * .8 + band(noise(d), 180, 520) * .25, .3, .5)
# And sings in the wind.
d = 4.4; t = t_(d); loop('sing', np.stack([sum(np.sin(2 * np.pi * f * t + 1.2 * np.sin(2 * np.pi * r / 4 * t + p)) * a for f, a, r in ((220, .5, 1), (330.5, .35, 2), (441.5, .28, 3), (662, .16, 5))) + band(noise(d), 210, 460) * .35 for p in (0, 1.3)], 1), .4, .45)
d = 2.0; loop('scrape', band(noise(d), 700, 3800, 1) * (1 + .5 * low(noise(d), 40) * 8) + low(noise(d), 260) * .8, .2, .5)
d = 3.2; t = t_(d); roll = low(noise(d), 190, 2) * 3 + band(noise(d), 400, 1500, 1) * .25 + whine(d, 86, .3) * .10; clack = sum(np.exp(-np.maximum(t - a, 0) * 38) * (t >= a) for a in (.10, .24, 1.70, 1.84)); loop('train', roll + low(noise(d), 1300) * clack * 1.4, .1, .55)

# Music: eight slow ninth chords. Pads always, plucks fade in with speed.
bar = 4.2; roots = [50, 46, 53, 48, 50, 55, 46, 45]; total = bar * 8; N = int(total * SR); pad = np.zeros((N, 2)); pluck = np.zeros((N, 2))
def put(buf, at, x, pan):
    i = (int(at * SR) + np.arange(len(x))) % N; np.add.at(buf[:, 0], i, x * np.sqrt(1 - pan)); np.add.at(buf[:, 1], i, x * np.sqrt(pan))
def saw(f, d, k=14): t = t_(d); ph = rng.uniform(0, 6.28); return sum(np.sin(2 * np.pi * f * j * t + ph * j) / j * np.exp(-.10 * j * f / 220) for j in range(1, k) if f * j < 9000)
seq = 0
for b, r in enumerate(roots):
    minor = r in (50, 55, 45); chord = [0, 7, 15 if minor else 16, 22 if minor else 23, 26]
    for i, s in enumerate(chord):
        d = bar + 1.4; t = t_(d); e = np.minimum(t / 1.5, 1) * np.minimum((d - t) / 1.6, 1)
        for det, pan in ((-.05, .25), (.05, .75)): put(pad, b * bar, saw(note(r + s + det), d) * e * (.30 if i else .75), pan)
    put(pad, b * bar, np.sin(2 * np.pi * note(r - 12) * t_(bar)) * np.minimum(t_(bar) / .3, 1) * np.minimum((bar - t_(bar)) / .4, 1) * .9, .5)
    seq = b * 5
    for i in range(16):
        seq = (seq * 7 + 3) % 31
        if i % 4 == 0 or seq / 31 < .62:
            n = r + 24 + chord[(seq + i) % 5] % 24; d = 1.1; t = t_(d); x = (np.sin(2 * np.pi * note(n) * t) + .4 * np.sin(4 * np.pi * note(n) * t) * np.exp(-9 * t)) * np.exp(-5.5 * t) * np.minimum(t / .003, 1) * np.minimum((d - t) / .05, 1); pan = .5 + .35 * np.sin(i * 1.7)
            for k in range(4): put(pluck, b * bar + i * bar / 16 + k * bar / 16 * 3, x * .5 ** k, pan if k % 2 == 0 else 1 - pan)
def room(x, wet):
    n = int(2.4 * SR); ir = np.stack([rng.standard_normal(n), rng.standard_normal(n)], 1) * np.exp(-3.2 * np.arange(n) / SR)[:, None]; ir = low(ir.T, 3800).T
    y = np.stack([np.fft.irfft(np.fft.rfft(x[:, c]) * np.fft.rfft(ir[:, c], N), N) for c in (0, 1)], 1); return x + y / np.abs(y).max() * np.abs(x).max() * wet
for name, x, wet, peak in (('music_pad', pad, .7, .55), ('music_pluck', pluck, .5, .5)):
    y = room(x, wet); y = y / np.abs(y).max() * peak; sf.write(f'{OUT}/{name}.ogg', y.astype(np.float32), SR, format='OGG', subtype='VORBIS')
print(sum(os.path.getsize(f'{OUT}/{f}') for f in os.listdir(OUT)) // 1024, 'KB', sorted(os.listdir(OUT)))
