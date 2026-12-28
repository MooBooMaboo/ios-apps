"""Draws the frames Frame.Dump wrote, with the game's own shaders put through a stand-in for URP.
Needs glslangValidator, spirv-cross and moderngl. python picture.py <folder> [names...] [--size WxH] [--ss 2]"""
import json, os, re, struct, subprocess, sys
import numpy as np, moderngl
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
SH = HERE + '/../Assets/Duskline/Resources/Shaders'
SEM = {'POSITION': 'p', 'NORMAL': 'n', 'TANGENT': 't', 'COLOR': 'c', 'TEXCOORD0': '0', 'TEXCOORD1': '1', 'TEXCOORD2': '2', 'TEXCOORD3': '3'}

WEIGH = None        # cost.py hangs its counter in here
SOLID = False       # and may leave out what is see-through
class Prog: pass
def build(ctx, name, tmp):
    src = open(f'{SH}/{name}.shader').read()
    inc = f'{tmp}/inc/Packages/com.unity.render-pipelines.universal/ShaderLibrary'
    os.makedirs(inc, exist_ok=True); open(inc + '/Core.hlsl', 'w').write(open(HERE + '/FakeCore.hlsl').read())
    body = re.search(r'HLSLPROGRAM(.*?)ENDHLSL', src, re.S).group(1)
    line = src[:src.index('HLSLPROGRAM')].count('\n') + 1
    f = f'{tmp}/{name}.hlsl'; open(f, 'w').write('\n' * (line - 1) + re.sub(r'#pragma [^\n]*', '', body))
    code = {}; refl = {}
    for st in ('vert', 'frag'):
        r = subprocess.run(['glslangValidator', '-D', '-V', '-Dhalf=min16float', '-Dhalf2=min16float2', '-Dhalf3=min16float3', '-Dhalf4=min16float4', '-S', st, '-e', st, '--auto-map-bindings', '--auto-map-locations', '-I' + SH, '-I' + tmp + '/inc', '-o', f'{f}.{st}.spv', f], capture_output=True, text=True)
        if r.returncode: raise SystemExit(name + ' ' + st + '\n' + '\n'.join(l for l in r.stdout.split('\n') if 'ERROR' in l)[:3000])
        if WEIGH and st == 'frag': WEIGH(name, f'{f}.{st}.spv')
        a = ['spirv-cross', f'{f}.{st}.spv', '--version', '330', '--no-es', '--output', f'{f}.{st}'] + (['--fixup-clipspace'] if st == 'vert' else [])
        subprocess.run(a, check=True)
        refl[st] = json.loads(subprocess.run(['spirv-cross', f'{f}.{st}.spv', '--reflect'], capture_output=True, text=True).stdout)
        t = re.sub(r'binding = \d+(, )?', '', open(f'{f}.{st}').read()).replace('layout()', '')
        if st == 'frag':
            for v in re.findall(r'^(?:flat )?in \w+ i_(\w+);', t, re.M): t = re.sub(rf'\bi_{v}\b', f'_entryPointOutput_{v}', t)
        else:                                       # flat has to match on both sides
            pass
        code[st] = t
    flat = re.findall(r'^flat in \w+ (\w+);', code['frag'], re.M)
    for v in flat: code['vert'] = re.sub(rf'^(?:flat )?out (\w+) {v};', rf'flat out \1 {v};', code['vert'], flags=re.M)
    p = Prog(); p.gl = ctx.program(vertex_shader=code['vert'], fragment_shader=code['frag'])
    p.blocks = {}
    for st in refl:
        types = refl[st].get('types', {})
        for u in refl[st].get('ubos', []):
            ty = types[u['type']]; p.blocks[u['name'].replace('$', '_')] = (u['block_size'], {m['name']: (m['offset'], m['type']) for m in ty['members']})
    struct_a = re.search(r'struct A \{(.*?)\}', body, re.S).group(1)
    p.attrs = {'i_' + n: SEM[s] for n, s in re.findall(r'(\w+) : (\w+);', struct_a) if s in SEM}
    p.cull = re.search(r'Cull (\w+)', src).group(1) != 'Off'; p.zwrite = 'ZWrite On' in src; p.ztest = 'ZTest Always' not in src
    b = re.search(r'Blend (.*)', src); p.blend = b.group(1).strip() if b else ''
    q = re.search(r'"Queue" = "(\w+)([+-]\d+)?"', src); p.queue = {'Background': 1000, 'Geometry': 2000, 'AlphaTest': 2450, 'Transparent': 3000}[q.group(1)] + int(q.group(2) or 0)
    p.a2c = 'AlphaToMask On' in src
    p.defaults = {n: [float(x) for x in v.strip('()').split(',')] if v.startswith('(') else float(v) for n, v in re.findall(r'(_\w+) \("[^"]*", \w+\) = (\([^)]*\)|-?[\d.]+)', src)}
    p.texdef = dict(re.findall(r'(_\w+) \("[^"]*", 2D\) = "(\w+)"', src))
    return p

class Drawer:
    def __init__(s, folder):
        s.dir = folder; s.ctx = moderngl.create_context(standalone=True, backend='egl'); s.progs = {}; s.meshes = {}; s.tex = {}
        s.tmp = f'/tmp/duskline_glsl/{os.getpid()}'; os.makedirs(s.tmp, exist_ok=True)
        s.grey = s.ctx.texture((1, 1), 4, bytes([128, 128, 128, 255])); s.black = s.ctx.texture((1, 1), 4, bytes([0, 0, 0, 255])); s.white = s.ctx.texture((1, 1), 4, bytes([255] * 4))
    def prog(s, n):
        if n not in s.progs: s.progs[n] = build(s.ctx, n, s.tmp)
        return s.progs[n]
    def mesh(s, f):
        if f in s.meshes: return s.meshes[f]
        b = open(f'{s.dir}/{f}', 'rb').read(); nv, ni = struct.unpack_from('<ii', b); o = 8
        idx = np.frombuffer(b, '<i4', ni, o); o += 4 * ni; d = {}
        while o < len(b):
            k = chr(b[o]); c = struct.unpack_from('<i', b, o + 1)[0]; o += 5
            d[k] = np.frombuffer(b, '<f4', nv * c, o).reshape(nv, c); o += 4 * nv * c
        if 'p' in d: d['p'] = np.hstack([d['p'], np.ones((nv, 1), 'f4')])
        if 'c' not in d: d['c'] = np.ones((nv, 4), 'f4')
        m = s.meshes[f] = {'ibo': s.ctx.buffer(idx.astype('i4').tobytes()), 'data': d, 'n': ni, 'nv': nv, 'vbo': {}}
        return m
    def texture(s, t, name):
        key = t.get('file') or t['bin']
        if key in s.tex: return s.tex[key]
        if 'file' in t:
            im = Image.open(t['file']); arr = t.get('array'); lin = any(q in key for q in ('_orm', '_normal', 'letters', '_day', '_lamp'))
            im = im.convert('RGBA'); a = np.asarray(im, 'f4')[::-1] / 255.0
            if not lin: a = a.copy(); c = a[..., :3]; a[..., :3] = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
            if arr:                                     # a strip of square layers
                n = im.size[0] // im.size[1]; q = np.stack(np.split(a, n, axis=1)).astype('f2'); x = s.ctx.texture_array((im.size[1], im.size[1], n), 4, q.tobytes(), dtype='f2')
            else: x = s.ctx.texture(im.size, 4, a.astype('f2').tobytes(), dtype='f2')
            x.build_mipmaps(); x.filter = (moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR); x.anisotropy = 4.0
        else:
            fm = {'RHalf': (1, 'f2'), 'RGHalf': (2, 'f2'), 'RGBAHalf': (4, 'f2'), 'RGBA32': (4, 'f1'), 'R8': (1, 'f1')}[t['format']]; raw = open(f"{s.dir}/{t['bin']}", 'rb').read()
            if t['format'] == 'RGBA32' and not t['linear']:
                a = np.frombuffer(raw, 'u1').reshape(-1, 4) / 255.0; c = a[:, :3]; a[:, :3] = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4); raw = a.astype('f2').tobytes(); fm = (4, 'f2')
            x = s.ctx.texture((t['w'], t['h']), fm[0], raw, dtype=fm[1], alignment=1)
            if t['mips']: x.build_mipmaps(); x.filter = (moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR); x.anisotropy = 4.0
            else: x.filter = (moderngl.LINEAR, moderngl.LINEAR) if not t['point'] else (moderngl.NEAREST, moderngl.NEAREST)
            x.repeat_x = x.repeat_y = not t['clamp']
        s.tex[key] = x; return x
    def frame(s, file, size, ss=1, over=None):
        fr = json.load(open(file)); w, h = size[0] * ss, size[1] * ss; c = fr['cam']
        x, y, z, q = c['rot']; R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * q), 2 * (x * z + y * q)], [2 * (x * y + z * q), 1 - 2 * (x * x + z * z), 2 * (y * z - x * q)], [2 * (x * z - y * q), 2 * (y * z + x * q), 1 - 2 * (x * x + y * y)]])
        V = np.eye(4); V[:3, :3] = R.T; V[:3, 3] = -R.T @ np.array(c['pos'])
        f = 1 / np.tan(np.radians(c['fov']) / 2); n, fa = c['near'], c['far']
        P = np.array([[f * h / w, 0, 0, 0], [0, f, 0, 0], [0, 0, fa / (fa - n), -n * fa / (fa - n)], [0, 0, 1, 0]]); VP = P @ V
        many = 0 if WEIGH else 4; col = s.ctx.renderbuffer((w, h), 4, samples=many, dtype='f4' if WEIGH else 'f2'); dep = s.ctx.depth_renderbuffer((w, h), samples=many); fbo = s.ctx.framebuffer([col], dep)
        fbo.use(); s.ctx.viewport = (0, 0, w, h); fbo.clear(0, 0, 0, 1, depth=1.0); s.ctx.front_face = 'cw'
        base = dict(fr['globals']); base['_WorldSpaceCameraPos'] = c['pos']; base['unity_MatrixVP'] = VP.flatten().tolist(); base.update(over or {})
        draws = [(s.prog(d['shader']), d) for d in fr['draws']]
        if fr['sky']:
            if 'sky' not in s.meshes:
                v = np.array([[a, b, e] for a in (-1, 1) for b in (-1, 1) for e in (-1, 1)], 'f4'); g = [0, 1, 3, 0, 3, 2, 4, 6, 7, 4, 7, 5, 0, 4, 5, 0, 5, 1, 2, 3, 7, 2, 7, 6, 0, 2, 6, 0, 6, 4, 1, 5, 7, 1, 7, 3]
                s.meshes['sky'] = {'ibo': s.ctx.buffer(np.array(g, 'i4').tobytes()), 'data': {'p': np.hstack([v * 1000, np.ones((8, 1), 'f4')])}, 'n': 36, 'nv': 8, 'vbo': {}}
            m = np.eye(4); m[:3, 3] = c['pos']; draws.append((s.prog(fr['sky']['shader']), {'mesh': 'sky', 'props': fr['sky'].get('props', {}), 'at': [m.flatten().tolist()], 'queue': 2500, 'shader': 'Sky'}))
        far = lambda d: -np.linalg.norm(np.array(d['at'][0]).reshape(4, 4)[:3, 3] - np.array(c['pos']))
        qu = lambda pd: pd[1]['queue'] if pd[1]['queue'] >= 0 else pd[0].queue
        draws.sort(key=lambda pd: (qu(pd), far(pd[1]) if qu(pd) > 2500 else 0))
        for p, d in draws:
            if SOLID and p.blend: continue
            m = s.mesh(d['mesh'])
            s.ctx.disable(moderngl.CULL_FACE | moderngl.BLEND | moderngl.DEPTH_TEST)
            s.ctx.enable(moderngl.DEPTH_TEST)
            s.ctx.depth_func = '<=' if p.ztest else '1'
            if d['shader'] == 'Sky': s.ctx.depth_func = '<='
            if p.cull: s.ctx.enable(moderngl.CULL_FACE)
            fbo.depth_mask = p.zwrite
            (s.ctx.enable_direct if p.a2c and not WEIGH else s.ctx.disable_direct)(0x809E)
            if p.blend and WEIGH: s.ctx.enable(moderngl.BLEND); s.ctx.blend_func = moderngl.ONE, moderngl.ONE
            elif p.blend: s.ctx.enable(moderngl.BLEND); s.ctx.blend_func = (moderngl.ONE, moderngl.ONE) if p.blend == 'One One' else (moderngl.ONE, moderngl.ONE_MINUS_SRC_ALPHA) if p.blend == 'One OneMinusSrcAlpha' else (moderngl.SRC_ALPHA, moderngl.ONE_MINUS_SRC_ALPHA, moderngl.ONE, moderngl.ONE)
            vals = dict(p.defaults); vals.update(base); vals.update({k: v for k, v in d['props'].items() if v is not None})
            unit = 0
            for u in p.gl:
                g = re.match(r'SPIRV_Cross_Combined(_\w+?)sampler_', u)
                if not g: continue
                t = vals.get(g.group(1)); tx = s.texture(t, g.group(1)) if isinstance(t, dict) else {'grey': s.grey, 'white': s.white}.get(p.texdef.get(g.group(1)), s.black)
                tx.use(unit); p.gl[u].value = unit; unit += 1
            vao = m['vbo'].get(d['shader'])
            if vao is None:
                parts = []
                for a in p.gl:
                    if a not in p.attrs: continue
                    k = p.attrs[a]; dim = p.gl[a].dimension; dat = m['data'].get(k)
                    if dat is None: dat = np.zeros((m['nv'], 4), 'f4')
                    if dat.shape[1] < dim: dat = np.hstack([dat, np.zeros((m['nv'], dim - dat.shape[1]), 'f4')])
                    parts.append((s.ctx.buffer(dat[:, :dim].astype('f4').tobytes()), f'{dim}f', a))
                vao = m['vbo'][d['shader']] = s.ctx.vertex_array(p.gl, parts, m['ibo'])
            for k, at in enumerate(d['at']):
                vals['unity_ObjectToWorld'] = at
                if d.get('tint'): vals['_Tint'] = d['tint'][k]
                keep = []
                for bi, (bn, (size_, mem)) in enumerate(p.blocks.items()):
                    if bn not in p.gl: continue
                    buf = bytearray(size_)
                    for mn, (off, ty) in mem.items():
                        v = vals.get(mn)
                        if v is None or isinstance(v, dict): continue
                        v = [v] if not isinstance(v, list) else v; cnt = {'float': 1, 'vec2': 2, 'vec3': 3, 'vec4': 4, 'mat4': 16}[ty]
                        if ty == 'mat4': v = [v[r * 4 + q] for q in range(4) for r in range(4)]              # HLSL keeps matrices column by column
                        struct.pack_into(f'<{cnt}f', buf, off, *v[:cnt])
                    ub = s.ctx.buffer(bytes(buf)); ub.bind_to_uniform_block(bi); p.gl[bn].binding = bi; keep.append(ub)
                vao.render()
                for u in keep: u.release()
        fbo.depth_mask = True; s.ctx.disable_direct(0x809E)
        if WEIGH:
            a = np.frombuffer(fbo.read(components=4, dtype='f4'), 'f4').reshape(h, w, 4)[::-1]; [o.release() for o in (col, dep, fbo)]; return a
        out = s.ctx.simple_framebuffer((w, h), 4, dtype='f2'); s.ctx.copy_framebuffer(out, fbo)
        a = np.frombuffer(out.read(components=3, dtype='f2'), 'f2').reshape(h, w, 3)[::-1].astype('f4').clip(0, 1)
        if ss > 1: a = a.reshape(size[1], ss, size[0], ss, 3).mean((1, 3))
        a = np.where(a <= .0031308, a * 12.92, 1.055 * a ** (1 / 2.4) - .055)
        for o in (col, dep, fbo, out): o.release()
        return Image.fromarray((a * 255 + .5).astype('u1'))

if __name__ == '__main__':
    a = sys.argv[1:]; size = (1280, 800); ss = 1
    if '--size' in a: i = a.index('--size'); size = tuple(int(v) for v in a[i + 1].split('x')); del a[i:i + 2]
    if '--ss' in a: i = a.index('--ss'); ss = int(a[i + 1]); del a[i:i + 2]
    folder = a[0]; names = a[1:] or sorted(f[:-5] for f in os.listdir(folder) if f.endswith('.json')); d = Drawer(folder)
    for n in names: d.frame(f'{folder}/{n}.json', size, ss).save(f'{folder}/{n}.png'); print(n)
