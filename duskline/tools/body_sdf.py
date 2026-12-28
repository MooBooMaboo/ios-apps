"""The courier's body as a signed distance field: knit suit, harness, armour shells, boots, helmet.

Right half only, metres: +Y up, -Z forwards, +X the wearer's right. build_body.py mirrors it.
Same palette and shell language as the gloves (glove_sdf, arm_sdf)."""
import numpy as np
from glove_sdf import V, unit, smooth, gauss, cone, smin, smax, ellipsoid, noise, poly, BONE, BONE_DARK, GUN, BRASS, KNIT, GUSSET, RUBBER

HIP, KNEE, ANKLE, BALL = V(.092, .925, .0), V(.105, .500, -.004), V(.108, .088, .022), V(.118, .030, -.105)
SHOULDER = V(.185, 1.420, .015); ARM = unit(V(.80, -.60, 0)); ELBOW = SHOULDER + ARM * .29
PELVIS, SPINE, CHEST, NECK = V(0, .960, .005), V(0, 1.045, .005), V(0, 1.190, .010), V(0, 1.480, .025)
STRAP = V(.150, .070, .135); PLUM = V(.180, .068, .165); DEEP = V(.040, .024, .062)
EL = lambda p, c, r: ellipsoid(p, V(*c), V(*r))

def fold(p): q = p.copy(); q[:, 0] = np.abs(q[:, 0]); return q

def torso(p):
    d = EL(p, (0, 1.290, .002), (.152, .205, .108))
    d = smin(d, EL(p, (.072, 1.350, -.058), (.082, .062, .050)), .030)                  # chest
    d = smin(d, EL(p, (.108, 1.275, .030), (.066, .150, .070)), .035)                   # back
    d = smin(d, cone(p, V(.020, 1.490, .030), V(.150, 1.432, .018), .046, .040), .030)    # shoulder slope
    d = smin(d, EL(p, (0, 1.105, -.004), (.124, .150, .088)), .050)
    d = smin(d, EL(p, (0, .972, .004), (.146, .100, .100)), .040)
    d = smin(d, EL(p, (.074, .925, .046), (.074, .082, .068)), .030)
    return smin(d, cone(p, V(0, 1.460, .030), V(0, 1.565, .012), .057, .052), .030)

def upper(p):
    d = cone(p, SHOULDER, ELBOW, .050, .0365)
    d = smin(d, np.linalg.norm(p - SHOULDER - ARM * .022 - V(.004, .006, 0), axis=1) - .058, .025)
    d = smin(d, cone(p, SHOULDER + ARM * .100 - V(0, 0, .012), SHOULDER + ARM * .190 - V(0, 0, .012), .036, .034), .020)
    return smin(d, cone(p, SHOULDER + ARM * .090 + V(0, 0, .014), SHOULDER + ARM * .190 + V(0, 0, .012), .036, .032), .020)

def leg(p):
    d = cone(p, HIP, KNEE, .084, .054)
    d = smin(d, EL(p, (.104, .735, -.022), (.066, .165, .064)), .025)
    d = smin(d, EL(p, (.100, .745, .026), (.060, .150, .060)), .025)
    d = smin(d, EL(p, (.064, .825, .008), (.056, .105, .070)), .030)
    c = cone(p, KNEE, ANKLE, .051, .038)
    return smin(d, smin(c, EL(p, (.108, .365, .036), (.049, .115, .050)), .025), .020)

def boot(p):
    """Shaft and foot, no sole."""
    d = cone(p, V(.107, .290, .016), ANKLE, .0545, .0470)
    d = np.maximum(d, p[:, 1] - .285)
    f = smin(EL(p, (.108, .052, .046), (.039, .056, .046)), cone(p, V(.108, .066, .020), V(.118, .050, -.110), .045, .037), .025)
    f = smin(f, EL(p, (.120, .042, -.140), (.045, .036, .058)), .025)
    return smin(d, f, .020)

def sole2(p):
    """Outline of the sole seen from above."""
    a, b = V(.108, .052), V(.121, -.142); q = p[:, [0, 2]]; ab = b - a; t = np.clip(((q - a) @ ab) / (ab @ ab), 0, 1)
    return np.linalg.norm(q - a - t[:, None] * ab, axis=1) - (.0415 + .0095 * t - .0060 * gauss(t - .42, .22))

def base(p):
    """Skin-tight suit: what everything else sits on."""
    p = fold(p); d = smin(torso(p), leg(p), .022)
    a = upper(p); return smin(d, a, .024 * smooth(-.06, .02, (p - SHOULDER) @ ARM + .06) + .004)

def field(p, fine=True, cloth_only=False):
    p = fold(p); n = len(p); x, y, z = p.T
    T, A, L = torso(p), upper(p), leg(p); B = base(p)
    col = np.zeros((n, 3), np.float32); mrg = np.zeros((n, 3), np.float32); best = np.full(n, 1e3, np.float32)
    def put(d, c, m):
        nonlocal best
        k = d < best; best = np.where(k, d, best); col[k] = c if np.ndim(c) == 1 else c[k]; mrg[k] = m if np.ndim(m) == 1 else m[k]
    u = (p - SHOULDER) @ ARM; on_arm = A < T; on_leg = (y < .90) & ~on_arm
    front = z < 0

    # --- cloth: fine vertical ribs, plum side panels, quilted belly, bunched joints
    ang_t = np.arctan2(x, -z)                                                 # 0 = front, pi = back
    ang_l = np.arctan2(x - (HIP[0] + (KNEE[0] - HIP[0]) * np.clip((.925 - y) / .425, 0, 1)), -z)
    q = np.where(on_arm, np.arctan2(p @ V(0, 0, 1) - .015, (p - SHOULDER) @ V(.6, .8, 0)) * .045, np.where(on_leg, ang_l * .062, ang_t * .125))
    h = np.zeros(n, np.float32)
    rib = np.abs(np.sin(q * np.pi / .0031)); loops = .5 + .5 * np.cos((y + u * on_arm) * 6.283 / .0036 + rib * 2.2)
    if fine: h += .00022 * rib + .00010 * loops
    c = KNIT[None] * (.62 + .40 * rib * (.7 + .3 * loops))[:, None]
    side = smooth(.030, .026, np.abs(ang_t - 1.62) * .125 - .012 - .012 * smooth(1.05, 1.35, y)) * (y > .98) * (y < 1.375) * ~on_arm
    inner = smooth(.046, .042, np.abs(np.abs(ang_l) - 0) * 0 + np.abs(np.arctan2(-(x - .1), np.abs(z) + 1e-5) - 1.57) * .062) * on_leg * (y > .52) * (x < .1)
    pan = np.maximum(side, inner); c = c * (1 - pan[:, None]) + PLUM[None] * (.70 + .35 * rib)[:, None] * pan[:, None]
    edge = gauss(pan - .5, .22) * (pan > .02) * (pan < .98); h -= .0008 * edge; c = c * (1 - .5 * edge[:, None])
    belly = smooth(1.262, 1.250, y) * smooth(1.035, 1.047, y) * smooth(.085, .080, x) * front * ~on_arm               # quilted plates over the stomach
    row = (y - 1.040) / .0425; cell = np.minimum(np.abs(row - np.round(row)) * .0425, np.minimum(np.abs(x - .003), np.abs(x - .044 - .020 * (y - 1.05) / .2)))
    quilt = belly * smooth(.0005, .0062, cell); h += .0042 * quilt - .0008 * belly; c = c * (1 - .30 * (belly * (1 - quilt))[:, None])
    bend = np.maximum.reduce([gauss(y - .500, .040) * on_leg * smooth(-.004, .014, z), gauss(y - .915, .028) * front * on_leg * (x > .02), gauss(u - .245, .028) * on_arm, gauss(u - .010, .030) * on_arm * (y < 1.41)])
    if fine: h += .0020 * bend * np.sin(np.where(on_arm, u, y) * 6.283 / .0125 + 1.4 * noise(p, .06, 4)) ; h += .0011 * noise(p, .085, 6) * (1 - belly)
    c = c * (1 + .09 * noise(p, .05, 8))[:, None]
    put(B - h, np.clip(c, 0, 1), V(.86, 0, 0))
    if cloth_only: return best, col, mrg

    # A shell over the suit: 2-D outline, lifted, chamfered, with panel lines and a raised middle
    def shell(uv, outline, on, lift=.0050, inset=None, slots=None, tint=BONE, th=.004):
        e = poly(uv, outline); i = poly(uv, inset) if inset is not None else np.full(n, 1.)
        top = lift + th + .0028 * smooth(.0010, -.0030, i)
        d = smax(smax(B - top, lift * .2 - B, .0008), e, .0040); d = np.where(on, d, np.maximum(d, .02))
        g = np.abs(i - .0016) - .0008; d = np.maximum(d, -np.maximum(g, top - .0030 - B))
        cc = np.where((i < .0010)[:, None], tint, tint * .90); m = np.tile(V(.40, 0, 0), (n, 1)); dark = (g < .0008) & (B < top - .0010); cc[dark] = BONE_DARK * .4
        if slots is not None:
            s = slots(uv); d = np.maximum(d, -np.maximum(s, top - .0026 - B)); lit = (s < .0008) & (B < top - .0008); m[lit] = (.4, 0, 1)
        wear = noise(p, .018, 11); cc = cc * (1 + .06 * wear)[:, None]
        put(d, cc, m); return e
    seg = lambda uv, a, b, r: (lambda ab, w: np.linalg.norm(w - np.clip((w @ ab) / (ab @ ab), 0, 1)[:, None] * ab, axis=1) - r)(V(*b) - V(*a), uv - V(*a))
    def screw(uv, at, on, r=.0042, lift=.0088):
        d = np.linalg.norm(uv - V(*at), axis=1); s = smax(smax(d - r, B - lift - .0012, .0008), lift - .004 - B, .0004); hexa = np.maximum(np.abs(uv[:, 0] - at[0]) * .866 + np.abs(uv[:, 1] - at[1]) * .5, np.abs(uv[:, 1] - at[1])) - r * .5
        put(np.where(on, np.maximum(s, -np.maximum(hexa, lift - .0004 - B)), 1), BRASS, V(.30, 1, 0))
    def band(on, coord, half, lift, c=STRAP, m=V(.70, 0, 0), k=.0012):
        d = smax(np.abs(coord) - half, np.maximum(B - lift, -B), k); st = np.abs(np.abs(coord) - half * .72) - .0006
        d = np.maximum(d, -np.maximum(st, lift - .0008 - B)); put(np.where(on, d, 1), c, m)

    fxy = np.stack([x, y], 1)
    # Harness: two straps from belt to yoke, front and back, and one round the ribs
    sx = x - (.100 - .040 * smooth(1.05, 1.30, y)); body = ~on_arm & (y > 1.00)
    band(body & (y < 1.34), sx, .0155, .0042)
    band(body, y - 1.222 - .020 * np.cos(ang_t), .0120, .0036, DEEP)
    for yy in (1.105, 1.190):                                                 # ladder-lock buckles
        xx = .100 - .040 * smooth(1.05, 1.30, yy); w = np.maximum(np.abs(x - xx) - .0215, np.abs(y - yy) - .0125); ring = np.maximum(w, -np.maximum(np.abs(x - xx) - .0150, np.abs(np.abs(y - yy) - .0052) - .0026))
        put(np.where(body, smax(ring, np.maximum(B - .0090, .0010 - B), .0014), 1), GUN if yy < 1.15 else BRASS, V(.32, 1, 0))
    # Chest yoke, with a line of light under the collar bone
    yoke = [(-.05, 1.462), (.046, 1.468), (.120, 1.450), (.146, 1.416), (.146, 1.372), (.118, 1.322), (.060, 1.286), (.018, 1.274), (-.05, 1.274)]
    yin = [(.014, 1.440), (.050, 1.446), (.108, 1.431), (.128, 1.406), (.126, 1.374), (.104, 1.337), (.054, 1.305), (.014, 1.296)]
    slots = lambda q: np.minimum(seg(q, (.034, 1.392), (.098, 1.412), .0032), np.minimum(seg(q, (.034, 1.330), (.060, 1.340), .0014), seg(q, (.040, 1.322), (.066, 1.332), .0014) + .0))
    shell(fxy, yoke, front & ~(A < T - .010), .0050, yin, slots)
    for c0 in ((.122, 1.360), (.058, 1.296), (.030, 1.455)): screw(fxy, c0, front & ~on_arm)
    # Gorget round the neck
    band(~on_arm & (y > 1.40), (y - 1.500 + .25 * (z - .02)), .0170, .0070, GUN * .8, V(.55, .2, 0), .003)
    # Back: spine segments and two shoulder-blade shells
    for k in range(5):
        yy = 1.440 - k * .058; w = .030 - k * .0025
        shell(fxy, [(-.05, yy), (w * .8, yy), (w, yy - .012), (w * .85, yy - .046), (.006, yy - .051), (-.05, yy - .051)], ~front & ~on_arm, .0060, [(-.05, yy - .012), (w * .45, yy - .012), (w * .40, yy - .036), (-.05, yy - .036)], (lambda q, yy=yy: seg(q, (-.01, yy - .024), (.006, yy - .024), .0022)) if k in (0, 2, 4) else None)
    shell(fxy, [(.046, 1.428), (.112, 1.420), (.142, 1.386), (.138, 1.330), (.100, 1.268), (.058, 1.254), (.044, 1.290)], ~front & ~on_arm, .0045, [(.060, 1.410), (.104, 1.402), (.124, 1.380), (.120, 1.336), (.092, 1.288), (.064, 1.278)], None, BONE * .94)
    # Belt with buckle, hip pods
    by = y - .995 - .012 * np.cos(ang_t); band(~on_arm & (y > .9), by, .0200, .0075, V(.085, .055, .085), V(.62, 0, 0), .0020)
    hexb = np.maximum(np.maximum(np.abs(x) * .866 + np.abs(by) * .5, np.abs(by)) - .0270, np.maximum(B - .0150, .001 - B)); hexi = np.maximum(np.abs(x) * .866 + np.abs(by) * .5, np.abs(by))
    hexb = np.maximum(hexb, -np.maximum(np.abs(hexi - .0165) - .0014, .0125 - B)); put(np.where(front, smax(hexb, B - .0148, .002), 1), np.where((hexi < .0165)[:, None], GUN, BRASS), V(.30, 1, 0))
    put(np.where(front, np.maximum(np.maximum(hexi - .0070, B - .0158), .010 - B), 1), BONE, V(.4, 0, 1))
    for a0, w, hh, dep in ((.92, .0250, .030, .030), (1.62, .0300, .036, .034), (2.38, .0270, .032, .032)):           # pouches, following the waist
        s = (ang_t - a0) * .128; q3 = np.stack([np.abs(s) - w, np.abs(y - .978) - hh, np.abs(B - dep * .5) - dep * .5], 1) + .006
        dd = np.linalg.norm(np.maximum(q3, 0), axis=1) + np.minimum(q3.max(1), 0) - .006; flap = (y > .986 - .006 * np.cos(s / w * 1.5))
        dd = np.maximum(dd - .0016 * flap, -np.inf) if False else dd - .0014 * smooth(-.0004, .0004, y - .984 + .10 * np.abs(s) * 0)
        put(np.where(~on_arm & (y > .9), dd, 1), np.where(flap[:, None], STRAP * .9, STRAP * .65), V(.74, 0, 0))
        st = np.maximum(np.hypot(s, y - .972) - .0055, np.maximum(B - dep - .0038, dep * .5 - B)); put(np.where(~on_arm & (y > .9), st, 1), BRASS, V(.3, 1, 0))

    # Shoulder caps: two lames
    out = (p - SHOULDER) @ V(.6, .8, 0); az = np.arctan2(z - .012, out) * .062; auv = np.stack([az, u], 1); arm = on_arm | (A < T + .012)
    cap = [(-.040, -.030), (.040, -.030), (.072, .002), (.074, .040), (.048, .074), (0, .084), (-.048, .074), (-.074, .040), (-.072, .002)]
    ci = [(-.030, -.012), (.030, -.012), (.052, .008), (.053, .034), (.034, .056), (0, .064), (-.034, .056), (-.053, .034), (-.052, .008)]
    A0 = B; shell(auv, cap, arm & (out > -.02), .0080, ci, lambda q: seg(np.stack([np.abs(q[:, 0]), q[:, 1]], 1), (.0, .046), (.026, .037), .0026))
    shell(auv, [(-.050, .084), (0, .096), (.050, .084), (.060, .096), (.046, .122), (0, .134), (-.046, .122), (-.060, .096)], arm & (out > -.02), .0045, None, None, BONE * .92)
    for c0 in ((.056, .046), (-.056, .046)): screw(auv, c0, arm & (out > 0), .0040, .0120)
    band(arm, u - .176, .0125, .0040); band(arm, u - .240, .0060, .0026, DEEP)

    # Thigh: outer plate, two straps, holster of spare line coils
    ly = np.clip((.925 - y) / .425, 0, 1); cx = HIP[0] + (KNEE[0] - HIP[0]) * ly; at = np.arctan2(-z, x - cx); tuv = np.stack([at * .078, y], 1); th = on_leg & (y > .54) & (x > cx - .02)
    plate = [(-.030, .866), (.034, .872), (.060, .838), (.062, .742), (.040, .674), (.010, .640), (-.022, .652), (-.050, .706), (-.056, .816)]
    pin = [(-.020, .846), (.026, .850), (.044, .826), (.045, .748), (.027, .690), (.006, .666), (-.014, .674), (-.034, .716), (-.038, .806)]
    shell(tuv, plate, th, .0052, pin, lambda q: seg(q, (.012, .822), (.006, .716), .0034))
    for c0 in ((.052, .800), (-.046, .796), (.000, .652)): screw(tuv, c0, th)
    lg = on_leg & (y < .90) & (y > .54); band(lg, y - .770 + .10 * (x - cx) * 0, .0110, .0036); band(lg, y - .690, .0110, .0036)
    # Knee: domed hexagon with a slit
    k = p - V(.105, .507, -.050); kf = z < .004; hx = np.maximum(np.abs(k[:, 0]) * .90 + np.abs(k[:, 1]) * .42, np.abs(k[:, 1]) * .86)
    dome = .0165 + .004 * np.sqrt(np.maximum(0, 1 - (hx / .062) ** 2)); kd = smax(smax(B - dome, .002 - B, .001), hx - .0440, .006); gr = np.abs(hx - .0285) - .0010
    kd = np.maximum(kd, -np.maximum(gr, dome - .0036 - B)); sl = np.maximum(np.abs(k[:, 1]) - .0024, np.abs(k[:, 0]) - .0170); kd = np.maximum(kd, -np.maximum(sl, dome - .0040 - B))
    kc = np.where((hx < .0285)[:, None], BONE, BONE * .86); kc[(gr < .001) & (B < dome - .001)] = BONE_DARK * .4; kc[(sl < .001) & (B < dome - .001)] = BONE_DARK * .3
    put(np.where(kf & on_leg, kd, 1), kc, V(.40, 0, 0)); pad = smax(smax(B - .0105, .001 - B, .001), hx - .0530, .005); put(np.where(kf & on_leg, pad, 1), V(.060, .042, .070), V(.75, 0, 0))

    # Shin guard and boot
    BT = boot(p); s2 = sole2(p); shaft = (y < .30)
    seam = np.minimum(np.abs(z - .046 + .25 * (y - .15)) - .0007, np.abs(y - .118 - .5 * z) - .0007)
    lace = np.maximum(np.abs(x - .113) - .0230 + .10 * np.abs(y - .1), np.abs(((y * .62 - z * .8) / .0150) % 1 - .5) * .0150 - .0036); tongue = (z < -.004) & (y > .070) & (y < .215)
    bd = BT - np.where(tongue & (lace < 0), .0026 * smooth(0, -.0018, lace), 0); bd = np.maximum(bd, -np.maximum(seam, -.0012 - BT)); boot_c = np.where((tongue & (lace < 0))[:, None], V(.62, .54, .46), np.where(tongue[:, None], DEEP * 1.2, V(.105, .062, .105)))
    if fine: bd = bd - .0004 * noise(p, .004, 21) * ~tongue
    put(np.maximum(bd, .012 - y), boot_c * (1 + .10 * noise(p, .03, 14))[:, None], V(.62, 0, 0))
    cuff = smax(np.abs(y - .283) - .0110, np.maximum(BT - .0052, -.004 - BT), .0040); put(np.where(shaft, cuff, 1), PLUM, V(.8, 0, 0))
    B = np.minimum(B, np.where(shaft, np.where(y < .284, BT, B), B)); sa = np.arctan2(x - .1075, -(z - .012)) * .055; suv = np.stack([sa, y], 1); sh = (y < .47) & (z < .030) & (x > .02)
    guard = [(-.030, .432), (.030, .432), (.050, .404), (.049, .250), (.036, .176), (.016, .142), (-.016, .142), (-.036, .176), (-.049, .250), (-.050, .404)]
    gin = [(-.018, .414), (.018, .414), (.034, .392), (.033, .262), (.022, .196), (.008, .168), (-.008, .168), (-.022, .196), (-.033, .262), (-.034, .392)]
    shell(suv, guard, sh, .0062, gin, lambda q: np.minimum(seg(q, (0, .392), (0, .300), .0030), np.minimum(seg(np.abs(q * V(1, 0)) + q * V(0, 1), (.010, .262), (.020, .278), .0013), seg(np.abs(q * V(1, 0)) + q * V(0, 1), (.010, .252), (.020, .268), .0013))))
    for c0 in ((.041, .380), (-.041, .380), (.030, .196), (-.030, .196)): screw(suv, c0, sh, .0038, .0100)
    # Toe and heel armour, chunky sole with a lit welt
    toe = np.maximum(BT - .0052, np.maximum(z + .118 + .35 * np.abs(x - .12), -BT)); put(smax(np.maximum(BT - .0050, -.002 - BT), z + .124 + .9 * np.maximum(np.abs(x - .120) - .012, 0) - .10 * (y - .04), .0030), BONE, V(.42, 0, 0))
    put(smax(np.maximum(BT - .0046, -.002 - BT), np.maximum(-(z - .056), y - .112), .0030), BONE * .92, V(.42, 0, 0))
    lug = np.maximum(np.abs(((z + .15 * np.abs(x - .115)) / .0190) % 1 - .5) * .0190 - .0062, -1); lift_ = .0045 * smooth(-.0010, .0010, lug) * (y < .010)
    rock = .010 * smooth(-.150, -.195, z) + .004 * smooth(.070, .100, z); yy = y - rock; so = smax(s2 + .0014 * smooth(.004, .0, np.abs(yy - .018) - .0) , np.abs(yy - .0150) - .0150 + lift_, .0040); so = np.maximum(so, -np.maximum(np.abs(yy - .0215) - .0017, -.0032 - s2))
    lit = (np.abs(yy - .0215) < .0022) & (s2 < -.0010) & (z > -.060); sm = np.tile(V(.62, 0, 0), (n, 1)); sm[lit] = (.4, 0, 1); put(so, np.where((yy > .0215)[:, None], BONE * .82, RUBBER * 1.3), sm)
    return best, np.clip(col, 0, 1), mrg

# --- helmet --------------------------------------------------------------------------------------------
def skull(p):
    p = fold(p); d = EL(p, (0, 1.690, .010), (.0860, .104, .1080)); d = smin(d, EL(p, (0, 1.622, -.028), (.0640, .070, .0740)), .040)
    d = smin(d, cone(p, V(0, 1.580, .010), V(0, 1.535, .018), .0560, .0560), .030); return d

def helmet(p, fine=True):
    """Bone face, deep visor band, knit cowl, a low crest."""
    p = fold(p); n = len(p); x, y, z = p.T; S = skull(p); best = np.full(n, 1e3, np.float32); col = np.zeros((n, 3), np.float32); mrg = np.zeros((n, 3), np.float32)
    def put(d, c, m):
        nonlocal best
        k = d < best; best = np.where(k, d, best); col[k] = c if np.ndim(c) == 1 else c[k]; mrg[k] = m if np.ndim(m) == 1 else m[k]
    a = np.arctan2(x, -(z - .010)); rib = np.abs(np.sin(a * 60))
    put(S - (.00025 * rib if fine else 0), KNIT[None] * (.6 + .4 * rib)[:, None], V(.86, 0, 0))
    s = a * .098; uv = np.stack([s, y], 1)
    vis = [(-.05, 1.692), (.052, 1.698), (.112, 1.712), (.128, 1.690), (.104, 1.660), (.050, 1.646), (.014, 1.636), (-.05, 1.636)]
    v = poly(uv, vis)
    def shell(outline, lift, on, cut=None, tint=BONE, th=.003):
        e = poly(uv, outline); top = lift + th; d = smax(smax(S - top, .0008 - S, .0008), e, .0030); d = np.where(on, d, 1.)
        if cut is not None: d = np.maximum(d, -cut)
        put(d, tint * (1 + .05 * noise(p, .014, 5))[:, None], V(.38, 0, 0)); return e
    shell([(-.05, 1.632), (.014, 1.632), (.052, 1.640), (.108, 1.655), (.126, 1.640), (.112, 1.598), (.070, 1.566), (.030, 1.552), (-.05, 1.550)], .0050, z < .06, np.maximum(np.minimum(np.abs(s - .030) - .0012, np.maximum(np.abs(s - .064) - .014, np.abs(np.abs(y - 1.600) - .006) - .0016)), .0058 - S))
    shell([(-.05, 1.700), (.054, 1.706), (.116, 1.722), (.142, 1.704), (.150, 1.728), (.124, 1.762), (.060, 1.780), (.022, 1.786), (.014, 1.744), (-.05, 1.738)], .0050, z < .09, np.maximum(np.abs(poly(uv, [(.026, 1.722), (.100, 1.736), (.116, 1.748), (.060, 1.764), (.030, 1.766)])) - .0010, .0060 - S), BONE * .95)
    put(smax(np.maximum(S - .0062, .0004 - S), v, .0030), V(.012, .010, .020), V(.08, .6, 0))                               # visor glass
    line = np.maximum(np.abs(poly(uv, [(-.05, 1.690), (.050, 1.695), (.108, 1.707), (.119, 1.690), (.100, 1.666), (.048, 1.652), (.014, 1.643), (-.05, 1.643)])) - .0011, np.maximum(S - .0068, .003 - S)); line = np.where((y < 1.668) & (s > .016), line, 1.); put(line, BONE, V(.4, 0, 1))
    crest = smax(np.maximum(np.abs(x) - .0100 + .05 * np.maximum(0, y - 1.78), S - .0090), np.maximum(1.752 - y, .001 - S), .0030); put(np.where(y > 1.70, crest, 1), GUN, V(.36, .85, 0))
    ear = V(.0900, 1.672, .022); q = p - ear; r = np.hypot(q[:, 1], q[:, 2]); e = smax(r - .0270, np.abs(q[:, 0] + .002) - .0125, .0040); e = np.maximum(e, -np.maximum(np.abs(r - .0185) - .0012, .0075 - q[:, 0])); put(e, np.where((r < .0185)[:, None], GUN, BONE), np.where((r < .0185)[:, None], V(.34, .9, 0), V(.38, 0, 0)))
    put(np.maximum(np.abs(r - .0100) - .0014, np.abs(q[:, 0] - .0100) - .0022), BONE, V(.4, 0, 1))
    return best, np.clip(col, 0, 1), mrg

# --- skin weights ------------------------------------------------------------------------------------------
BONES = ['hips', 'spine', 'chest', 'arm_h', 'arm', 'thigh_h', 'thigh', 'shin_h', 'shin', 'foot_h', 'foot', 'toe']
AT = dict(hips=PELVIS, spine=SPINE, chest=CHEST, arm_h=SHOULDER, arm=SHOULDER, thigh_h=HIP, thigh=HIP, shin_h=KNEE, shin=KNEE, foot_h=ANKLE, foot=ANKLE, toe=BALL)

def weights(p):
    """Rows of weights in BONES order. Half bones carry half the bend, so joints keep their volume."""
    p = fold(p); x, y, z = p.T; w = np.zeros((len(p), len(BONES)), np.float32); I = {b: i for i, b in enumerate(BONES)}
    left = np.ones(len(p), np.float32)
    def joint(t, half, full):                                     # t runs 0 (parent) .. 1 (child)
        nonlocal left
        f = smooth(.45, 1, t); h = smooth(0, .55, t) - f; return h, f
    u = (p - SHOULDER) @ ARM; arm = upper(p) < torso(p) + .02
    h, f = joint(np.clip((u + .060) / .105, 0, 1) * arm, 0, 0); w[:, I['arm_h']] = h; w[:, I['arm']] = f; left = 1 - h - f
    c = smooth(1.115, 1.235, y); s = smooth(.985, 1.095, y); w[:, I['chest']] = left * c; w[:, I['spine']] = left * (s - c * s) * 1.; rest = left * (1 - s - c + c * s)
    t = np.clip((.985 - y + .10 * smooth(-.02, .06, z) * 0 + .25 * (x - .09)) / .150, 0, 1) * smooth(.004, .040, x)
    h, f = joint(t, 0, 0); below = y < .86; f = np.where(below & (x > .004), np.maximum(f, smooth(.90, .84, y)), f); h = np.minimum(h, 1 - f)
    knee = smooth(.560, .440, y); kh = smooth(0, .5, knee) - smooth(.5, 1, knee); kf = smooth(.5, 1, knee)
    ank = smooth(.150, .060, y); ah = smooth(0, .5, ank) - smooth(.5, 1, ank); af = smooth(.5, 1, ank); toe = smooth(-.080, -.125, z) * (y < .09)
    w[:, I['hips']] = rest * (1 - h - f); w[:, I['thigh_h']] = rest * h; w[:, I['thigh']] = rest * f * (1 - kh - kf); w[:, I['shin_h']] = rest * f * kh
    sh = rest * f * kf; w[:, I['shin']] = sh * (1 - ah - af); w[:, I['foot_h']] = sh * ah; w[:, I['foot']] = sh * af * (1 - toe); w[:, I['toe']] = sh * af * toe
    return w / np.maximum(w.sum(1, keepdims=True), 1e-6)
