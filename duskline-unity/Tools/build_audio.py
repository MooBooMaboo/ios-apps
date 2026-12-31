"""Synthesises every sound in the game.   python tools/build_audio.py [web | fight]      (pip install numpy scipy soundfile)
web, fight: only those sounds, the rest is left as it is."""
import os, sys, numpy as np, soundfile as sf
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

# --- the web: a burst of air, wet silk, and something elastic. Several takes, so no two shots sound the same ----------------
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
def swell(d, p=1.5): return np.sin(np.pi * t_(d) / d) ** p
def elastic(f, d, k, bend=.5, buzz=.35):
    """A stretched band let go: the note starts sharp, sags to pitch and wobbles there."""
    t = t_(d); ph = 2 * np.pi * np.cumsum(f * (1 + bend * np.exp(-t * 38) + .035 * np.exp(-t * 7) * np.sin(2 * np.pi * 19 * t))) / SR
    return sum(np.sin(ph * j + j) * np.exp(-t * k * (1 + buzz * (j - 1))) / j ** 1.15 for j in range(1, 9)) * np.minimum(t / .0012, 1) * np.minimum((d - t) / .04, 1)
def wet(d, n, lo, hi, decay=2.4):
    """Sticky threads letting go one by one: tiny chirps, each falling in pitch."""
    x = np.zeros(int(d * SR) + SR // 10)
    for a in np.sort(rng.beta(1, decay, n)) * (d - .02):
        m = rng.uniform(.004, .016); f = np.exp(rng.uniform(np.log(lo), np.log(hi))); i = int(a * SR); g = sweep(f * 1.7, f, m) * env(m, .0006, 5) * rng.uniform(.25, 1) * (1 - .8 * a / d); x[i:i + len(g)] += g
    return x[:int(d * SR)]
def silk(d, f0, f1, r0, r1, deep=.7): return swept_noise(f0, f1, d, 1.5) * flutter(d, r0, r1, deep)
hide = lambda f, d: np.tanh(3 * np.sin(2 * np.pi * np.cumsum(f * (1 + .25 * np.sin(2 * np.pi * 31 * t_(d)))) / SR)) * band(noise(d), 500, 2600) * env(d, .006, 3)

# Thwip: a tongue-tip of air, a mouth opening behind it, then the strand running out.
for v, q in enumerate((1., 1.08, .93, 1.15, .97)):
    th = high(noise(.030), 4200) * env(.030, .0004, 4.5); body = sweep(190 * q, 70, .055) * env(.055, .0006, 5)
    wip = swept_noise(1150 * q, 5600 * q, .085, .9) * swell(.085, .8); voice = np.tanh(2.2 * sweep(430 * q, 1750 * q, .070)) * swell(.070, 1.2)
    away = swept_noise(5400 * q, 1700 * q, .20, 1.2) * env(.20, .003, 5); run = silk(.36, 3300 * q, 5200 * q, 130 * q, 48) * env(.36, .02, 4.5)
    save(f'fire{v}', mix((0, th * 1.0), (0, body * .75), (.010, wip * 1.15), (.012, voice * .26), (.085, away * .60), (.075, run * .34), (.02, elastic(620 * q, .16, 24, .9) * .10)), .85)
# Splat: a soft heavy slap, then threads spreading and sticking.
for v, q in enumerate((1., 1.09, .92)):
    slap_ = low(noise(.05), 2300 * q) * env(.05, .0004, 5); thud = sweep(150 * q, 54, .16) * env(.16, .0008, 5.5); squash = band(noise(.13), 350, 1500 * q) * env(.13, .004, 4) * flutter(.13, 60, 24, .6)
    save(f'attach{v}', mix((0, slap_ * 1.25), (0, thud * .95), (.006, squash * 1.3), (.012, wet(.34, 34, 700, 3600) * .55), (.02, silk(.26, 3800 * q, 1300, 90, 30) * env(.26, .004, 5) * .30), (.03, elastic(185 * q, .34, 12) * .22)))
# Let go: the strand snaps off your fingers and whips away.
    snap_ = high(noise(.010), 2600) * env(.010, .0002, 3)
    save(f'release{v}', mix((0, elastic(340 * q, .20, 17, 1.1) * .42), (0, snap_ * .8), (.006, wet(.07, 8, 1200, 4200) * .4), (.012, swept_noise(1100 * q, 4800 * q, .12, 1.) * swell(.12, 1.3) * .9), (.115, swept_noise(4600 * q, 800, .20, 1.2) * env(.20, .003, 5) * .55)), .66)
# The catch, right in your fist: palm, then the band takes your weight and stretches.
save('grip', mix((0, low(noise(.05), 2400) * env(.05, .0005, 4) * 1.15), (0, sweep(165, 66, .11) * env(.11, .0008, 4) * .9), (.008, elastic(118, .46, 8, .7) * .62), (.03, hide(150, .07) * .9), (.08, hide(185, .10) * 1.1), (.05, wet(.22, 12, 900, 2800) * .30)))
save('wrap', mix((0, low(noise(.05), 1500) * env(.05, .0006, 5)), (0, sweep(170, 80, .09) * env(.09, .001, 5) * .6), (.003, elastic(210, .26, 14) * .45), (.012, wet(.16, 12, 900, 3200) * .5)), .62)
save('miss', mix((0, high(noise(.025), 3800) * env(.025, .0005, 5)), (.008, swept_noise(1300, 3600, .06, 1.) * swell(.06, 1.) * .8), (.06, swept_noise(3000, 700, .20, 1.4) * env(.20, .004, 4) * flutter(.20, 60, 18, .8) * .6)), .5)
save('slip', mix(*((i * .013, band(noise(.016), 900 + 160 * i, 3800) * env(.016, .0008, 5) * (1 - i * .09)) for i in range(7)), (0, elastic(260, .12, 24, .3) * .25)), .4)
# Web zip: the band stretched to its end, let go, and the air you leave behind.
for v, q in enumerate((1., 1.07, .94)):
    pull = np.tanh(1.8 * sweep(95 * q, 330 * q, .10)) * np.linspace(.2, 1, int(.10 * SR)) ** 2 * np.minimum((.10 - t_(.10)) / .006, 1); crack = high(noise(.018), 1800) * env(.018, .0003, 4)
    rush = swept_noise(420 * q, 3900 * q, .30, .8) * swell(.30, 1.1); trail = swept_noise(3600 * q, 380, .62, .9) * env(.62, .02, 4)
    save(f'zip{v}', mix((0, pull * .38), (.02, wet(.09, 14, 700, 2600) * .35), (.085, crack * .85), (.085, sweep(132 * q, 38, .34) * env(.34, .001, 4.2) * 1.15), (.088, elastic(150 * q, .55, 7, 1.3) * .55), (.09, rush * 1.05), (.30, trail * .75), (.10, silk(.42, 5200 * q, 2600, 150, 60) * env(.42, .01, 4) * .28)), .92)

def whine(d, f, wob): t = t_(d); return sum(np.sin(2 * np.pi * f * j * t + wob * np.sin(2 * np.pi * 5 / d * t)) * a for j, a in ((1, .5), (2, .42), (3, .30), (5, .16), (8, .10)))
# Reeling in: silk drawn fast through a fist, with a soft purr where the strands cross.
d = 1.2; t = t_(d); purr = np.maximum(0, np.sin(2 * np.pi * 55 * t)) ** 5; loop('winch', band(noise(d), 900, 3400) * purr * 1.1 + band(noise(d), 2600, 7200, 1) * .22 + whine(d, 110, .8) * .10, .1, .5)
# Under load it creaks like a stretched band: it sticks and slips, faster and slower.
d = 3.4; x = np.zeros(int(d * SR)); at = 0.
while at < d - .07:
    i = int(at * SR); f = 1 + .10 * np.sin(at * 5); g = pings(.06, ((205 * f, 48, 1, 0), (430 * f, 70, .6, 1), (815 * f, 100, .28, 2))); x[i:i + len(g)] += g * rng.uniform(.4, 1); at += 1 / (30 + 14 * np.sin(2 * np.pi * at / d * 2) + rng.uniform(-5, 5))
loop('strain', x * .8 + band(noise(d), 160, 620) * .30, .3, .5)
# And hums in the wind.
d = 4.4; t = t_(d); loop('sing', np.stack([sum(np.sin(2 * np.pi * f * t + 1.6 * np.sin(2 * np.pi * r / 4 * t + p)) * a for f, a, r in ((146.8, .5, 1), (220.5, .40, 2), (294, .20, 3), (441, .10, 5))) + band(noise(d), 260, 900) * .55 * (1 + .4 * np.sin(2 * np.pi * 3 / 4 * t + p)) for p in (0, 1.3)], 1), .4, .45)
if 'web' in sys.argv[1:]: sys.exit()

# --- fights. Only these: python Tools/build_audio.py fight ----------------------------------------------------------------
def fight():
    global rng; rng = np.random.default_rng(21)                  # its own dice: the sounds after it stay as they were
    for v, q in enumerate((1., 1.12, .9)):                       # a fist: knuckles on cloth, then the weight behind it
        save(f'punch{v}', mix((0, low(noise(.03), 3200 * q) * env(.03, .0003, 5) * 1.3), (.002, band(noise(.09), 260, 1100 * q) * env(.09, .001, 5) * 1.4), (0, sweep(190 * q, 48, .17) * env(.17, .0008, 5) * 1.2), (.01, clicks(.08, 5, 900, 3500) * .3)), .88)
    save('kick', mix((0, low(noise(.05), 2200) * env(.05, .0004, 4) * 1.2), (0, sweep(140, 34, .36) * env(.36, .001, 4.5) * 1.5), (.004, band(noise(.2), 180, 900) * env(.2, .002, 5) * 1.2)), .92)
    ring = lambda d, f, k: sum(np.sin(2 * np.pi * f * m * t_(d) + m) * np.exp(-t_(d) * k * (1 + .4 * j)) / (1 + .5 * j) for j, m in enumerate((1, 1.51, 2.13, 2.76, 3.9, 5.2)))
    save('clang', mix((0, high(noise(.02), 2500) * env(.02, .0002, 4)), (0, ring(.55, 410, 9) * .55), (0, sweep(170, 70, .12) * env(.12, .001, 5) * .8)), .75)
    save('block', mix((0, low(noise(.04), 2600) * env(.04, .0004, 5) * 1.2), (0, sweep(240, 90, .09) * env(.09, .0006, 5) * .9), (.003, band(noise(.05), 700, 2400) * env(.05, .001, 5) * .6)), .75)
    # The sense: two rising glassy notes and a shiver. You learn it once and never miss it again.
    shiver = lambda f, d: (np.sin(2 * np.pi * f * t_(d)) + .6 * np.sin(2 * np.pi * f * 1.498 * t_(d))) * flutter(d, 34, 46, .75)
    save('warn', mix((0, shiver(1180, .13) * env(.13, .004, 2.5)), (.07, shiver(1770, .22) * env(.22, .004, 3)), (0, swept_noise(2600, 7200, .2, 2) * swell(.2, 1.2) * .35)), .72)
    save('slowly', mix((0, sweep(150, 42, .7) * env(.7, .03, 3)), (0, swept_noise(1800, 200, .6, 1.4) * env(.6, .05, 3.5) * .6)), .6)
    save('swing', mix((0, swept_noise(500, 2100, .16, 1.1) * swell(.16, 1.4)), (.08, swept_noise(2000, 500, .12, 1.1) * env(.12, .004, 4) * .5)), .6)
    save('open', mix((0, bell(81, .5) * .8), (.05, bell(88, .6) * .9)), .5)
    save('shot', mix((0, noise(.012) * env(.012, .0001, 3) * 1.2), (0, band(noise(.2), 400, 3800) * env(.2, .0004, 7)), (0, sweep(260, 60, .14) * env(.14, .0004, 5) * 1.1), (.03, low(noise(.5), 1200) * env(.5, .01, 6) * .35)), .85)
    save('snipe', mix((0, noise(.02) * env(.02, .0001, 3) * 1.3), (0, band(noise(.35), 250, 5000) * env(.35, .0004, 7) * 1.2), (0, sweep(200, 34, .3) * env(.3, .0006, 4.5) * 1.4), (.05, low(noise(1.3), 900) * env(1.3, .02, 5) * .5)), .95)
    save('dart', mix((0, swept_noise(5200, 1500, .09, 1.6) * env(.09, .001, 4)), (0, sweep(1700, 500, .08) * env(.08, .001, 4) * .5)), .55)
    save('slam', mix((0, low(noise(.08), 1600) * env(.08, .0005, 4) * 1.3), (0, sweep(95, 26, .6) * env(.6, .001, 4) * 1.7), (.01, clicks(.5, 40, 600, 4200) * .8), (.02, low(noise(.6), 700) * env(.6, .01, 5) * .7)), .95)
    save('cut', mix((0, high(noise(.02), 4500) * env(.02, .0002, 4)), (0, ring(.2, 1900, 24) * .35), (.012, elastic(420, .22, 16, 1.2) * .5)), .7)
    save('down', mix((0, low(noise(.09), 900) * env(.09, .001, 4) * 1.2), (0, sweep(110, 40, .2) * env(.2, .001, 5)), (.1, low(noise(.08), 1100) * env(.08, .002, 4) * .5)), .7)
    save('ouch', mix((0, low(noise(.05), 1500) * env(.05, .0004, 4) * 1.2), (0, sweep(120, 40, .3) * env(.3, .001, 4) * 1.5), (0, np.sin(2 * np.pi * 2900 * t_(.5)) * env(.5, .02, 5) * .12)), .85)
    n = 2 * SR; t = np.arange(int(2.4 * SR)) / SR; loop('drone', sum(np.sin(2 * np.pi * f * t + .6 * np.sin(2 * np.pi * 5 * t)) / (1 + j) for j, f in enumerate((186, 188.5, 372, 377, 561, 748))) * .5 + band(noise(2.4), 900, 3200) * .35, .4, .5)
_dice = rng; fight(); rng = _dice
if 'fight' in sys.argv[1:]: sys.exit()
rng = np.random.default_rng(8)      # so that changing the web leaves the noise in everything below alone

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
