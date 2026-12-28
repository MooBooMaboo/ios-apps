"""Models the apartment and bakes its light: python Tools/build_home.py [quick]
Needs bpy. Writes Resources/Models/home.bytes and Resources/Textures/home_{albedo,day,lamp}.png.
Written in game space (x right, y up from the apartment floor, z towards you); City.Furniture holds the matching colliders."""
import bpy, bmesh, math, os, random, struct, subprocess, sys, time
import numpy as np
from mathutils import Vector
RES = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Duskline', 'Resources')
QUICK = 'quick' in sys.argv; FLOOR = 44.; X0, X1, Z0, Z1, H = 13.3, 25., 425.3, 434.4, 3.2; IN = .012
rnd = random.Random(5); bpy.ops.wm.read_factory_settings(use_empty=True); scene = bpy.context.scene; T0 = time.time()
B = lambda p: Vector((p[0], -p[2], p[1]))                       # game -> Blender
def say(*a): print(f'[{time.time() - T0:5.0f}s]', *a, flush=True)

# --- materials: colour is a function of where you are; gloss 1 matt .. 0 polished; shade = glows when the lamps are on
MATS = {}
def mat(name, col, gloss=1., dense=1., shade=False, kind=None, col2=None, size=None, bump=.12):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; N = nt.nodes; L = nt.links; N.clear()
    out = N.new('ShaderNodeOutputMaterial'); d = N.new('ShaderNodeBsdfDiffuse'); L.new(d.outputs[0], out.inputs[0]); d.inputs[0].default_value = (*col, 1)
    pos = N.new('ShaderNodeNewGeometry').outputs['Position']
    def noise(scale, stretch=(1, 1, 1), detail=4.):
        mp = N.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = stretch; L.new(pos, mp.inputs[0]); n = N.new('ShaderNodeTexNoise'); n.inputs['Scale'].default_value = scale; n.inputs['Detail'].default_value = detail; L.new(mp.outputs[0], n.inputs['Vector']); return n.outputs[0]
    def mul(c, f, lo, hi):
        r = N.new('ShaderNodeMapRange'); r.inputs['From Min'].default_value = .3; r.inputs['From Max'].default_value = .7; r.inputs['To Min'].default_value = lo; r.inputs['To Max'].default_value = hi; L.new(f, r.inputs[0])
        x = N.new('ShaderNodeVectorMath'); x.operation = 'SCALE'; L.new(c, x.inputs[0]); L.new(r.outputs[0], x.inputs['Scale']); return x.outputs[0]
    def rgb(c): q = N.new('ShaderNodeRGB'); q.outputs[0].default_value = (*c, 1); return q.outputs[0]
    c = rgb(col)
    if kind in ('planks', 'brick', 'tiles'):
        mp = N.new('ShaderNodeMapping'); mp.vector_type = 'POINT'; L.new(pos, mp.inputs[0])
        if kind == 'brick': mp.inputs['Rotation'].default_value = size[3]
        if kind == 'tiles': mp.inputs['Rotation'].default_value = size[3]
        b = N.new('ShaderNodeTexBrick'); L.new(mp.outputs[0], b.inputs['Vector']); b.inputs['Scale'].default_value = 1; b.inputs['Brick Width'].default_value = size[0]; b.inputs['Row Height'].default_value = size[1]; b.inputs['Mortar Size'].default_value = size[2]; b.inputs['Mortar Smooth'].default_value = .2
        b.offset = .5 if kind == 'brick' else .37 if kind == 'planks' else 0; b.inputs['Color1'].default_value = (*col, 1); b.inputs['Color2'].default_value = (*col2, 1)
        b.inputs['Mortar'].default_value = (*[v * (.25 if kind == 'planks' else 1.) for v in (col if kind == 'planks' else (.55, .50, .47) if kind == 'brick' else (.62, .60, .60))], 1); c = b.outputs[0]
    if kind in ('planks', 'wood'): c = mul(c, noise(5., (1, 9, 9) if kind == 'planks' else (size or (1, 9, 9))), .72, 1.18); c = mul(c, noise(38., (.6, 6, 6) if kind == 'planks' else (size or (.6, 6, 6))), .88, 1.1)
    elif kind == 'cloth': c = mul(c, noise(420., detail=1.), .84, 1.12); c = mul(c, noise(5.), .92, 1.06)
    elif kind == 'brick': c = mul(c, noise(28.), .80, 1.14)
    elif kind != 'tiles': c = mul(c, noise(3.), 1 - bump * .5, 1 + bump * .4)
    if kind == 'rug':                                            # stripes along x with a zigzag, in two colours
        sx = N.new('ShaderNodeSeparateXYZ'); L.new(pos, sx.inputs[0]); w = N.new('ShaderNodeMath'); w.operation = 'PINGPONG'; w.inputs[1].default_value = .12; L.new(sx.outputs[0], w.inputs[0])
        a = N.new('ShaderNodeMath'); a.operation = 'ADD'; L.new(w.outputs[0], a.inputs[0]); L.new(sx.outputs[1], a.inputs[1]); p = N.new('ShaderNodeMath'); p.operation = 'PINGPONG'; p.inputs[1].default_value = .17; L.new(a.outputs[0], p.inputs[0])
        g = N.new('ShaderNodeMath'); g.operation = 'GREATER_THAN'; g.inputs[1].default_value = .105; L.new(p.outputs[0], g.inputs[0]); mx = N.new('ShaderNodeMix'); mx.data_type = 'RGBA'; L.new(g.outputs[0], mx.inputs['Factor']); mx.inputs[6].default_value = (*col, 1); mx.inputs[7].default_value = (*col2, 1)
        c = mul(mx.outputs[2], noise(300., detail=1.), .78, 1.12)
    L.new(c, d.inputs[0]); im = N.new('ShaderNodeTexImage'); im.name = 'bake'; N.active = im
    MATS[name] = (m, gloss, dense, shade); return name

R = math.pi / 2
mat('floor', (.34, .19, .11), .45, 1.25, kind='planks', col2=(.25, .135, .08), size=(1.9, .14, .004))
mat('plaster', (.70, .64, .60)); mat('ceiling', (.72, .68, .66), 1, .4)
mat('brick', (.40, .17, .12), 1, 1, kind='brick', col2=(.30, .125, .10), size=(.23, .075, .008, (0, R, R)))            # the wall at x1
mat('tiles', (.46, .60, .58), .25, 1.2, kind='tiles', col2=(.40, .55, .54), size=(.15, .075, .004, (R, 0, 0)))
mat('oak', (.46, .28, .15), .55, kind='wood'); mat('walnut', (.20, .105, .065), .5, kind='wood'); mat('oak_v', (.46, .28, .15), .55, kind='wood', size=(9, 9, 1))
mat('white', (.78, .74, .72), .5); mat('green', (.10, .20, .17), .55, bump=.05); mat('stone', (.62, .59, .58), .22); mat('black', (.035, .033, .042), .5); mat('steel', (.42, .42, .45), .2); mat('brass', (.60, .38, .14), .25)
mat('sofa', (.12, .20, .24), 1, 1.1, kind='cloth'); mat('sheet', (.74, .69, .66), 1, 1.1, kind='cloth'); mat('duvet', (.44, .26, .42), 1, 1.1, kind='cloth'); mat('mustard', (.66, .38, .09), 1, 1.2, kind='cloth'); mat('pinkcloth', (.66, .26, .30), 1, 1.2, kind='cloth')
mat('rug', (.62, .53, .46), 1, 1.2, kind='rug', col2=(.28, .12, .18)); mat('leaf', (.09, .23, .08), .6, .8, bump=.5); mat('clay', (.52, .23, .14)); mat('soil', (.05, .035, .03)); mat('card', (.50, .34, .21))
mat('shade', (.95, .86, .74), 1, .8, True, bump=0); mat('screen', (.015, .02, .035), .08, 1.5, bump=0); mat('paper', (.80, .76, .70), 1, 2.)
ART = {'night': (.075, .04, .12), 'plum': (.22, .07, .22), 'rose': (.62, .19, .26), 'peach': (.88, .45, .27), 'sun': (.98, .72, .36), 'mint': (.24, .62, .50), 'gold': (.86, .53, .13), 'grey': (.34, .32, .37)}
for k, v in ART.items(): mat(k, v, 1, 1.6, bump=.04)

# --- solids
OBJ = []
def done(bm, m, smooth=50., name='part'):
    me = bpy.data.meshes.new(name); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    kill = []                                                    # faces nobody can see: flat on the floor or against a wall
    for f in bm.faces:
        c = f.calc_center_median(); n = f.normal; g = (c[0], c[2], -c[1]); gn = (n[0], n[2], -n[1])
        if m not in ('plaster', 'ceiling', 'floor', 'brick') and ((g[1] < .012 and gn[1] < -.9) or (g[0] > X1 - .035 and gn[0] > .9) or (g[0] < X0 + .035 and gn[0] < -.9) or (g[2] > Z1 - .035 and gn[2] > .9)): kill.append(f)
    bmesh.ops.delete(bm, geom=kill, context='FACES')
    if not bm.faces: return
    for f in bm.faces: f.smooth = True
    for e in bm.edges: e.smooth = len(e.link_faces) == 2 and e.calc_face_angle(0) < math.radians(smooth)
    bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(name, me); me.materials.append(MATS[m][0]); o['mat'] = m; scene.collection.objects.link(o); OBJ.append(o); return o
def box(x0, y0, z0, x1, y1, z1, m, r=.008, seg=1):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.); lo, hi = np.array([x0, y0, z0]), np.array([x1, y1, z1])
    for v in bm.verts: p = np.array([v.co.x, v.co.z, -v.co.y]); v.co = B((lo + hi) / 2 + p * (hi - lo))
    r = min(r, .45 * float(min(hi - lo)))
    if r > .0006: bmesh.ops.bevel(bm, geom=list(bm.edges), offset=r, segments=seg, profile=.6, affect='EDGES')
    return done(bm, m)
def soft(x0, y0, z0, x1, y1, z1, m, n=8, puff=.5, crease=.006, flat=0.):     # a cushion: thick in the middle, thin at its seams
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=2.); bmesh.ops.subdivide_edges(bm, edges=list(bm.edges), cuts=n, use_grid_fill=True); lo, hi = np.array([x0, y0, z0]), np.array([x1, y1, z1]); half = (hi - lo) / 2; thin = int(np.argmin(half)); s = rnd.random() * 9
    for v in bm.verts:
        p = np.array([v.co.x, v.co.z, -v.co.y]); q = p.copy(); a, b = [k for k in range(3) if k != thin]; e = max(abs(p[a]), abs(p[b]))
        t = (1 - puff * abs(p[a]) ** 5) * (1 - puff * abs(p[b]) ** 5); q[thin] = p[thin] * t if p[thin] > flat - 1.5 else p[thin]
        q[a] *= 1 - .07 * abs(p[b]) ** 2 * abs(p[a]) - .05 * p[thin] ** 2 * abs(p[a]); q[b] *= 1 - .07 * abs(p[a]) ** 2 * abs(p[b]) - .05 * p[thin] ** 2 * abs(p[b])
        w = (lo + hi) / 2 + q * half; w[thin] += crease * math.sin(9 * w[a] + 5 * math.sin(4 * w[b] + s)) * (1 - e ** 4); w[1] = max(w[1], y0); v.co = B(w)
    return done(bm, m, 80.)
def lathe(cx, cz, prof, m, n=24, smooth=35.):                    # profile = [(radius, height)...], bottom to top
    bm = bmesh.new(); rings = [[bm.verts.new(B((cx + r * math.cos(2 * math.pi * k / n), y, cz + r * math.sin(2 * math.pi * k / n)))) for k in range(n)] for r, y in prof]
    for a, b in zip(rings, rings[1:]):
        for k in range(n): bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]))
    for q, r in ((rings[0], prof[0][0]), (rings[-1], prof[-1][0])):
        if r > .002: bm.faces.new(q)
    bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=.0008); return done(bm, m, smooth)
def rod(a, b, r, m, n=10, r2=None):
    a, b = B(a), B(b); bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=n, radius1=r, radius2=r if r2 is None else r2, depth=(b - a).length); q = (b - a).to_track_quat('Z', 'Y')
    for v in bm.verts: v.co = q @ v.co + (a + b) / 2
    return done(bm, m, 40.)
def pipe(pts, r, m, n=8):
    for a, b in zip(pts, pts[1:]): rod(a, b, r, m, n)
def sheet(pts, m, two=False):                                    # a flat piece; order makes no odds, it faces into the room
    bm = bmesh.new(); f = bm.faces.new([bm.verts.new(B(p)) for p in pts]); f.normal_update(); me = bpy.data.meshes.new('sheet'); c = B(((X0 + X1) / 2, 1.5, (Z0 + Z1) / 2)) - f.calc_center_median()
    if f.normal.dot(c) < 0: f.normal_flip()
    bm.to_mesh(me); bm.free(); o = bpy.data.objects.new('sheet', me); me.materials.append(MATS[m][0]); o['mat'] = m; scene.collection.objects.link(o); OBJ.append(o); return o

# --- shell
a0, a1, b0, b1, h = X0 + IN, X1 - IN, Z0 + IN, Z1 - IN, H - IN
sheet([(X0, .006, Z0), (X1, .006, Z0), (X1, .006, Z1), (X0, .006, Z1)], 'floor'); sheet([(a0, h, b0), (a1, h, b0), (a1, h, b1), (a0, h, b1)], 'ceiling')
sheet([(a1, 0, b0), (a1, h, b0), (a1, h, b1), (a1, 0, b1)], 'brick'); sheet([(a0, 0, b1), (a0, h, b1), (a1, h, b1), (a1, 0, b1)], 'plaster')
for z, y, zz, yy in ((b0, 0, 427., h), (431.6, 0, b1, h), (427., 2.55, 431.6, h)): sheet([(a0, y, z), (a0, yy, z), (a0, yy, zz), (a0, y, zz)], 'plaster')
for x, y, xx, yy in ((a0, 0, 15., h), (23., 0, a1, h), (15., 0, 23., .55), (15., 2.6, 23., h)): sheet([(x, y, b0), (x, yy, b0), (xx, yy, b0), (xx, y, b0)], 'plaster')
# frames: door to the balcony, long window
f = .06
for z in (427., 431.6 - f): box(12.99, 0, z, 13.33, 2.55, z + f, 'black', .004)
box(12.99, 2.55 - f, 427., 13.33, 2.55, 431.6, 'black', .004); box(12.99, 0, 427., 13.33, .022, 431.6, 'steel', .004); box(13.10, 0, 429.27, 13.20, 2.5, 429.33, 'black', .004); box(13.10, .02, 429.3, 13.20, .08, 431.56, 'black', .004); box(13.06, .95, 429.35, 13.10, 1.25, 429.37, 'brass', .004)
for x in (15., 23. - f): box(x, .55, 424.99, x + f, 2.6, 425.33, 'black', .004)
box(15., 2.6 - f, 424.99, 23., 2.6, 425.33, 'black', .004); box(14.95, .52, 424.97, 23.05, .575, 425.42, 'oak', .006)
for k in range(1, 5): x = 15 + 8 * k / 5; box(x - .022, .57, 425.10, x + .022, 2.56, 425.20, 'black', .003)
box(15.05, 1.98, 425.115, 22.95, 2.015, 425.185, 'black', .003)
# skirting, ceiling beams, the pipe that every old building has
box(X0, 0, b1 - .02, 19.28, .11, Z1, 'white', .004); box(X0, 0, 431.62, a0 + .02, .11, Z1, 'white', .004); box(X0, 0, Z0, a0 + .02, .11, 426.98, 'white', .004); box(X0, 0, Z0, 14.98, .11, b0 + .02, 'white', .004); box(15., 0, Z0, 22.7, .11, b0 + .02, 'white', .004); box(a1 - .02, 0, 429., X1, .11, 433.58, 'white', .004)
for x in (16.2, 19.6, 23.): box(x - .09, H - .24, Z0, x + .09, H, Z1, 'walnut', .012)
rod((X0, 2.78, 434.22), (X1, 2.78, 434.22), .075, 'steel', 14); [rod((x - .03, 2.78, 434.22), (x + .03, 2.78, 434.22), .088, 'steel', 14) for x in (14.8, 17.6, 20.4)]

# --- sofa
box(14.10, .10, 433.10, 16.90, .27, 434.34, 'sofa', .03, 3); [box(x, 0, z, x + .05, .10, z + .05, 'walnut', .005) for x in (14.18, 16.77) for z in (433.18, 434.2)]
soft(14.345, .25, 433.06, 15.50, .45, 433.84, 'sofa', puff=.28); soft(15.50, .25, 433.06, 16.655, .45, 433.84, 'sofa', puff=.28)
box(14.13, .2, 433.98, 16.87, .84, 434.36, 'sofa', .06, 4); soft(14.36, .43, 433.70, 15.49, .86, 434.02, 'sofa', puff=.35); soft(15.51, .43, 433.70, 16.64, .86, 434.02, 'sofa', puff=.35)
box(14.10, .2, 433.08, 14.34, .62, 434.34, 'sofa', .055, 4); box(16.66, .2, 433.08, 16.90, .62, 434.34, 'sofa', .055, 4)
soft(14.40, .44, 433.52, 14.82, .84, 433.72, 'mustard', 8, .75); soft(16.18, .44, 433.50, 16.60, .82, 433.70, 'pinkcloth', 8, .75)
soft(15.62, .435, 433.03, 16.10, .48, 433.75, 'mustard', 8, .2); soft(15.62, .12, 433.02, 16.10, .46, 433.07, 'mustard', 8, .2)
# coffee table, rug
box(13.75, .006, 430.75, 17.35, .022, 433.35, 'rug', .004, 1); box(14.75, .345, 431.55, 16.15, .40, 432.20, 'oak', .012, 3); box(14.83, .12, 431.62, 16.07, .145, 432.13, 'oak', .006)
[box(x, .02, z, x + .045, .35, z + .045, 'black', .004) for x in (14.80, 16.055) for z in (431.60, 432.105)]
box(15.55, .40, 431.68, 15.83, .425, 431.90, 'plum', .003, 1); box(15.57, .425, 431.69, 15.82, .445, 431.88, 'peach', .003, 1); lathe(15.05, 431.86, [(.03, .40), (.038, .405), (.04, .49), (.034, .492), (.032, .43), (0, .428)], 'mint', 20); box(14.90, .145, 431.72, 15.25, .175, 431.98, 'grey', .003, 1); box(14.92, .175, 431.74, 15.24, .20, 431.96, 'rose', .003, 1)
# floor lamp in the corner
lathe(13.66, 434.02, [(.15, .0), (.15, .02), (.02, .03), (.012, .04), (.012, 1.50), (0, 1.5)], 'black'); lathe(13.66, 434.02, [(.20, 1.36), (.15, 1.68), (.145, 1.68), (.195, 1.36)], 'shade', 28)

# --- kitchen: counter, cupboards, fridge, island
x = 19.30
for k, w in enumerate((.6, .6, .9, .6, .6, .9, .6)):
    if k == 4: box(x + .006, .12, 433.755, x + w - .006, .85, 433.80, 'black', .006); rod((x + .08, .74, 433.72), (x + w - .08, .74, 433.72), .011, 'steel'); box(x + .08, .22, 433.748, x + w - .08, .62, 433.76, 'screen', .004)
    else:
        parts = 3 if k in (1, 6) else 1
        for q in range(parts): y0, y1 = .12 + .73 * q / parts, .12 + .73 * (q + 1) / parts; box(x + .005, y0 + .004, 433.77, x + w - .005, y1 - .004, 433.80, 'green', .005); rod((x + w / 2 - .07, y1 - .05, 433.752), (x + w / 2 + .07, y1 - .05, 433.752), .007, 'brass', 8)
    x += w
box(19.30, .10, 433.80, 24.10, .87, 434.40, 'green', .004); box(19.32, 0, 433.86, 24.10, .10, 434.40, 'black', .002); box(19.28, .87, 433.745, 24.12, .915, 434.40, 'stone', .008, 3); sheet([(19.3, .9, b1 - .006), (19.3, 1.52, b1 - .006), (24.15, 1.52, b1 - .006), (24.15, .9, b1 - .006)], 'tiles')
box(19.30, 1.50, 434.08, 24.10, 2.30, 434.40, 'green', .004)
for k in range(8): x = 19.30 + .6 * k; box(x + .005, 1.505, 434.045, x + .595, 2.295, 434.08, 'green', .005); q = x + (.54 if k % 2 == 0 else .06); rod((q, 1.56, 434.03), (q, 1.70, 434.03), .007, 'brass', 8)
box(20.52, .895, 433.86, 21.36, .925, 434.30, 'steel', .008); box(20.56, .90, 433.90, 21.32, .927, 434.26, 'black', .02); pipe([(20.94, .91, 434.33), (20.94, 1.19, 434.33), (20.94, 1.25, 434.28), (20.94, 1.25, 434.14), (20.94, 1.20, 434.11)], .013, 'brass', 10); rod((21.02, .92, 434.33), (21.02, .98, 434.33), .012, 'brass')
box(22.02, .914, 433.85, 22.58, .922, 434.32, 'screen', .003, 1); [lathe(22.16 + .28 * a, 433.98 + .22 * b, [(.08, .922), (.08, .9235), (0, .9235)], 'grey', 24) for a in (0, 1) for b in (0, 1)]
lathe(22.44, 434.20, [(.085, .925), (.09, .94), (.085, 1.05), (.05, 1.10), (.012, 1.105), (.015, 1.125), (0, 1.13)], 'rose', 24); pipe([(22.36, 1.08, 434.20), (22.36, 1.18, 434.20), (22.52, 1.18, 434.20), (22.52, 1.08, 434.20)], .008, 'black')
for k, (q, w) in enumerate((('oak_v', .30), ('walnut', .24))): box(23.05 + .06 * k, .915, 434.30 - .03 * k, 23.05 + .06 * k + w, 1.33 - .05 * k, 434.325 - .03 * k, q, .008)
[lathe(19.55 + .13 * k, 434.24, [(.045, .915), (.048, .92), (.048, 1.03 + .03 * k), (.04, 1.04 + .03 * k), (.04, 1.06 + .03 * k), (0, 1.062 + .03 * k)], q, 18) for k, q in enumerate(('paper', 'mint', 'gold'))]
box(24.18, .03, 433.66, 25.0, 2.05, 434.40, 'mint', .035, 4); box(24.185, .06, 433.60, 24.985, 1.30, 433.67, 'mint', .03, 4); box(24.185, 1.32, 433.60, 24.985, 2.045, 433.67, 'mint', .03, 4); [rod((24.27, a, 433.56), (24.27, b, 433.56), .012, 'steel') for a, b in ((.85, 1.22), (1.40, 1.70))]
[box(24.45 + .16 * k, 1.52 + .11 * (k % 2), 433.594, 24.56 + .16 * k, 1.66 + .11 * (k % 2), 433.60, q, 0) for k, q in enumerate(('paper', 'peach', 'gold'))]
box(19.78, .06, 431.17, 22.22, .885, 431.86, 'oak_v', .006); box(19.82, 0, 431.21, 22.18, .07, 431.82, 'black', .002); box(19.70, .885, 431.10, 22.30, .94, 431.95, 'stone', .010, 3)
lathe(21.75, 431.55, [(.06, .94), (.13, .975), (.17, 1.03), (.162, 1.03), (.12, .985), (0, .965)], 'oak', 28); [lathe(21.75 + .065 * math.cos(k * 2.1), 431.55 + .065 * math.sin(k * 2.1), [(0, .97), (.03, .985), (.042, 1.01), (.034, 1.045), (.008, 1.052), (0, 1.05)], ('rose', 'gold', 'mint')[k], 14) for k in range(3)]
lathe(20.35, 431.45, [(.03, .94), (.04, .945), (.042, 1.03), (.036, 1.032), (.034, .97), (0, .965)], 'peach', 20); box(20.55, .94, 431.35, 20.86, .952, 431.58, 'paper', .002, 1); box(20.56, .952, 431.36, 20.72, .958, 431.57, 'plum', .002, 1)
for x in (20.28, 21.58):
    lathe(x, 430.63, [(.165, .60), (.18, .615), (.18, .645), (.16, .66), (0, .655)], 'oak', 26)
    for k in range(4): a = math.pi / 4 + k * R; c, s = math.cos(a), math.sin(a); rod((x + .10 * c, .61, 430.63 + .10 * s), (x + .165 * c, 0, 430.63 + .165 * s), .012, 'black')
    [rod((x + .137 * math.cos(math.pi / 4 + k * R), .26, 430.63 + .137 * math.sin(math.pi / 4 + k * R)), (x + .137 * math.cos(math.pi / 4 + k * R + R), .26, 430.63 + .137 * math.sin(math.pi / 4 + k * R + R)), .007, 'black', 6) for k in range(4)]
PEND = (20.35, 21.65)
for x in PEND: rod((x, 2.06, 431.52), (x, H, 431.52), .004, 'black', 6); lathe(x, 431.52, [(.19, 1.86), (.185, 1.93), (.10, 2.02), (.03, 2.07), (0, 2.075)], 'brass', 30); lathe(x, 431.52, [(0, 1.862), (.05, 1.868), (.062, 1.90), (.05, 1.95), (.02, 1.99)], 'shade', 18)

# --- bed, night stand
box(22.75, .06, 425.45, 24.95, .24, 427.15, 'walnut', .012, 3); [box(x, 0, z, x + .07, .07, z + .07, 'black', .004) for x in (22.85, 24.8) for z in (425.5, 427.03)]
box(24.88, 0, 425.40, 25., 1.15, 427.20, 'walnut', .02, 3); soft(22.80, .22, 425.49, 24.90, .46, 427.11, 'sheet', puff=.10, crease=.002)
soft(22.74, .36, 425.42, 24.22, .535, 427.18, 'duvet', 17, .30, .014); soft(24.05, .47, 425.44, 24.34, .555, 427.16, 'sheet', 9, .35, .006); [soft(24.36, .44, z, 24.86, .60, z + .74, 'sheet', 10, .55) for z in (425.54, 426.33)]
soft(22.72, .50, 425.41, 23.22, .565, 427.19, 'mustard', 11, .18, .010); soft(24.28, .53, 426.10, 24.60, .74, 426.52, 'plum', 8, .7)
box(24.47, .06, 427.34, 24.985, .48, 427.78, 'oak', .01); box(24.45, .10, 427.36, 24.475, .27, 427.76, 'oak', .005); box(24.45, .285, 427.36, 24.475, .455, 427.76, 'oak', .005); [rod((24.44, y, 427.56), (24.42, y, 427.56), .012, 'brass') for y in (.185, .37)]
lathe(24.76, 427.62, [(.06, .48), (.07, .50), (.05, .60), (.015, .66), (.01, .70), (0, .7)], 'clay', 22); lathe(24.76, 427.62, [(.12, .68), (.085, .87), (.08, .87), (.115, .68)], 'shade', 26); box(24.53, .48, 427.40, 24.70, .505, 427.52, 'mint', .003, 1)

# --- shelves with books
[box(24.62, 0, z, 25., 2.10, z + .03, 'oak_v', .003) for z in (427.95, 428.92)]; box(24.985, .05, 427.97, 25., 2.08, 428.93, 'walnut', 0)
SH = [.06, .47, .88, 1.29, 1.70, 2.07]; [box(24.62, y, 427.97, 25., y + .03, 428.93, 'oak', .003) for y in SH]
for k, y in enumerate(SH[:-1]):
    z = 428.0; stop = (428.88, 428.55, 428.88, 428.40, 428.70)[k]
    while z < stop - .06:
        w, hh, d = rnd.uniform(.018, .05), rnd.uniform(.19, .33), rnd.uniform(.15, .22); box(24.70, y + .031, z, 24.70 + d, y + .03 + hh, z + w, rnd.choice(('night', 'plum', 'rose', 'peach', 'mint', 'gold', 'grey', 'paper', 'green', 'clay')), 0); z += w + .0015
lathe(24.80, 428.73, [(.05, .50), (.07, .53), (.075, .60), (.045, .68), (.03, .74), (.036, .75), (.03, .75), (.02, .7), (0, .7)], 'mint', 24); lathe(24.80, 428.66, [(.035, 1.32), (.06, 1.36), (.05, 1.48), (.03, 1.5), (0, 1.5)], 'gold', 6, 10.)     # a hexagon, for the first gate
def plant(x, y, z, s, n, m='leaf'):
    for k in range(n):
        a = k * 2.399 + rnd.random() * .5; up = rnd.uniform(.5, 1.) * s; out = rnd.uniform(.35, .95) * s * (1.25 - .7 * up / s); bm = bmesh.new(); rows = []; W = s * rnd.uniform(.08, .13)
        for q in range(7):
            t = q / 6; r_ = out * t; yy = up * math.sin(t * 2.0) - .16 * s * t * t; w = W * math.sin(math.pi * min(1, t * .93 + .05)) ** .8; c, sn = math.cos(a), math.sin(a); p = (x + r_ * c, y + yy, z + r_ * sn)
            rows.append([bm.verts.new(B((p[0] - sn * w * e, p[1] + abs(e) * w * .35, p[2] + c * w * e))) for e in (-1, 0, 1)])
        for u, v in zip(rows, rows[1:]):
            for e in (0, 1): bm.faces.new((u[e], u[e + 1], v[e + 1], v[e]))
        g = bmesh.ops.duplicate(bm, geom=list(bm.faces)); top = [f for f in bm.faces]; bmesh.ops.reverse_faces(bm, faces=[f for f in g['geom'] if isinstance(f, bmesh.types.BMFace)])
        for v in [v for v in g['geom'] if isinstance(v, bmesh.types.BMVert)]: v.co.z -= .0015
        me = bpy.data.meshes.new('leaf'); [setattr(f, 'smooth', True) for f in bm.faces]; bm.to_mesh(me); bm.free(); o = bpy.data.objects.new('leaf', me); me.materials.append(MATS[m][0]); o['mat'] = m; scene.collection.objects.link(o); OBJ.append(o)
def pot(x, y, z, r, hh, m='clay'): lathe(x, z, [(r * .72, y), (r, y + hh), (r * 1.06, y + hh), (r * 1.06, y + hh * .86), (r * .9, y + hh * .86), (r * .88, y + hh * .8), (0, y + hh * .8)][:3] + [(r * .92, y + hh), (r * .9, y + hh * .85), (0, y + hh * .85)], m, 22)
pot(18.05, 0, 434.02, .19, .34); plant(18.05, .28, 434.02, .95, 17); pot(24.80, 1.732, 428.80, .06, .10, 'paper'); plant(24.80, 1.81, 428.80, .22, 13); pot(21.9, .576, 425.36, .075, .13, 'mint'); plant(21.9, .69, 425.36, .30, 13); pot(18.6, .576, 425.36, .06, .10); plant(18.6, .66, 425.36, .24, 11)

# --- desk under the window: where the gear gets mended
box(15.30, .69, 425.40, 17.40, .74, 426.12, 'oak', .008, 3)
for x in (15.30, 17.34): box(x, 0, 425.42, x + .05, .69, 425.47, 'black', .004); box(x, 0, 426.05, x + .05, .69, 426.10, 'black', .004); box(x, .02, 425.47, x + .05, .07, 426.05, 'black', .004); box(x, .62, 425.47, x + .05, .69, 426.05, 'black', .004)
box(16.02, .74, 425.60, 16.32, .755, 425.80, 'black', .004); box(16.15, .755, 425.58, 16.19, .95, 425.61, 'black', .004); box(15.82, .86, 425.60, 16.52, 1.27, 425.625, 'black', .008); sheet([(15.84, .88, 425.627), (16.50, .88, 425.627), (16.50, 1.25, 425.627), (15.84, 1.25, 425.627)], 'screen'); box(15.95, .74, 425.86, 16.40, .757, 426.0, 'grey', .004)
def spool(p, ax, m, r=.10):                                      # a winch disc like the ones on your arms
    p = np.array(p, float); ax = np.array(ax, float); [rod(p + ax * a, p + ax * b, q, k, 26) for a, b, q, k in ((0, .010, r, 'brass'), (.010, .034, r * .80, m), (.034, .044, r, 'brass'), (.044, .054, r * .3, 'black'))]
spool((16.92, .74, 425.80), (0, 1, 0), 'paper', .11); spool((17.14, .74, 425.64), (0, 1, 0), 'rose', .08); rod((16.72, .748, 426.02), (16.98, .748, 426.05), .007, 'steel'); rod((16.98, .75, 426.05), (17.09, .752, 426.062), .013, 'rose'); lathe(15.47, 425.58, [(.075, .74), (.075, .755), (.01, .762), (.008, 1.0), (0, 1.0)], 'black', 20); rod((15.47, 1.0, 425.58), (15.66, 1.16, 425.68), .007, 'black'); rod((15.655, 1.17, 425.677), (15.70, 1.08, 425.70), .02, 'mustard', 18, .065); rod((15.699, 1.083, 425.70), (15.704, 1.073, 425.702), .058, 'shade', 18)
box(15.55, 0, 425.50, 16.05, .32, 425.92, 'card', .004); box(15.50, .30, 425.47, 16.10, .345, 425.95, 'card', .003); box(16.72, 0, 425.55, 17.14, .26, 425.95, 'card', .004)

# --- walls: a map of the island with the three routes, a print, spare spools on hooks
def frame(x0, y0, x1, y1, m, wall='south', d=.03):
    P = (lambda u, y, w: (u, y, b1 - w)) if wall == 'south' else (lambda u, y, w: (a0 + w, y, u))
    def b(u0, v0, u1, v1, w0, w1, q, r=0.): p, s = P(u0, v0, w0), P(u1, v1, w1); return box(*[min(a, c) for a, c in zip(p, s)], *[max(a, c) for a, c in zip(p, s)], q, r)
    b(x0 - .03, y0 - .03, x1 + .03, y0, 0, d, m, .003); b(x0 - .03, y1, x1 + .03, y1 + .03, 0, d, m, .003); b(x0 - .03, y0, x0, y1, 0, d, m, .003); b(x1, y0, x1 + .03, y1, 0, d, m, .003); return b
b = frame(14.55, 1.28, 16.45, 2.42, 'black'); y = 1.28                                                                  # sunset over a skyline
for k, (q, hh) in enumerate((('rose', .42), ('peach', .16), ('rose', .12), ('plum', .20), ('night', .24))): b(14.55, y, 16.45, y + hh, 0, .010, q); y += hh
bm = bmesh.new(); bmesh.ops.create_circle(bm, cap_ends=True, radius=.24, segments=40); [setattr(v, 'co', Vector((15.62 + v.co.x, -(b1 - .013), 1.75 + v.co.y))) for v in bm.verts]; [f.normal_flip() for f in bm.faces if f.normal.y < 0 or True and (f.normal_update() or f.normal.y < 0)]; me = bpy.data.meshes.new('sun'); bm.to_mesh(me); me.materials.append(MATS['sun'][0]); o = bpy.data.objects.new('sun', me); o['mat'] = 'sun'; scene.collection.objects.link(o); OBJ.append(o)
x = 14.55
while x < 16.44: w = min(rnd.uniform(.07, .17), 16.45 - x); hh = rnd.uniform(.16, .52) * (.75 if abs(x - 15.6) < .25 else 1.05); b(x, 1.28, x + w, 1.28 + hh, .010, .017, 'plum' if rnd.random() < .4 else 'night'); x += w
b = frame(16.95, 1.35, 17.55, 2.25, 'oak'); b(16.95, 1.35, 17.55, 2.25, 0, .010, 'mint')
for k in range(6): b(17.25 - .035, 1.47 + .115 * k, 17.25 + .035, 1.47 + .115 * k + .06, .010, .014, ('gold', 'paper')[k % 2])
b = frame(432.0, 1.05, 433.35, 2.35, 'oak', 'west'); b(432.0, 1.05, 433.35, 2.35, 0, .010, 'paper')                                 # the map
for i in range(6):
    for j in range(7): u, v = 432.08 + .205 * i, 1.13 + .17 * j; rnd.random() < .93 and b(u, v, u + .165, v + .13, .010, .013, rnd.choice(('grey', 'card', 'paper', 'grey', 'mint') if (i, j) in ((2, 3), (3, 3)) else ('grey', 'card', 'grey')))
for pts, q in ((((432.265, 1.12), (432.265, 2.29)), 'gold'), (((432.06, 1.455), (432.675, 1.455), (432.675, 1.965), (433.29, 1.965)), 'rose'), (((433.085, 1.10), (433.085, 1.795), (432.47, 1.795), (432.47, 2.29)), 'plum')):
    for (u0, v0), (u1, v1) in zip(pts, pts[1:]): b(min(u0, u1) - .012, min(v0, v1) - .012, max(u0, u1) + .012, max(v0, v1) + .012, .013, .018, q)
box(X0, 1.62, 425.55, a0 + .02, 1.72, 426.85, 'oak', .004)
for k, z in enumerate((425.72, 426.05, 426.38, 426.70)): rod((a0, 1.67, z), (a0 + .10, 1.69, z), .008, 'black'); k != 2 and spool((a0 + .025, 1.60, z), (1, 0, 0), ('paper', 'rose', 0, 'mint')[k], .115)
pipe([(a0 + .06, 1.68, 426.38), (a0 + .05, 1.35, 426.30), (a0 + .05, 1.18, 426.36), (a0 + .05, 1.18, 426.42), (a0 + .05, 1.35, 426.47), (a0 + .06, 1.68, 426.385)], .012, 'mustard'); box(13.42, 0, 425.55, 13.72, .11, 425.68, 'rose', .03, 3); box(13.42, 0, 425.74, 13.72, .11, 425.87, 'rose', .03, 3); box(13.42, 0, 425.55, 13.73, .03, 425.68, 'paper', .01); box(13.42, 0, 425.74, 13.73, .03, 425.87, 'paper', .01)       # shoes by the door
# bulbs strung along the window
BULB = []; prev = None
for k in range(33):
    x = 15.05 + 7.9 * k / 32; y = 2.74 - .10 * abs(math.sin(k * math.pi / 8)); p = (x, y, b0 + .035); prev and rod(prev, p, .003, 'black', 5); prev = p
    if k % 2: lathe(x, b0 + .035, [(0, y - .062), (.016, y - .05), (.020, y - .035), (.010, y - .012), (0, y - .01)], 'shade', 10, 60.); BULB.append((x, y - .035, b0 + .04))
say(len(OBJ), 'pieces')

# --- one mesh, one unwrap
bpy.ops.object.select_all(action='DESELECT')
for o in OBJ:
    at = o.data.attributes.new('info', 'FLOAT_COLOR', 'POINT'); _, g, dn, sh = MATS[o['mat']]; v = 0. if sh else max(.1, g); at.data.foreach_set('color', np.tile(np.array([v, dn, 0, 1], 'f4'), len(o.data.vertices))); o.select_set(True)
bpy.context.view_layer.objects.active = OBJ[0]; bpy.ops.object.join(); home = bpy.context.object; home.name = 'home'; me = home.data
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.quads_convert_to_tris(); bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0., correct_aspect=False, scale_to_bounds=False); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.average_islands_scale(); bpy.ops.object.mode_set(mode='OBJECT')
nl = len(me.loops); lv = np.empty(nl, 'i4'); me.loops.foreach_get('vertex_index', lv); info = np.empty(len(me.vertices) * 4, 'f4'); me.attributes['info'].data.foreach_get('color', info); info = info.reshape(-1, 4)
uv = np.empty(nl * 2, 'f4'); me.uv_layers.active.data.foreach_get('uv', uv); uv = uv.reshape(-1, 2) * info[lv, 1:2]; me.uv_layers.active.data.foreach_set('uv', uv.ravel())        # more texels where you look
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.pack_islands(rotate=True, margin_method='FRACTION', margin=.0012, shape_method='AABB' if QUICK else 'CONCAVE'); bpy.ops.object.mode_set(mode='OBJECT'); say('unwrapped', len(me.polygons), 'triangles')

# --- write the mesh
def write():
    n = np.empty(nl * 3, 'f4'); me.corner_normals.foreach_get('vector', n); n = n.reshape(-1, 3); co = np.empty(len(me.vertices) * 3, 'f4'); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3); me.uv_layers.active.data.foreach_get('uv', q := np.empty(nl * 2, 'f4')); q = q.reshape(-1, 2)
    P = co[lv]; g = lambda a: np.stack([a[:, 0], a[:, 2], -a[:, 1]], 1); full = np.concatenate([g(P), g(n), q, info[lv, :1]], 1).astype('<f4'); full[:, 1] += FLOOR
    _, first, inv = np.unique(np.round(full, 5), axis=0, return_index=True, return_inverse=True); f = full[first]; idx = inv.reshape(-1, 3)[:, ::-1].astype('<i4'); u = f[:, 6:8]; print('uv range', u.min(0), u.max(0))
    s = lambda t: struct.pack('<B', len(t)) + t.encode(); out = b'DSK1' + struct.pack('<ii', 0, 1) + s('home') + struct.pack('<iii', len(f), idx.size, 0) + idx.tobytes() + f[:, :3].tobytes() + f[:, 3:6].tobytes() + np.tile(np.array([1, 0, 0, 1], '<f4'), len(f)).tobytes() + u.astype('<f4').tobytes() + f[:, 8].tobytes()
    open(RES + '/Models/home.bytes', 'wb').write(out); say('home.bytes', len(f), 'corners', len(idx), 'triangles', len(out) // 1024, 'KB')
write()

# --- light
scene.render.engine = 'CYCLES'; C = scene.cycles; C.device = 'CPU'; C.max_bounces = 8; C.diffuse_bounces = 7; C.sample_clamp_indirect = 6; scene.render.bake.margin = 8; scene.render.bake.margin_type = 'EXTEND'; scene.world = bpy.data.worlds.new('w'); scene.view_settings.view_transform = 'Raw'
def area(p, to, w, hh, power):
    l = bpy.data.lights.new('a', 'AREA'); l.shape = 'RECTANGLE'; l.size = w; l.size_y = hh; l.energy = power; o = bpy.data.objects.new('a', l); o.location = B(p); o.rotation_euler = (B(to) - B(p)).to_track_quat('-Z', 'Y').to_euler(); scene.collection.objects.link(o); return o
def point(p, power, r=.05): l = bpy.data.lights.new('p', 'POINT'); l.energy = power; l.shadow_soft_size = r; o = bpy.data.objects.new('p', l); o.location = B(p); scene.collection.objects.link(o); return o
DAY = [area((12.95, 1.27, 429.3), (20, .9, 429.3), 4.5, 2.5, 200), area((19., 1.6, 424.95), (19., .9, 430.), 7.9, 2.0, 270)]
def spot(p, power, ang=125, r=.05): l = bpy.data.lights.new('s', 'SPOT'); l.energy = power; l.spot_size = math.radians(ang); l.spot_blend = .8; l.shadow_soft_size = r; o = bpy.data.objects.new('s', l); o.location = B(p); scene.collection.objects.link(o); return o
LAMP = [spot((x, 1.855, 431.52), 95) for x in PEND] + [point((13.66, 1.70, 434.02), 44, .07), point((13.66, 1.33, 434.02), 24, .07), point((24.76, .89, 427.62), 16, .04), point((24.76, .66, 427.66), 9, .04), spot((15.71, 1.065, 425.705), 15, 130, .03)] + [point(p, 1.1, .02) for p in BULB[::2]] + [area((21.7, 1.49, 434.18), (21.7, .9, 434.18), 4.6, .02, 10)]
def bake(name, size, samples, lights, kind):
    im = bpy.data.images.new(name, size, size, float_buffer=True, alpha=False); im.colorspace_settings.name = 'Non-Color'
    for m, *_ in MATS.values(): m.node_tree.nodes['bake'].image = im
    for l in DAY + LAMP: l.hide_render = l not in lights
    C.samples = samples; C.use_adaptive_sampling = False; bpy.ops.object.select_all(action='DESELECT'); home.select_set(True); bpy.context.view_layer.objects.active = home; bpy.ops.object.bake(type='DIFFUSE', pass_filter=kind, use_clear=True)
    a = np.empty(size * size * 4, 'f4'); im.pixels.foreach_get(a); say(name); return np.ascontiguousarray(a.reshape(size, size, 4)[::-1, :, :3])
from PIL import Image
big, small, spp = (1024, 512, 24) if QUICK else (4096, 2048, 40)
srgb = lambda c: np.where(c < .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - .055); save = lambda a, n: Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype('u1')).save(f'{RES}/Textures/home_{n}.png', optimize=True)
save(srgb(bake('albedo', big, 4, [], {'COLOR'})), 'albedo')
TMP = os.environ.get('TMPDIR', '/tmp')
for n, lights in (('day', DAY), ('lamp', LAMP)):
    a = bake(n, small, spp, lights, {'DIRECT', 'INDIRECT'}); np.save(f'{TMP}/home_{n}.npy', a); r = subprocess.run([sys.executable, os.path.join(os.path.dirname(os.path.abspath(__file__)), 'denoise.py'), f'{TMP}/home_{n}.npy', f'{TMP}/home_{n}_clean.npy'], capture_output=True, text=True); print(r.stdout, r.stderr[-400:])
    if r.returncode == 0: a = np.load(f'{TMP}/home_{n}_clean.npy')
    print(n, 'median', np.median(a), 'p99', np.percentile(a, 99)); save(np.sqrt(np.clip(a / 4, 0, 1)), n)
say('done')
