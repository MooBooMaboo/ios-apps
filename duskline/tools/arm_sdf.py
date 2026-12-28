"""Forearm: ribbed sleeve, two armour shells, and the disc winch with its line guide.
Same space as glove_sdf. The arm hinges at the wrist, so nothing here touches the hand."""
import numpy as np
from glove_sdf import V, smooth, smin, smax, gauss, noise, poly, unit, BONE, BONE_DARK, GUN, BRASS, KNIT

CX, CZ = .0362, .0095
WINCH_Y, WINCH_R = .1520, .0300
FLOOR = .0355                    # height of the winch base above the arm axis
NOZZLE = V(CX + .0335, .0640, CZ)
COIL = V(.640, .560, .520)

def polar(p):
    x, y, z = p[:, 0] - CX, p[:, 1], p[:, 2] - CZ
    r = np.hypot(x / .88, z / 1.10); a = np.arctan2(z, x)
    return x, y, z, r, a

def rad(y): return .0228 + .0120 * np.clip((y - .045) / .19, 0, 1)

def capsule(p, a, b, r):
    ab = b - a; t = np.clip(((p - a) @ ab) / (ab @ ab), 0, 1); return np.linalg.norm(p - a - t[:, None] * ab, axis=1) - r

def sleeve(y, r, a, R):
    """Padded rings, rounded off over the elbow. Tools/hero/build_hands.py puts a different one here."""
    rib = np.abs(np.sin((y - .05) * np.pi / .0075)); end = np.maximum(y - .218, 0) * (.0340 / .0420)
    d = np.maximum(np.hypot(r, end) - (R - .0006 + .0011 * np.sqrt(rib)), .050 - y)
    knit = np.abs(np.sin(a * 62)); return d - .00005 * knit, KNIT[None] * (.55 + .55 * rib[:, None]) * (.75 + .35 * knit[:, None]), V(.88, 0, 0)

def arm(p):
    x, y, z, r, a = polar(p); n = len(p); R = rad(y); best = np.full(n, 1e3, np.float32)
    col = np.zeros((n, 3), np.float32); mrg = np.zeros((n, 3), np.float32)
    def put(d, c, m):
        nonlocal best
        k = d < best; best = np.where(k, d, best); col[k] = c if np.ndim(c) == 1 else c[k]; mrg[k] = m if np.ndim(m) == 1 else m[k]
    arc = a * R
    d, c, m = sleeve(y, r, a, R); put(d, c, m)

    # Shell: an outline in (arc, y), lifted off the sleeve, chamfered, with grooves
    def shell(outline, lift, inset, groove_extra=None, th=.0024):
        uv = np.stack([arc, y], 1); e = poly(uv, outline); i = poly(uv, inset) if inset is not None else np.full(n, 1.)
        top = R + lift + th + .0010 * smooth(.0005, -.0012, i)
        d = smax(smax(r - top, R + lift - .0012 - r, .0003), e, .0013)
        g = np.abs(i - .0006) - .00026
        if groove_extra is not None: g = np.minimum(g, groove_extra(uv))
        d = np.maximum(d, -np.maximum(g, top - .0011 - r))
        dark = (g < .0002) & (r < top - .0004)
        c = np.where((i < .0004)[:, None], BONE, BONE * .90); c[dark] = BONE_DARK * .4
        return d, c, top, uv
    def screws(uv, top, pts, r0=.0016):
        q = np.min([np.hypot(uv[:, 0] - c[0], uv[:, 1] - c[1]) for c in pts], 0)
        hexa = np.min([np.maximum(np.abs(uv[:, 0] - c[0]) * .866 + np.abs(uv[:, 1] - c[1]) * .5, np.abs(uv[:, 1] - c[1])) for c in pts], 0)
        return np.maximum(np.maximum(q - r0, r - top - .0005), top - .0030 - r), np.maximum(hexa - r0 * .5, top - .0006 - r)
    wrist = [(-.030, .0660), (.030, .0660), (.0375, .0760), (.0375, .0920), (.0300, .1010), (.0110, .1010), (.0070, .0960), (-.0070, .0960), (-.0110, .1010), (-.0300, .1010), (-.0375, .0920), (-.0375, .0760)]
    win = [(.0140, .0720), (.0300, .0720), (.0335, .0785), (.0335, .0900), (.0285, .0955), (.0140, .0955)]
    uvm = lambda pts: pts
    d, c, top, uv = shell(wrist, .0012, None, lambda q: np.abs(poly(np.stack([np.abs(q[:, 0]), q[:, 1]], 1), win)) - .00026)
    s, slot = screws(uv, top, [(.0320, .0840), (-.0320, .0840), (.0170, .0925), (-.0170, .0925)])
    d = np.maximum(d, -np.maximum(np.abs(s + .0) - .0002, top - .001 - r)); put(d, c, V(.38, 0, 0)); put(np.maximum(s, -slot), BRASS, V(.30, 1, 0))
    main = [(-.0100, .1070), (.0100, .1070), (.0150, .1120), (.0360, .1120), (.0480, .1240), (.0500, .1900), (.0400, .2140), (.0160, .2200), (-.0160, .2200), (-.0400, .2140), (-.0500, .1900), (-.0480, .1240), (-.0360, .1120), (-.0150, .1120)]
    side = [(.0355, .1210), (.0430, .1290), (.0445, .1840), (.0385, .1960), (.0355, .1900)]
    rear = [(-.0200, .1890), (.0200, .1890), (.0260, .1960), (.0240, .2060), (.0120, .2120), (-.0120, .2120), (-.0240, .2060), (-.0260, .1960)]
    def grooves(q):
        m = np.stack([np.abs(q[:, 0]), q[:, 1]], 1); g = np.minimum(np.abs(poly(m, side)) - .00026, np.abs(poly(q, rear)) - .00026)
        for k in range(5): g = np.minimum(g, np.maximum(np.abs(m[:, 0] - .0398) - .0024, np.abs(m[:, 1] - .1420 - k * .0030) - .00055))
        return g
    d, c, top, uv = shell(main, .0014, None, grooves, .0028); m2 = np.stack([np.abs(uv[:, 0]), uv[:, 1]], 1)
    strip = np.hypot(np.maximum(np.abs(m2[:, 1] - .1700) - .0085, 0), m2[:, 0] - .0398) - .00085          # lit strip in the side panel
    tail = np.hypot(np.maximum(np.abs(uv[:, 0]) - .0085, 0), uv[:, 1] - .2010) - .00095                    # and across the back
    lamp = np.minimum(strip, tail); d = np.maximum(d, -np.maximum(lamp, top - .0009 - r)); mm = np.tile(V(.38, 0, 0), (n, 1)); mm[(lamp < .0002) & (r < top - .0004)] = (.4, 0, 1)
    s, slot = screws(uv, top, [(.0300, .1190), (-.0300, .1190), (.0335, .2070), (-.0335, .2070), (.0460, .1280), (-.0460, .1280)])
    d = np.maximum(d, -np.maximum(np.abs(s) - .0002, top - .001 - r)); put(d, c, mm); put(np.maximum(s, -slot), BRASS, V(.30, 1, 0))
    # Straps underneath
    under = np.abs(a) > 1.25
    for yy in (.1330, .1860):
        st = smax(r - (R + .0021), np.abs(y - yy) - .0068, .0008); st = np.where(under, st, np.maximum(st, (1.25 - np.abs(a)) * R)); st = np.maximum(st, -(np.abs(np.abs(y - yy) - .0050) - .0002 + np.maximum(0, R + .0018 - r)))
        put(np.maximum(st, R - .001 - r), V(.150, .070, .135), V(.70, 0, 0))
        b = np.stack([np.abs((np.abs(a) - np.pi) * R), np.abs(y - yy)], 1); fr = np.maximum(np.maximum(b[:, 0] - .0075, b[:, 1] - .0088), -np.maximum(b[:, 0] - .0050, b[:, 1] - .0062))
        put(smax(np.maximum(fr, R + .0004 - r), r - (R + .0040), .0010), GUN, V(.34, .9, 0))

    # Winch: axis along +X, sunk into the shell
    wy, wr = y - WINCH_Y, np.hypot(y - WINCH_Y, z); hgt = x - FLOOR; wa = np.arctan2(z, wy)
    foot = smax(wr - (WINCH_R + .0035 - .0030 * smooth(-.004, .003, hgt)), np.abs(hgt + .003) - .0068, .0015)
    foot = np.maximum(foot, -(np.abs(hgt - .0012) - .0003 + np.maximum(0, WINCH_R - .0002 - wr))); put(foot, GUN * .8, V(.42, .7, 0))
    knurl = .00045 * smooth(-.2, .5, np.cos(wa * 60)); rim = smax(wr - (WINCH_R + .0012 + knurl * smooth(.0025, .0018, np.abs(hgt - .0062))), np.abs(hgt - .0062) - .0032, .0008); rim = np.maximum(rim, -(wr - .0262))
    put(rim, BRASS, V(.30, 1, 0))
    channel = np.maximum(np.maximum(np.abs(wr - .0274) - .0012, np.abs(hgt - .0088) - .0014), -1); put(np.maximum(channel, .0), GUN, V(.5, 0, 0))
    coil = np.maximum(np.maximum(wr - .0245, hgt - .0050 - .00045 * np.abs(np.sin(wr * np.pi / .00125))), -hgt); put(coil, np.where((np.abs(np.sin(wr * np.pi / .00125)) > .45)[:, None], COIL, COIL * .22), V(.46, 0, 0))
    for k in range(6):
        t = (k + .5) / 6 * 6.283; q = np.hypot(wy - np.cos(t) * .0316, z - np.sin(t) * .0316); put(smax(q - .0023, np.abs(hgt - .0004) - .0036, .0006), BRASS * .8, V(.3, 1, 0))
    # Line guide: rail, clamps, flared nozzle with three claws
    A, B = V(CX + FLOOR + .0010, WINCH_Y - .0290, CZ), V(NOZZLE[0], NOZZLE[1] + .0180, CZ)
    rail = capsule(p, A, B, .0052); L = np.linalg.norm(B - A); ax = unit(B - A); t = (p - A) @ ax
    put(rail - .00020 * np.cos(t * 6.283 / .0024) * smooth(.004, .007, t) * smooth(L - .003, L - .006, t), GUN, V(.36, .85, 0))
    for tt in (.006, L - .002): q = np.linalg.norm(p - A - np.outer(t, ax), axis=1); put(smax(q - .0068, np.abs(t - tt) - .0024, .0008), BONE, V(.38, 0, 0))
    q = np.hypot(x + CX - NOZZLE[0], z); ny = y - NOZZLE[1]
    put(smax(np.maximum(q - (.0056 + .0024 * smooth(.010, 0, ny)), .0030 - q), np.abs(ny - .0085) - .0095, .0007), BRASS, V(.28, 1, 0))
    put(np.maximum(np.abs(q - .0046) - .0008, np.abs(ny - .0004) - .0008), GUN, V(.4, 0, 1))
    for k in range(3):
        t = k / 3 * 6.283 + .0; u = V(np.cos(t), 0, np.sin(t)); c0 = NOZZLE + u * .0088
        put(smin(capsule(p, c0 + V(0, .0110, 0), c0 + V(0, .0005, 0) + u * .0014, .0020), capsule(p, c0 + V(0, .0005, 0) + u * .0014, c0 + V(0, -.0075, 0) - u * .0022, .0014), .002), BONE, V(.36, 0, 0))
    # Two saddles tie the winch to the shell
    for sg in (-1, 1): put(smax(np.maximum(np.abs(np.abs(z) - .0215) - .0040, np.abs(y - WINCH_Y - sg * .0225) - .0050), np.abs(x - FLOOR + .0045) - .0062, .0012), BONE * .9, V(.4, 0, 0))
    return best, col, mrg

def rotor(p):
    """Spinning wheel, centred on its own axle: +X is the axle."""
    x, y, z = p.T; r = np.hypot(y, z); a = np.arctan2(z, y); n = len(p)
    rim = smax(np.abs(r - .0228) - .0017, np.abs(x) - .0013, .0006); tw = a + (r - .012) * 34; k = np.round(tw / (6.283 / 5)) * 6.283 / 5
    spoke = np.maximum(np.maximum(np.abs(tw - k) * r - (.0021 - .02 * (r - .008)), r - .0228), .004 - r); spoke = smax(spoke, np.abs(x) - .0011 - .0006 * smooth(.02, .008, r), .0005)
    hub = smax(r - .0074, np.abs(x - .0006) - .0024, .0008); hexa = np.maximum(np.abs(y) * .866 + np.abs(z) * .5, np.abs(z)); bolt = smax(hexa - .0044, np.abs(x - .0024) - .0024, .0006); bolt = np.maximum(bolt, -np.maximum(np.maximum(np.abs(y) * .866 + np.abs(z) * .5, np.abs(z)) - .0021, .0030 - x))
    ds = [smin(rim, spoke, .0016), hub, bolt]; i = np.argmin(ds, 0); d = np.min(ds, 0)
    return d, np.stack([GUN * 1.6, BONE, BRASS])[i], np.array([(.30, .95, 0), (.38, 0, 0), (.28, 1, 0)], np.float32)[i]
