import Foundation

/// 32 bytes, matches StaticVertex in Shaders.metal.
struct StaticVertex {
    var x, y, z: Float
    var normal: UInt32      // snorm8 x4
    var color: UInt32       // rgb = tint, a = material id
    var u, v, seed: Float
}
/// 24 bytes, matches SkinVertex in Shaders.metal.
struct SkinVertex {
    var x, y, z: Float
    var normal: UInt32
    var color: UInt32       // a = glow
    var bones: UInt32       // bone a, bone b, weight of b (0...255), gloss
}

func packNormal(_ n: Vec3) -> UInt32 {
    func c(_ v: Float) -> UInt32 { UInt32(UInt8(bitPattern: Int8(clamp(v, -1, 1) * 127))) }
    return c(n.x) | c(n.y) << 8 | c(n.z) << 16
}
func packColor(_ c: Vec3, _ a: UInt32) -> UInt32 {
    func b(_ v: Float) -> UInt32 { UInt32(saturate(v) * 255 + 0.5) }
    return b(c.x) | b(c.y) << 8 | b(c.z) << 16 | min(a, 255) << 24
}

/// Procedural character bodies, built in the rig's bind pose.
struct SkinMesh {
    var vertices: [SkinVertex] = []
    var indices: [UInt32] = []

    /// One cross-section of a tube.
    struct Ring {
        var c: Vec3, r: Vec2
        var a: Bone, b: Bone, w: Float
        var color: Vec3, glow: Float = 0
        init(_ c: Vec3, _ rx: Float, _ rz: Float, _ a: Bone, _ b: Bone? = nil, _ w: Float = 0, _ color: Vec3, glow: Float = 0) {
            self.c = c; r = Vec2(rx, rz); self.a = a; self.b = b ?? a; self.w = w; self.color = color; self.glow = glow
        }
    }

    /// Skins a smooth tube through the rings, capped at both ends. `u`/`v` span the cross-section plane.
    mutating func loft(_ rings: [Ring], u: Vec3 = Vec3(1, 0, 0), v: Vec3 = Vec3(0, 0, 1), sides n: Int = 14, gloss: UInt32 = 40) {
        let first = vertices.count
        var pos: [Vec3] = [], src: [Ring] = []
        func ring(_ r: Ring, _ scale: Float) {
            for k in 0..<n {
                let a = Float(k) / Float(n) * 2 * .pi
                pos.append(r.c + (u * cosf(a) * r.r.x + v * sinf(a) * r.r.y) * scale)
                src.append(r)
            }
        }
        // Colour breaks are doubled rings, so stripes stay sharp.
        var rows = 0
        ring(rings[0], 0.02); rows += 1
        for (i, r) in rings.enumerated() {
            if i > 0 && rings[i - 1].color != r.color {
                var e = r
                e.color = rings[i - 1].color
                e.glow = rings[i - 1].glow
                ring(e, 1); rows += 1
            }
            ring(r, 1); rows += 1
        }
        ring(rings[rings.count - 1], 0.02); rows += 1
        // Outward winding depends on which way the tube runs.
        let run = rings[rings.count - 1].c - rings[0].c
        let flip = dot(cross(u, v), run) < 0
        var tris: [Int] = []
        for j in 0..<(rows - 1) {
            for k in 0..<n {
                let a = j * n + k, b = j * n + (k + 1) % n, c = a + n, d = b + n
                tris += flip ? [a, c, b, b, c, d] : [a, b, c, b, d, c]
            }
        }
        var normals = [Vec3](repeating: .zero, count: pos.count)
        for t in stride(from: 0, to: tris.count, by: 3) {
            let f = cross(pos[tris[t + 1]] - pos[tris[t]], pos[tris[t + 2]] - pos[tris[t]])
            for q in 0..<3 { normals[tris[t + q]] += f }
        }
        // Weld normals across the doubled rings.
        for j in 0..<(rows - 1) where pos[j * n] == pos[(j + 1) * n] {
            for k in 0..<n {
                let s = normals[j * n + k] + normals[(j + 1) * n + k]
                normals[j * n + k] = s
                normals[(j + 1) * n + k] = s
            }
        }
        for i in 0..<pos.count {
            let r = src[i]
            push(pos[i], unit(normals[i], worldUp), r.color, r.glow, r.a, r.b, r.w, gloss)
        }
        indices += tris.map { UInt32(first + $0) }
    }

    private mutating func push(_ p: Vec3, _ n: Vec3, _ c: Vec3, _ glow: Float, _ a: Bone, _ b: Bone, _ w: Float, _ gloss: UInt32) {
        vertices.append(SkinVertex(x: p.x, y: p.y, z: p.z, normal: packNormal(n), color: packColor(c, UInt32(glow * 255)),
                                   bones: UInt32(a.rawValue) | UInt32(b.rawValue) << 8 | UInt32(w * 255) << 16 | gloss << 24))
    }

    mutating func ellipsoid(_ c: Vec3, _ r: Vec3, _ bone: Bone, _ color: Vec3, glow: Float = 0, gloss: UInt32 = 40, sides: Int = 12) {
        var rings: [Ring] = []
        for i in 1..<7 {
            let a = Float(i) / 7 * .pi
            rings.append(Ring(c - Vec3(0, cosf(a) * r.y, 0), sinf(a) * r.x, sinf(a) * r.z, bone, nil, 0, color, glow: glow))
        }
        loft(rings, sides: sides, gloss: gloss)
    }

    mutating func box(_ c: Vec3, _ s: Vec3, _ bone: Bone, _ color: Vec3, glow: Float = 0, turn: Quat = .identity, taper: Float = 1, gloss: UInt32 = 60) {
        let h = s / 2
        let axes = [Vec3(1, 0, 0), Vec3(0, 1, 0), Vec3(0, 0, 1)]
        for k in 0..<3 {
            for sg in [Float(-1), 1] {
                let n = axes[k] * sg, u = axes[(k + 1) % 3], v = cross(n, u)
                let f = UInt32(vertices.count)
                for (a, b) in [(Float(-1), Float(-1)), (1, -1), (1, 1), (-1, 1)] {
                    var p = (n + u * a + v * b) * h
                    if p.y > 0 { p.x *= taper; p.z *= taper }
                    push(c + turn.act(p), turn.act(n), color, glow, bone, bone, 0, gloss)
                }
                indices += [f, f + 1, f + 2, f, f + 2, f + 3]
            }
        }
    }

    struct Outfit {
        var jacket: Vec3, trim: Vec3, legs: Vec3, boots: Vec3, plate: Vec3, helm: Vec3, visor: Vec3
        /// Overall thickness of trunk and limbs.
        var bulk: Float = 1
    }

    static func hero() -> SkinMesh {
        let o = Outfit(jacket: Vec3(0.05, 0.36, 0.38), trim: Vec3(0.98, 0.56, 0.12), legs: Vec3(0.13, 0.14, 0.19), boots: Vec3(0.74, 0.70, 0.64),
                       plate: Vec3(0.76, 0.72, 0.66), helm: Vec3(0.76, 0.73, 0.68), visor: Vec3(1, 0.60, 0.14))
        var m = SkinMesh()
        m.body(o)
        let b = Rig.bind, head = b[Bone.head.rawValue]
        // Rounded courier helmet with one wide wraparound visor and a swept crest.
        m.ellipsoid(head + Vec3(0, 0.10, 0.005), Vec3(0.107, 0.135, 0.125), .head, o.helm, gloss: 140, sides: 18)
        m.loft([
            .init(head + Vec3(0, 0.072, 0.024), 0.094, 0.106, .head, nil, 0, Vec3(0.10, 0.11, 0.15)),
            .init(head + Vec3(0, 0.085, 0.022), 0.104, 0.114, .head, nil, 0, o.visor, glow: 0.55),
            .init(head + Vec3(0, 0.120, 0.020), 0.105, 0.116, .head, nil, 0, o.visor, glow: 0.55),
            .init(head + Vec3(0, 0.134, 0.016), 0.100, 0.112, .head, nil, 0, Vec3(0.10, 0.11, 0.15)),
        ], sides: 18, gloss: 200)
        m.loft([
            .init(head + Vec3(0, 0.205, 0.07), 0.012, 0.012, .head, nil, 0, o.trim),
            .init(head + Vec3(0, 0.235, 0.0), 0.018, 0.022, .head, nil, 0, o.trim),
            .init(head + Vec3(0, 0.22, -0.09), 0.016, 0.026, .head, nil, 0, o.trim),
            .init(head + Vec3(0, 0.18, -0.18), 0.006, 0.010, .head, nil, 0, o.trim),
        ], u: Vec3(1, 0, 0), v: Vec3(0, 1, 0), sides: 8)
        // High collar.
        let neck = b[Bone.neck.rawValue]
        m.loft([
            .init(neck + Vec3(0, -0.05, -0.005), 0.105, 0.10, .chest, .neck, 0.2, o.jacket),
            .init(neck + Vec3(0, 0.02, -0.01), 0.088, 0.088, .chest, .neck, 0.5, o.jacket),
            .init(neck + Vec3(0, 0.055, -0.012), 0.092, 0.092, .chest, .neck, 0.5, o.trim),
            .init(neck + Vec3(0, 0.065, -0.012), 0.080, 0.080, .chest, .neck, 0.5, o.trim),
        ])
        // Line spools on the back harness and a launcher on each forearm.
        let chest = b[Bone.chest.rawValue]
        for s in [Float(1), -1] {
            m.loft([
                .init(chest + Vec3(s * 0.035, 0.05, -0.155), 0.062, 0.062, .chest, nil, 0, o.legs),
                .init(chest + Vec3(s * 0.055, 0.05, -0.155), 0.062, 0.062, .chest, nil, 0, Vec3(0.2, 0.95, 0.85), glow: 0.8),
                .init(chest + Vec3(s * 0.075, 0.05, -0.155), 0.062, 0.062, .chest, nil, 0, o.plate),
                .init(chest + Vec3(s * 0.105, 0.05, -0.155), 0.055, 0.055, .chest, nil, 0, o.plate),
            ], u: Vec3(0, 1, 0), v: Vec3(0, 0, 1), sides: 12, gloss: 120)
            let fore: Bone = s > 0 ? .foreL : .foreR
            m.box(b[fore.rawValue] + Vec3(s * 0.045, -0.15, 0), Vec3(0.035, 0.13, 0.055), fore, o.plate, gloss: 120)
            m.box(b[fore.rawValue] + Vec3(s * 0.064, -0.16, 0), Vec3(0.008, 0.07, 0.02), fore, Vec3(0.2, 0.95, 0.85), glow: 0.8)
        }
        // Diagonal chest strap.
        m.box(chest + Vec3(0, 0.03, 0.125), Vec3(0.045, 0.34, 0.03), .chest, o.trim, turn: rz(0.72))
        return m
    }

    static func enemy(_ k: EnemyKind) -> SkinMesh {
        var m = SkinMesh()
        let head = Rig.bind[Bone.head.rawValue], chest = Rig.bind[Bone.chest.rawValue]
        let iron = Vec3(0.30, 0.30, 0.34)
        switch k {
        case .brawler:
            let o = Outfit(jacket: Vec3(0.55, 0.22, 0.13), trim: Vec3(0.82, 0.76, 0.66), legs: Vec3(0.24, 0.21, 0.20), boots: Vec3(0.12, 0.11, 0.12),
                           plate: iron, helm: iron, visor: Vec3(0.75, 0.30, 1), bulk: 1.14)
            m.body(o)
            m.weldingMask(head, o)
            m.box(chest + Vec3(0, 0.02, -0.15), Vec3(0.24, 0.26, 0.09), .chest, iron)
        case .gunner:
            let o = Outfit(jacket: Vec3(0.34, 0.27, 0.42), trim: Vec3(0.80, 0.72, 0.50), legs: Vec3(0.17, 0.17, 0.22), boots: Vec3(0.12, 0.11, 0.12),
                           plate: Vec3(0.55, 0.52, 0.48), helm: Vec3(0.34, 0.27, 0.42), visor: Vec3(0.75, 0.30, 1), bulk: 1.0)
            m.body(o)
            m.ellipsoid(head + Vec3(0, 0.1, 0), Vec3(0.11, 0.14, 0.12), .head, o.helm)
            m.ellipsoid(head + Vec3(-0.035, 0.105, 0.105), Vec3(0.042, 0.042, 0.03), .head, o.visor, glow: 1)
            // Bolt thrower strapped to the right arm.
            let f = Rig.bind[Bone.foreR.rawValue]
            m.loft([
                .init(f + Vec3(0, -0.02, 0), 0.075, 0.08, .foreR, nil, 0, o.plate),
                .init(f + Vec3(0, -0.22, 0), 0.085, 0.09, .foreR, nil, 0, o.plate),
                .init(f + Vec3(0, -0.24, 0), 0.06, 0.06, .foreR, nil, 0, o.visor, glow: 0.8),
                .init(f + Vec3(0, -0.28, 0), 0.06, 0.06, .foreR, nil, 0, iron),
                .init(f + Vec3(0, -0.46, 0), 0.05, 0.05, .foreR, nil, 0, iron),
            ], gloss: 120)
        case .bruiser:
            let o = Outfit(jacket: Vec3(0.32, 0.33, 0.36), trim: Vec3(0.92, 0.68, 0.12), legs: Vec3(0.20, 0.19, 0.20), boots: Vec3(0.12, 0.11, 0.12),
                           plate: Vec3(0.92, 0.68, 0.12), helm: iron, visor: Vec3(0.75, 0.30, 1), bulk: 1.42)
            m.body(o)
            m.weldingMask(head + Vec3(0, -0.02, 0.02), o)
            for (s, b) in [(Float(1), Bone.armL), (-1, .armR)] {
                let p = Rig.bind[b.rawValue]
                m.box(p + Vec3(s * 0.07, 0.03, 0), Vec3(0.24, 0.17, 0.28), b, o.plate, turn: rz(-s * 0.35), taper: 0.75, gloss: 120)
                let h = Rig.bind[(s > 0 ? Bone.foreL : .foreR).rawValue]
                m.box(h + Vec3(0, -0.23, 0), Vec3(0.19, 0.24, 0.21), s > 0 ? .foreL : .foreR, iron, gloss: 120)
                m.box(h + Vec3(0, -0.36, 0), Vec3(0.21, 0.07, 0.23), s > 0 ? .foreL : .foreR, o.plate, gloss: 120)
            }
            m.box(chest + Vec3(0, 0.05, -0.24), Vec3(0.36, 0.4, 0.18), .chest, iron)
            m.box(chest + Vec3(0, 0.05, -0.335), Vec3(0.2, 0.06, 0.02), .chest, o.visor, glow: 0.9)
        }
        return m
    }

    private mutating func weldingMask(_ head: Vec3, _ o: Outfit) {
        ellipsoid(head + Vec3(0, 0.1, -0.01), Vec3(0.115, 0.14, 0.12), .head, o.helm)
        box(head + Vec3(0, 0.085, 0.085), Vec3(0.19, 0.23, 0.09), .head, o.helm, turn: rx(-0.1), taper: 0.85, gloss: 110)
        box(head + Vec3(0, 0.115, 0.134), Vec3(0.13, 0.03, 0.012), .head, o.visor, glow: 1)
    }

    /// Trunk, limbs, gloves and boots shared by everyone.
    private mutating func body(_ o: Outfit) {
        let b = Rig.bind, k = o.bulk
        func at(_ n: Bone, _ x: Float = 0, _ y: Float = 0, _ z: Float = 0) -> Vec3 { b[n.rawValue] + Vec3(x, y, z) }

        loft([
            .init(at(.hips, 0, -0.10, 0), 0.10 * k, 0.095 * k, .hips, nil, 0, o.legs),
            .init(at(.hips, 0, -0.05, 0), 0.158 * k, 0.118 * k, .hips, nil, 0, o.legs),
            .init(at(.hips, 0, 0.02, 0), 0.158 * k, 0.115 * k, .hips, nil, 0, o.legs),
            .init(at(.hips, 0, 0.06, 0), 0.145 * k, 0.108 * k, .hips, .spine, 0.3, o.trim),
            .init(at(.hips, 0, 0.09, 0), 0.142 * k, 0.106 * k, .hips, .spine, 0.5, o.jacket),
            .init(at(.spine, 0, 0.07, 0), 0.138 * k, 0.105 * k, .spine, .chest, 0.25, o.jacket),
            .init(at(.chest, 0, -0.02, 0), 0.155 * k, 0.115 * k, .spine, .chest, 0.7, o.jacket),
            .init(at(.chest, 0, 0.07, 0.006), 0.182 * k, 0.130 * k, .chest, nil, 0, o.jacket),
            .init(at(.chest, 0, 0.14, 0.002), 0.186 * k, 0.122 * k, .chest, nil, 0, o.jacket),
            .init(at(.chest, 0, 0.195, -0.005), 0.150 * k, 0.098 * k, .chest, nil, 0, o.jacket),
            .init(at(.chest, 0, 0.23, -0.008), 0.085 * k, 0.075 * k, .chest, .neck, 0.4, o.jacket),
            .init(at(.neck, 0, 0.04, 0), 0.056 * k, 0.058 * k, .neck, nil, 0, o.legs),
            .init(at(.neck, 0, 0.12, 0.005), 0.052 * k, 0.055 * k, .neck, .head, 0.6, o.legs),
        ], sides: 18)

        for s in [Float(1), -1] {
            let l = s > 0
            let ua: Bone = l ? .armL : .armR, fa: Bone = l ? .foreL : .foreR, ha: Bone = l ? .handL : .handR
            let th: Bone = l ? .thighL : .thighR, sh: Bone = l ? .shinL : .shinR, ft: Bone = l ? .footL : .footR, to: Bone = l ? .toeL : .toeR

            loft([
                .init(at(ua, -s * 0.035, 0.045, 0), 0.045 * k, 0.050 * k, ua, .chest, 0.4, o.jacket),
                .init(at(ua, -s * 0.005, 0.030, 0), 0.066 * k, 0.068 * k, ua, .chest, 0.2, o.jacket),
                .init(at(ua, 0.0, -0.03, 0), 0.066 * k, 0.070 * k, ua, nil, 0, o.jacket),
                .init(at(ua, 0, -0.11, 0.002), 0.053 * k, 0.060 * k, ua, nil, 0, o.jacket),
                .init(at(ua, 0, -0.15, 0.002), 0.050 * k, 0.057 * k, ua, nil, 0, o.trim),
                .init(at(ua, 0, -0.175, 0), 0.049 * k, 0.055 * k, ua, nil, 0, o.jacket),
                .init(at(ua, 0, -0.245, 0), 0.044 * k, 0.047 * k, ua, fa, 0.15, o.jacket),
                .init(at(fa, 0, 0, 0), 0.042 * k, 0.045 * k, ua, fa, 0.5, o.jacket),
                .init(at(fa, 0, -0.05, 0.002), 0.045 * k, 0.049 * k, ua, fa, 0.9, o.jacket),
                .init(at(fa, 0, -0.11, 0.002), 0.043 * k, 0.046 * k, fa, nil, 0, o.jacket),
                .init(at(fa, 0, -0.14, 0), 0.044 * k, 0.046 * k, fa, nil, 0, o.legs),
                .init(at(fa, 0, -0.24, 0), 0.033 * k, 0.037 * k, fa, nil, 0, o.legs),
                .init(at(ha, 0, 0.0, 0), 0.030 * k, 0.036 * k, fa, ha, 0.5, o.legs),
            ], gloss: 30)
            // Gloved fist with a thumb.
            loft([
                .init(at(ha, 0, 0.0, 0), 0.026 * k, 0.034 * k, ha, nil, 0, o.plate),
                .init(at(ha, -s * 0.004, -0.035, 0.003), 0.030 * k, 0.045 * k, ha, nil, 0, o.plate),
                .init(at(ha, -s * 0.008, -0.075, 0.006), 0.031 * k, 0.046 * k, ha, nil, 0, o.plate),
                .init(at(ha, -s * 0.012, -0.105, 0.006), 0.022 * k, 0.034 * k, ha, nil, 0, o.plate),
            ], sides: 10)
            ellipsoid(at(ha, -s * 0.022, -0.045, 0.045), Vec3(0.014, 0.032, 0.016) * k, ha, o.plate, sides: 8)

            loft([
                .init(at(th, -s * 0.01, 0.07, 0), 0.060 * k, 0.075 * k, .hips, th, 0.35, o.legs),
                .init(at(th, 0, 0.0, 0), 0.086 * k, 0.098 * k, .hips, th, 0.6, o.legs),
                .init(at(th, s * 0.004, -0.09, 0.002), 0.084 * k, 0.096 * k, th, nil, 0, o.legs),
                .init(at(th, 0, -0.22, 0.006), 0.071 * k, 0.082 * k, th, nil, 0, o.legs),
                .init(at(th, 0, -0.36, 0.006), 0.055 * k, 0.062 * k, th, sh, 0.08, o.legs),
                .init(at(sh, 0, 0.03, 0.004), 0.051 * k, 0.057 * k, th, sh, 0.35, o.legs),
                .init(at(sh, 0, -0.03, 0.002), 0.050 * k, 0.055 * k, th, sh, 0.7, o.legs),
                .init(at(sh, 0, -0.10, -0.008), 0.053 * k, 0.061 * k, sh, nil, 0, o.legs),
                .init(at(sh, 0, -0.17, -0.010), 0.054 * k, 0.062 * k, sh, nil, 0, o.trim),
                .init(at(sh, 0, -0.195, -0.010), 0.057 * k, 0.065 * k, sh, nil, 0, o.boots),
                .init(at(sh, 0, -0.30, -0.004), 0.047 * k, 0.052 * k, sh, nil, 0, o.boots),
                .init(at(sh, 0, -0.40, 0.0), 0.040 * k, 0.046 * k, sh, ft, 0.3, o.boots),
                .init(at(ft, 0, -0.02, 0.0), 0.042 * k, 0.052 * k, sh, ft, 0.8, o.boots),
            ])
            // Knee pad.
            ellipsoid(at(sh, 0, 0.005, 0.045 * k), Vec3(0.042, 0.062, 0.026) * k, sh, o.plate, gloss: 110, sides: 10)
            // Boot: heel to toe, bending at the ball of the foot.
            let u = Vec3(1, 0, 0), v = Vec3(0, 1, 0), w = min(k, 1.2)
            loft([
                .init(at(ft, 0, -0.045, -0.075), 0.026 * w, 0.028, ft, nil, 0, o.boots),
                .init(at(ft, 0, -0.035, -0.055), 0.040 * w, 0.043, ft, nil, 0, o.boots),
                .init(at(ft, 0, -0.027, 0.0), 0.044 * w, 0.053, ft, nil, 0, o.boots),
                .init(at(ft, 0, -0.038, 0.07), 0.046 * w, 0.041, ft, nil, 0, o.boots),
                .init(at(to, 0, -0.002, 0.0), 0.048 * w, 0.034, ft, to, 0.5, o.boots),
                .init(at(to, 0, -0.006, 0.045), 0.044 * w, 0.028, to, nil, 0, o.trim),
                .init(at(to, 0, -0.010, 0.080), 0.030 * w, 0.021, to, nil, 0, o.trim),
            ], u: u, v: v, sides: 12)
        }
    }
}
