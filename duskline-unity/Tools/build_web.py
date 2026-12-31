"""Models the splat a web leaves on a wall. Writes Resources/Models/web.bytes, in the same layout as cars.bytes.
python build_web.py     needs numpy and Blender's bpy; it also runs inside Blender and leaves the model in the scene."""
import math, os, struct
import numpy as np
import bpy, bmesh
from mathutils import Matrix
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../Assets/Duskline/Resources/Models/web.bytes')
TRIS = 2200


def web():
    """Threads pulled off the wall into a low tent, cross threads sagging between them, all fused into one wet skin. Blender axes, z off the wall."""
    r = np.random.default_rng(12); cu = bpy.data.curves.new('Web', 'CURVE'); cu.dimensions = '3D'; cu.bevel_depth = 1.; cu.bevel_resolution = 2; put = bpy.context.scene.collection.objects.link
    def thread(P, R):
        s = cu.splines.new('POLY'); s.points.add(len(P) - 1)
        for q, p, w in zip(s.points, P, R): q.co = (*p, 1); q.radius = w
    n = 11; ang = (np.arange(n) + r.uniform(-.26, .26, n)) * 2 * math.pi / n; far = r.uniform(.40, .62, n); far[::3] *= 1.18
    def at(k, d):
        a, f = ang[k % n], min(d / far[k % n], 1); return np.array([math.cos(a) * d, math.sin(a) * d, .075 * (1 - f) ** 2.2 + .007])      # a tent, steep in the middle
    for k in range(n):
        d = np.linspace(0, far[k], 12); thread([at(k, q) for q in d], .013 * (1 - d / far[k]) ** 1.6 + .0085)
        thread([at(k, far[k] - .012), at(k, far[k] + .016)], [.017, .012])                      # a foot where it sticks
    for d, w in ((.13, .0085), (.235, .0078), (.345, .0070), (.46, .0062)):
        for k in range(n):
            a, b = d * r.uniform(.92, 1.08), d * r.uniform(.92, 1.08)
            if a > far[k] * .96 or b > far[(k + 1) % n] * .96: continue                           # the short ones do not reach the outer rings
            p, q = at(k, a), at(k + 1, b); t = np.linspace(0, 1, 7)[:, None]; mid = 4 * t * (1 - t); P = p + (q - p) * t
            P[:, :2] *= 1 - .13 * mid; P[:, 2] = np.maximum(P[:, 2] - .004 * mid[:, 0], .006); thread(P, w * (1.45 - .45 * mid[:, 0]))      # thicker where it joins
    for _ in range(9):                                                                          # spatter
        a, d = r.uniform(0, 2 * math.pi), r.uniform(.30, .72); p = np.array([math.cos(a) * d, math.sin(a) * d, .004]); thread([p, p + [.006, .004, 0]], [r.uniform(.014, .024)] * 2)
    tubes = bpy.data.objects.new('Threads', cu); put(tubes); me = bpy.data.meshes.new_from_object(tubes.evaluated_get(bpy.context.evaluated_depsgraph_get())); bpy.data.objects.remove(tubes); bpy.data.curves.remove(cu)
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary]); bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=12, radius=1., matrix=Matrix.LocRotScale((0, 0, .048), None, (.078, .072, .052)))
    for v in bm.verts: v.co.z = max(v.co.z, 0)
    bm.to_mesh(me); bm.free(); ob = bpy.data.objects.new('Web', me); put(ob)
    def bake():
        done = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get())); ob.modifiers.clear(); ob.data = done
    m = ob.modifiers.new('fuse', 'REMESH'); m.mode = 'VOXEL'; m.voxel_size = .0042; m = ob.modifiers.new('wet', 'SMOOTH'); m.factor = .6; m.iterations = 5; bake()
    ob.data.calc_loop_triangles(); m = ob.modifiers.new('thin', 'DECIMATE'); m.ratio = TRIS / len(ob.data.loop_triangles); bake()
    ob.data.shade_smooth(); return ob


def pack(ob):
    me = ob.data; me.calc_loop_triangles(); t = np.array([q.vertices[:] for q in me.loop_triangles]); v = np.array([q.co[:] for q in me.vertices]); n = np.array([q.normal[:] for q in me.vertices])
    v, n = (np.stack([q[:, 0], q[:, 2], -q[:, 1]], 1) for q in (v, n)); s = b'Web'; print(f'Web {len(t)} triangles {len(v)} corners, {np.ptp(v[:, 0]):.2f} m wide')
    open(OUT, 'wb').write(b'DSKC' + struct.pack('<i', 1) + struct.pack('<B', len(s)) + s + struct.pack('<ii', len(v), t.size) + t[:, ::-1].astype('<u2').tobytes() + v.astype('<f4').tobytes() + n.astype('<f4').tobytes() + b'\xff' * (4 * len(v)))


if __name__ == '__main__': pack(web())
