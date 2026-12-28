"""Synthesises every sound in the game.   python tools/build_audio.py      (pip install numpy scipy soundfile)"""
import os, numpy as np, soundfile as sf
from scipy.signal import butter, sosfilt, sosfiltfilt
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'assets', 'audio'); SR = 44100; rng = np.random.default_rng(7)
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

# One-shots
save('fire', mix((0, sweep(190, 58, .10, 'square') * env(.10, .001, 4) * .5), (0, swept_noise(5200, 800, .30, 2) * env(.30, .001, 5) * .8), (.0, high(noise(.02), 3000) * env(.02, .0005, 3) * .7)))
ring = sum(np.sin(2 * np.pi * f * t_(.35)) * np.exp(-t_(.35) * k) * a for f, k, a in ((1870, 22, .3), (2930, 30, .22), (4410, 40, .15)))
save('attach', mix((0, swept_noise(2600, 1100, .06, 3) * env(.06, .0005, 3)), (0, sweep(300, 120, .18) * env(.18, .002, 5) * .7), (.002, ring * .5)))
# The catch: a slap of line into a glove, three finger creaks, a fist closing
slap = low(noise(.05), 2600) * env(.05, .0006, 4); creak = lambda f, d: np.tanh(3 * np.sin(2 * np.pi * np.cumsum(f * (1 + .25 * np.sin(2 * np.pi * 31 * t_(d)))) / SR)) * band(noise(d), 500, 2600) * env(d, .006, 3)
save('grip', mix((0, slap), (0, sweep(170, 80, .09) * env(.09, .001, 4) * .7), (.035, creak(210, .05) * 1.2), (.065, creak(240, .05) * 1.2), (.095, creak(180, .09) * 1.6)))
save('wrap', mix((0, swept_noise(1100, 500, .08, 4) * env(.08, .001, 4)), (0, sweep(240, 150, .08) * env(.08, .001, 4) * .5)), .6)
save('release', mix((0, swept_noise(1800, 6800, .20, 1.4) * env(.20, .012, 4)), (0, sweep(420, 900, .05) * env(.05, .001, 4) * .3)), .6)
save('boost', mix((0, swept_noise(260, 1700, .55, 1) * np.sin(np.pi * t_(.55) / .55) ** 1.4), (0, sweep(note(62), note(74), .35) * env(.35, .03, 3) * .22)), .7)
save('miss', mix((0, sweep(130, 85, .08, 'square') * env(.08, .001, 4)), (.03, swept_noise(3000, 1500, .05, 3) * env(.05, .001, 4) * .5)), .5)
save('land', mix((0, sweep(98, 36, .28) * env(.28, .002, 4)), (0, low(noise(.22), 700) * env(.22, .001, 6) * 1.4), (.045, high(noise(.12), 1800) * env(.12, .01, 5) * .15)))
save('bump', mix((0, sweep(140, 48, .22) * env(.22, .001, 5)), (0, low(noise(.14), 1800) * env(.14, .001, 6))))
save('grab', mix((0, low(noise(.07), 1500) * env(.07, .001, 4)), (.02, creak(160, .06))), .6)
save('jump', swept_noise(420, 1300, .20, 1.2) * np.sin(np.pi * t_(.20) / .20), .5)
save('click', sweep(980, 720, .05) * env(.05, .001, 4), .4)
bell = lambda n, d=.9: sum(np.sin(2 * np.pi * note(n) * m * t_(d)) * np.exp(-t_(d) * k) * a for m, k, a in ((1, 4, 1), (2.01, 7, .35), (3.98, 12, .16))) * np.minimum(t_(d) / .003, 1)
for i in range(5): save(f'gate{i}', mix(*((j * .05, bell(74 + s + [0, 2, 3, 5, 7][i])) for j, s in enumerate((0, 7, 12)))), .55)
save('finish', mix(*((i * .09, bell(62 + s, 1.6)) for i, s in enumerate((0, 4, 7, 11, 14, 19)))), .7)

# Loops
d = 6.4; gust = 1 + .35 * np.sin(2 * np.pi * t_(d) / 6 * 2) + .2 * np.sin(2 * np.pi * t_(d) / 6 * 5)
loop('wind', np.stack([band(noise(d), 180, 900, 1) * gust, band(noise(d), 180, 900, 1) * gust], 1))
loop('hiss', np.stack([high(noise(d), 2600, 1), high(noise(d), 2600, 1)], 1), peak=.4)
far = low(noise(d), 160) * 3 + band(noise(d), 300, 700, 1) * .12 * (1 + .6 * np.sin(2 * np.pi * t_(d) / 3)); loop('city', far, peak=.5)
t = t_(1.2); tick = (np.sin(2 * np.pi * 30 * t) > .80) * 1.; w = np.sin(2 * np.pi * 120 * t) + .5 * np.sin(2 * np.pi * 240 * t + .4) + .32 * np.sin(2 * np.pi * 360 * t); loop('winch', w * .5 + band(noise(1.2), 900, 4200) * tick * 1.3, .1, .5)
t = t_(2.2); loop('strain', np.tanh(2 * np.sin(2 * np.pi * np.cumsum(70 + 9 * np.sin(2 * np.pi * t / 1 * 3)) / SR)) * .3 * (.6 + .4 * np.sin(2 * np.pi * 11 * t)) + band(noise(2.2), 220, 600) * .8, .2, .5)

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
