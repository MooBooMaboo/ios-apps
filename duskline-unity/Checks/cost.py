"""How much work each pixel is: puts a counter into every compiled fragment shader, draws the dumped frames and reads it back.
python cost.py <folder> [names...] [--rooms 1] [--size WxH] [--map] [--solid]      needs what picture.py needs, and spirv-tools
--solid leaves out everything see-through. Counts are scalar instructions (a multiply and the add behind it are one, half precision is half) and texture reads, along the path each pixel really takes."""
import json, os, re, subprocess, sys
import numpy as np, moderngl
import picture

ONE = 'FAdd FSub FMul FNegate IAdd ISub IMul SNegate ConvertFToS ConvertSToF ConvertFToU ConvertUToF Bitcast Select DPdx DPdy FwidthX LogicalAnd LogicalOr LogicalNot LogicalEqual VectorTimesScalar SDiv UDiv SMod UMod BitwiseAnd BitwiseOr BitwiseXor ShiftLeftLogical ShiftRightLogical Any All'.split()
EXT = {'FAbs': 0, 'Floor': 1, 'Fract': 1, 'Round': 1, 'RoundEven': 1, 'Ceil': 1, 'Trunc': 1, 'FMin': 1, 'FMax': 1, 'NMin': 1, 'NMax': 1, 'FClamp': 2, 'NClamp': 2, 'FMix': 3, 'Step': 2, 'SmoothStep': 7, 'Sqrt': 2, 'InverseSqrt': 2, 'Pow': 5, 'Exp': 2, 'Exp2': 2, 'Log': 2, 'Log2': 2, 'Sin': 2, 'Cos': 2, 'Atan2': 14, 'Fma': 2, 'FSign': 1}

key = lambda c: str(float(c)).replace('.', '_')
def weigh(path, number):
    text = subprocess.run(['spirv-opt', '-O', path, '-o', path + '.o'], capture_output=True, text=True); assert not text.returncode, text.stderr
    lines = subprocess.run(['spirv-dis', '--raw-id', '--no-header', '--no-indent', path + '.o'], capture_output=True, text=True).stdout.split('\n')
    wide, kind, out = {}, {}, None
    for l in lines:
        m = re.match(r'(%\d+) = OpType(\w+)\s*(.*)', l)
        if m: wide[m[1]] = int(m[3].split()[1]) if m[2] == 'Vector' else 1; kind[m[1]] = (m[2], m[3])
        m = re.match(r'(%\d+) = OpVariable (%\d+) Output', l); out = m[1] if m else out
    f = next(k for k, v in kind.items() if v == ('Float', '32')); v4 = next(k for k, v in kind.items() if v == ('Vector', f + ' 4')); ty = {}; mul = {}
    soft = {m for l in lines for m in re.findall(r'^OpDecorate (%\d+) RelaxedPrecision', l)}
    def cost(l):
        c, x = full(l); m = re.match(r'(%\d+) = ', l); return (c * .5 if m and m[1] in soft else c), x
    def full(l):
        m = re.match(r'(%\d+) = Op(\w+) (%\d+)\s*(.*)', l)
        if not m: return 0, 0
        ty[m[1]] = m[3]; w = wide.get(m[3], 1); op = m[2]
        if op.startswith('Image') and 'Sample' in op: return 0, 1
        if op in ('FMul', 'VectorTimesScalar'): mul[m[1]] = w
        if op in ('FAdd', 'FSub') and any(q in mul for q in m[4].split()): return 0, 0
        if op in ONE or op.startswith('FOrd') or op.startswith('FUnord') or op.startswith('SLess') or op.startswith('SGreater') or op in ('IEqual', 'INotEqual'): return w, 0
        if op == 'FDiv': return w + 1, 0
        if op == 'Fwidth': return 3 * w, 0
        if op == 'Dot': return 2 * wide.get(ty.get(m[4].split()[0]), 3) - 1, 0
        if op.startswith('MatrixTimes') or op.startswith('VectorTimesMatrix'): return 28, 0
        if op == 'ExtInst':
            a = m[4].split(); n = a[1]; src = wide.get(ty.get(a[2]), 3)
            if n == 'Normalize': return 2 * w - 1 + 2 + w, 0
            if n in ('Length', 'Distance'): return 2 * src + 1, 0
            if n == 'Cross': return 9, 0
            if n == 'Reflect': return 4 * w, 0
            return EXT.get(n, 2) * w, 0
        return 0, 0
    res, a, t, k, infn = [], 0, 0, 0, False
    def flush():
        nonlocal a, t, k
        for var, val in (('%c_a', a), ('%c_t', t)):
            if val: k += 1; val = round(float(val), 1); consts.add(val); res.extend([f'%q{k} = OpLoad {f} {var}', f'%r{k} = OpFAdd {f} %q{k} %k{key(val)}', f'OpStore {var} %r{k}'])
        a = t = 0
    consts = {0, 1, number}; first = None; merged = False
    for l in lines:
        if l.startswith('%') and ' = OpFunction ' in l and first is None: first = len(res)
        if ' = OpLabel' in l: a = t = 0; merged = False
        if re.match(r'Op(SelectionMerge|LoopMerge)', l): flush(); merged = True
        elif re.match(r'Op(Branch|BranchConditional|Switch|Return|Kill|Unreachable|TerminateInvocation)\b', l):
            if not merged: flush()
            if l.startswith('OpReturn'): k += 1; res += [f'%q{k} = OpLoad {f} %c_a', f'%r{k} = OpLoad {f} %c_t', f'%s{k} = OpCompositeConstruct {v4} %q{k} %r{k} %k{key(number)} %k1_0', f'OpStore {out} %s{k}']
        else: x, y = cost(l); a += x; t += y
        res.append(l)
    head = [f'%k{key(c)} = OpConstant {f} {c}' for c in sorted(consts)] + [f'%c_p = OpTypePointer Private {f}', '%c_a = OpVariable %c_p Private %k0_0', '%c_t = OpVariable %c_p Private %k0_0']
    open(path + '.asm', 'w').write('\n'.join(res[:first] + head + res[first:])); r = subprocess.run(['spirv-as', '--target-env', 'spv1.0', path + '.asm', '-o', path], capture_output=True, text=True); assert not r.returncode, r.stderr[:500]

if __name__ == '__main__':
    a = sys.argv[1:]; size = (840, 880); rooms = 1.0; draw = '--map' in a; picture.SOLID = '--solid' in a; a = [q for q in a if q not in ('--map', '--solid')]
    if '--size' in a: i = a.index('--size'); size = tuple(int(v) for v in a[i + 1].split('x')); del a[i:i + 2]
    if '--rooms' in a: i = a.index('--rooms'); rooms = float(a[i + 1]); del a[i:i + 2]
    names = {}
    def count(name, path): names.setdefault(name, len(names) + 1); weigh(path, names[name])
    picture.WEIGH = count; d = picture.Drawer(a[0])
    for n in a[1:] or sorted(f[:-5] for f in os.listdir(a[0]) if f.endswith('.json')):
        x = d.frame(f'{a[0]}/{n}.json', size, over={'_Rooms': rooms}); al, tx, sh = x[..., 0], x[..., 1], np.round(x[..., 2])
        print(f'{n:22s} rooms {rooms:g}: {al.mean():5.0f} instructions a pixel (worst twentieth from {np.percentile(al, 95):5.0f}), {tx.mean():4.1f} texture reads | ' + ', '.join(f'{q} {100 * (sh == i).mean():.0f}% x {al[sh == i].mean():.0f}/{tx[sh == i].mean():.0f}' for q, i in sorted(names.items(), key=lambda z: -al[sh == z[1]].sum()) if (sh == i).mean() > .004), flush=True)
        if draw: picture.Image.fromarray((np.stack([al / 3000, 1 - np.abs(al / 1500 - 1), 1 - al / 1200], -1).clip(0, 1) * 255).astype('u1')).save(f'{a[0]}/{n}_cost{rooms:g}.png')
