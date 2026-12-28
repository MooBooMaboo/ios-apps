import Foundation

// Motion library. Every clip is hand-keyed here, in body space, with angles in degrees.
// Limbs are given as the directions their two segments point: (out, up, forward), where "out" is
// away from the body's midline, so left and right sides read the same way.
//
// Signs: pitch + bends forward, yaw + turns left, roll + leans right. Foot + points the toes down.

struct Limb {
    var a: Vec3, b: Vec3
    init(_ a: Vec3, _ b: Vec3) { self.a = a; self.b = b }
}
private func L(_ a: (Float, Float, Float), _ b: (Float, Float, Float)) -> Limb {
    Limb(Vec3(a.0, a.1, a.2), Vec3(b.0, b.1, b.2))
}

struct Key {
    var t: Float
    var pose: Pose

    init(_ t: Float, hip: (Float, Float, Float) = (0, 0, 0), spin: (Float, Float, Float) = (0, 0, 0),
         pel: (Float, Float, Float) = (0, 0, 0), spine: (Float, Float, Float) = (0, 0, 0),
         head: (Float, Float, Float) = (0, 0, 0),
         aL: Limb = L((0.2, -1, -0.05), (0.12, -1, 0.28)), aR: Limb = L((0.2, -1, -0.05), (0.12, -1, 0.28)),
         lL: Limb = L((0.1, -1, 0.05), (0.06, -1, -0.06)), lR: Limb = L((0.1, -1, 0.05), (0.06, -1, -0.06)),
         foot: (Float, Float) = (0, 0), flat: Bool = true, plant: Float = 1) {
        self.t = t
        var p = Pose()
        p.shift = Vec3(hip.0, hip.1, hip.2)
        p.spin = Vec3(spin.0, spin.1, spin.2) * degrees
        p.plant = plant
        func euler(_ e: (Float, Float, Float), _ k: Float) -> Quat {
            ry(e.1 * k * degrees) * rz(e.2 * k * degrees) * rx(e.0 * k * degrees)
        }
        p[.hips] = euler(pel, 1)
        p[.spine] = euler(spine, 0.45)
        p[.chest] = euler(spine, 0.55)
        p[.neck] = euler(head, 0.4)
        p[.head] = euler(head, 0.6)
        func arm(_ l: Limb, _ s: Float, _ r: Bone, _ e: Bone, _ h: Bone) {
            let m = Vec3(s, 1, 1)
            (p[r], p[e]) = Rig.limb(l.a * m, l.b * m, isLeg: false)
            p[h] = rx(-0.15)
        }
        arm(aL, 1, .armL, .foreL, .handL)
        arm(aR, -1, .armR, .foreR, .handR)
        func leg(_ l: Limb, _ s: Float, _ r: Bone, _ k: Bone, _ f: Bone, _ t: Bone, _ deg: Float) {
            let m = Vec3(s, 1, 1)
            (p[r], p[k]) = Rig.limb(l.a * m, l.b * m, isLeg: true)
            let shin = p[.hips] * p[r] * p[k]
            // `flat` feet are given relative to the floor, the rest relative to the shin.
            if flat {
                let d = p[.hips].act(l.a * m) * Vec3(1, 0, 1)
                let toe = clamp(yaw(of: Vec3(d.x * 0.6 + s * 0.12, 0, max(0.45, d.z + 0.6))), -0.7, 0.7)
                p[f] = shin.inverse * (ry(toe) * rx(deg * degrees))
            } else {
                p[f] = rx(deg * degrees)
            }
            p[t] = rx(flat && deg > 10 ? -min(deg, 45) * degrees : 0)
        }
        leg(lL, 1, .thighL, .shinL, .footL, .toeL, foot.0)
        leg(lR, -1, .thighR, .shinR, .footR, .toeR, foot.1)
        pose = p
    }
}

struct Clip {
    let keys: [Key]
    let loop: Bool
    var duration: Float { keys.last!.t }

    init(loop: Bool = false, _ keys: [Key]) {
        self.keys = keys
        self.loop = loop
    }

    var mirrored: Clip { Clip(loop: loop, keys.map { var k = $0; k.pose = k.pose.mirrored; return k }) }

    /// Builds a full gait from its left-foot half.
    static func gait(_ half: [Key]) -> Clip {
        var k = half
        for h in half {
            var m = h
            m.t += 0.5
            m.pose = h.pose.mirrored
            k.append(m)
        }
        var end = half[0]
        end.t = 1
        k.append(end)
        return Clip(loop: true, k)
    }

    /// Cubic (Catmull-Rom with non-uniform tangents) through the keys, so motion has arcs and no corners.
    func sample(_ time: Float) -> Pose {
        let n = keys.count
        guard n > 1 else { return keys[0].pose }
        let first = keys[0].t, span = keys[n - 1].t - first
        var t = time
        if loop {
            t = (time - first).truncatingRemainder(dividingBy: span)
            if t < 0 { t += span }
            t += first
        }
        t = clamp(t, first, keys[n - 1].t)
        var i = 0
        while i < n - 2 && t >= keys[i + 1].t { i += 1 }
        let k1 = keys[i], k2 = keys[i + 1]
        let h = max(k2.t - k1.t, 1e-5), u = (t - k1.t) / h

        // Neighbours, wrapping for loops. Clip ends get zero velocity.
        var k0: Key? = i > 0 ? keys[i - 1] : nil, k3: Key? = i + 2 < n ? keys[i + 2] : nil
        if loop {
            if k0 == nil { k0 = keys[n - 2]; k0!.t -= span }
            if k3 == nil { k3 = keys[1]; k3!.t += span }
        }
        let u2 = u * u, u3 = u2 * u
        let h1 = 2 * u3 - 3 * u2 + 1, h2 = -2 * u3 + 3 * u2, d1 = (u3 - 2 * u2 + u) * h, d2 = (u3 - u2) * h
        let s1 = k0.map { 1 / (k2.t - $0.t) } ?? 0, s2 = k3.map { 1 / ($0.t - k1.t) } ?? 0
        let p0 = (k0 ?? k1).pose, p1 = k1.pose, p2 = k2.pose, p3 = (k3 ?? k2).pose

        func vec(_ a: Vec3, _ b: Vec3, _ c: Vec3, _ d: Vec3) -> Vec3 {
            let m1 = (c - a) * s1 * d1, m2 = (d - b) * s2 * d2
            return b * h1 + c * h2 + m1 + m2
        }
        var r = p1
        r.shift = vec(p0.shift, p1.shift, p2.shift, p3.shift)
        r.spin = vec(p0.spin, p1.spin, p2.spin, p3.spin)
        r.plant = lerp(p1.plant, p2.plant, u)
        for b in 0..<Bone.count {
            let q1 = p1.q[b].v
            func near(_ q: Vec4, _ ref: Vec4) -> Vec4 { (q * ref).sum() < 0 ? -q : q }
            let q0 = near(p0.q[b].v, q1), q2 = near(p2.q[b].v, q1), q3 = near(p3.q[b].v, q2)
            let m1 = (q2 - q0) * s1 * d1, m2 = (q3 - q1) * s2 * d2
            r.q[b] = Quat(v: q1 * h1 + q2 * h2 + m1 + m2).normalized
        }
        return r
    }
}

enum Clips {
    // Reused building blocks.
    private static let guardL = L((0.3, -0.85, 0.45), (-0.25, 0.8, 0.65))
    private static let guardR = L((0.35, -0.95, 0.15), (-0.3, 0.75, 0.6))
    private static let frontLeg = L((0.16, -1, 0.42), (0.06, -1, -0.12))
    private static let backLeg = L((0.26, -1, -0.12), (0.12, -0.85, -0.6))
    private static let tuckArm = L((0.3, -0.6, 0.75), (-0.2, -0.45, 0.8))
    private static let tuckLeg = L((0.12, -0.05, 1), (0.02, -0.9, -0.45))

    // MARK: Standing

    static let idle = Clip(loop: true, [
        Key(0, hip: (0.02, -0.02, 0), pel: (0, -8, 2), spine: (4, 6, -3), head: (-2, 6, 0),
            aL: L((0.25, -1, 0), (0.12, -0.9, 0.4)), aR: L((0.28, -1, -0.1), (0.1, -0.95, 0.35)),
            lL: L((0.14, -1, 0.14), (0.08, -1, -0.04)), lR: L((0.14, -1, -0.02), (0.1, -1, -0.12))),
        Key(1.5, hip: (0.02, -0.032, 0), pel: (1, -8, 2), spine: (0, 7, -3), head: (0, -4, 1),
            aL: L((0.3, -1, -0.03), (0.14, -0.9, 0.36)), aR: L((0.33, -1, -0.12), (0.12, -0.95, 0.3)),
            lL: L((0.14, -1, 0.17), (0.08, -1, -0.08)), lR: L((0.14, -1, 0.0), (0.1, -1, -0.15))),
        Key(3, hip: (0.02, -0.02, 0), pel: (0, -8, 2), spine: (4, 6, -3), head: (-2, 6, 0),
            aL: L((0.25, -1, 0), (0.12, -0.9, 0.4)), aR: L((0.28, -1, -0.1), (0.1, -0.95, 0.35)),
            lL: L((0.14, -1, 0.14), (0.08, -1, -0.04)), lR: L((0.14, -1, -0.02), (0.1, -1, -0.12))),
    ])
    static let fightIdle = Clip(loop: true, [
        Key(0, hip: (0, -0.09, 0), pel: (6, -28, 0), spine: (12, 12, 0), head: (-10, 14, 0),
            aL: guardL, aR: guardR, lL: frontLeg, lR: backLeg, foot: (0, 18)),
        Key(0.4, hip: (0, -0.13, 0.01), pel: (8, -30, 0), spine: (15, 14, 1), head: (-12, 14, 0),
            aL: L((0.32, -0.85, 0.4), (-0.28, 0.72, 0.7)), aR: L((0.38, -0.95, 0.1), (-0.32, 0.68, 0.62)),
            lL: L((0.18, -0.95, 0.5), (0.05, -1, -0.2)), lR: L((0.28, -1, -0.05), (0.12, -0.8, -0.68)), foot: (0, 20)),
        Key(0.8, hip: (0, -0.09, 0), pel: (6, -28, 0), spine: (12, 12, 0), head: (-10, 14, 0),
            aL: guardL, aR: guardR, lL: frontLeg, lR: backLeg, foot: (0, 18)),
    ])

    // MARK: Gaits (phase 0...1, left foot lands at 0)

    static let walk = Clip.gait([
        Key(0, hip: (0, -0.03, 0), pel: (3, -7, 0), spine: (5, 12, 0), head: (-4, -4, 0),
            aL: L((0.25, -1, -0.4), (0.12, -1, 0.05)), aR: L((0.2, -1, 0.35), (0.02, -0.75, 0.7)),
            lL: L((0.06, -1, 0.42), (0.03, -1, 0.2)), lR: L((0.05, -1, -0.3), (0.04, -0.9, -0.5)), foot: (-14, 26)),
        Key(0.12, hip: (0, -0.05, 0), pel: (4, -4, -2), spine: (6, 7, 2), head: (-4, -3, 0),
            aL: L((0.25, -1, -0.25), (0.12, -1, 0.15)), aR: L((0.2, -1, 0.22), (0.02, -0.8, 0.6)),
            lL: L((0.06, -1, 0.3), (0.03, -1, -0.1)), lR: L((0.05, -1, 0.0), (0.03, -0.6, -0.8)), foot: (0, 40)),
        Key(0.25, hip: (0, -0.01, 0), pel: (3, 0, -3), spine: (5, 0, 3), head: (-4, 0, 0),
            aL: L((0.25, -1, -0.05), (0.12, -1, 0.25)), aR: L((0.25, -1, -0.03), (0.08, -0.9, 0.4)),
            lL: L((0.05, -1, 0.04), (0.03, -1, -0.04)), lR: L((0.05, -1, 0.38), (0.03, -0.8, -0.55)), foot: (0, 18)),
        Key(0.38, hip: (0, 0, 0), pel: (3, 4, -2), spine: (5, -7, 1), head: (-4, 3, 0),
            aL: L((0.22, -1, 0.18), (0.05, -0.9, 0.5)), aR: L((0.25, -1, -0.24), (0.12, -1, 0.15)),
            lL: L((0.05, -1, -0.16), (0.03, -1, -0.2)), lR: L((0.05, -1, 0.5), (0.03, -1, -0.05)), foot: (8, -4)),
    ])
    static let run = Clip.gait([
        Key(0, hip: (0, -0.03, 0), pel: (10, -12, 0), spine: (10, 24, 0), head: (-14, -10, 0),
            aL: L((0.35, -0.6, -0.8), (0.2, -0.8, 0.3)), aR: L((0.25, -0.75, 0.6), (-0.3, 0.35, 0.9)),
            lL: L((0.03, -0.85, 0.62), (0.02, -1, 0.12)), lR: L((0.03, -0.9, -0.42), (0.02, -0.3, -1)), foot: (-6, 60)),
        Key(0.07, hip: (0, -0.07, 0), pel: (12, -7, -3), spine: (12, 14, 3), head: (-15, -6, 0),
            aL: L((0.35, -0.75, -0.6), (0.2, -0.75, 0.45)), aR: L((0.3, -0.85, 0.4), (-0.25, 0.15, 0.95)),
            lL: L((0.03, -0.88, 0.48), (0.02, -0.92, -0.38)), lR: L((0.03, -1, -0.05), (0.02, -0.1, -1)), foot: (0, 70)),
        Key(0.15, hip: (0, -0.02, 0), pel: (12, 0, -4), spine: (12, 0, 4), head: (-15, 0, 0),
            aL: L((0.32, -0.95, -0.2), (0.05, -0.35, 0.9)), aR: L((0.32, -0.95, -0.12), (0.05, -0.4, 0.9)),
            lL: L((0.03, -1, -0.02), (0.02, -0.95, -0.28)), lR: L((0.04, -0.75, 0.62), (0.02, -0.5, -0.88)), foot: (4, 40)),
        Key(0.24, hip: (0, 0.05, 0), pel: (9, 9, -1), spine: (9, -18, 1), head: (-13, 8, 0),
            aL: L((0.28, -0.8, 0.5), (-0.25, 0.25, 0.95)), aR: L((0.35, -0.65, -0.7), (0.2, -0.75, 0.4)),
            lL: L((0.03, -0.88, -0.48), (0.02, -0.85, -0.55)), lR: L((0.05, -0.5, 0.88), (0.02, -0.95, -0.25)),
            foot: (48, 5), plant: 0),
    ])
    static let sprint = Clip.gait([
        Key(0, hip: (0, -0.05, 0), pel: (22, -16, 0), spine: (12, 32, 0), head: (-26, -14, 0),
            aL: L((0.35, -0.35, -1), (0.25, -0.9, -0.1)), aR: L((0.2, -0.45, 0.9), (-0.25, 0.75, 0.7)),
            lL: L((0.02, -0.72, 0.85), (0.02, -1, 0.05)), lR: L((0.02, -0.85, -0.35), (0.02, -0.05, -1)), foot: (0, 70)),
        Key(0.07, hip: (0, -0.09, 0), pel: (24, -9, -3), spine: (14, 18, 3), head: (-28, -8, 0),
            aL: L((0.38, -0.6, -0.8), (0.2, -0.75, 0.3)), aR: L((0.28, -0.7, 0.65), (-0.25, 0.45, 0.9)),
            lL: L((0.02, -0.85, 0.6), (0.02, -0.9, -0.45)), lR: L((0.03, -1, 0.15), (0.02, 0.1, -1)), foot: (6, 60)),
        Key(0.15, hip: (0, -0.03, 0), pel: (22, 0, -4), spine: (12, 0, 4), head: (-26, 0, 0),
            aL: L((0.35, -0.95, -0.15), (0.05, -0.1, 1)), aR: L((0.35, -0.95, -0.1), (0.05, -0.15, 1)),
            lL: L((0.02, -1, 0.08), (0.02, -0.92, -0.4)), lR: L((0.04, -0.6, 0.82), (0.02, -0.4, -0.92)), foot: (10, 30)),
        Key(0.24, hip: (0, 0.06, 0), pel: (18, 12, -1), spine: (10, -26, 1), head: (-24, 12, 0),
            aL: L((0.22, -0.5, 0.85), (-0.25, 0.7, 0.75)), aR: L((0.38, -0.4, -0.95), (0.25, -0.85, 0)),
            lL: L((0.03, -0.85, -0.55), (0.02, -0.85, -0.55)), lR: L((0.05, -0.18, 1), (0.02, -0.95, -0.35)),
            foot: (50, 10), plant: 0),
    ])

    // MARK: Air

    static let jump = Clip([
        Key(0, hip: (0, -0.24, 0), pel: (24, 0, 0), spine: (22, 0, 0), head: (-26, 0, 0),
            aL: L((0.35, -0.6, -0.8), (0.2, -0.7, -0.5)), aR: L((0.35, -0.6, -0.8), (0.2, -0.7, -0.5)),
            lL: L((0.14, -0.7, 0.72), (0.05, -0.85, -0.55)), lR: L((0.14, -0.7, 0.72), (0.05, -0.85, -0.55))),
        Key(0.12, pel: (4, 0, 0), spine: (-8, 0, 0), head: (-8, 0, 0),
            aL: L((0.35, 0.5, 0.7), (0.05, 1, 0.3)), aR: L((0.4, 0.2, 0.8), (0.05, 0.9, 0.5)),
            lL: L((0.05, -1, -0.15), (0.02, -1, -0.15)), lR: L((0.08, -0.9, 0.35), (0.02, -0.9, -0.4)),
            foot: (55, 35), flat: false, plant: 0),
        Key(0.45, pel: (2, 8, 0), spine: (2, -10, 0), head: (0, 0, 0),
            aL: L((0.8, 0.15, 0.4), (0.4, 0.6, 0.5)), aR: L((0.8, -0.2, -0.2), (0.6, 0.1, 0.3)),
            lL: L((0.06, -0.95, -0.4), (0.02, -0.6, -0.8)), lR: L((0.1, -0.35, 0.95), (0.02, -0.95, -0.25)),
            foot: (45, 25), flat: false, plant: 0),
    ])
    static let fall = Clip(loop: true, [
        Key(0, pel: (16, 0, 0), spine: (-10, 5, 0), head: (6, 0, 0),
            aL: L((0.95, 0.35, 0.1), (0.75, 0.6, 0.3)), aR: L((0.95, 0.2, -0.1), (0.75, 0.55, 0.2)),
            lL: L((0.14, -0.8, 0.55), (0.04, -0.75, -0.65)), lR: L((0.16, -0.95, -0.25), (0.04, -0.55, -0.85)),
            foot: (35, 35), flat: false, plant: 0),
        Key(0.45, pel: (18, 0, 3), spine: (-12, -5, 2), head: (6, 4, 0),
            aL: L((0.95, 0.15, -0.15), (0.8, 0.5, 0.15)), aR: L((0.95, 0.4, 0.15), (0.7, 0.65, 0.3)),
            lL: L((0.16, -0.95, 0.05), (0.04, -0.6, -0.8)), lR: L((0.14, -0.85, 0.35), (0.04, -0.7, -0.7)),
            foot: (35, 35), flat: false, plant: 0),
        Key(0.9, pel: (16, 0, 0), spine: (-10, 5, 0), head: (6, 0, 0),
            aL: L((0.95, 0.35, 0.1), (0.75, 0.6, 0.3)), aR: L((0.95, 0.2, -0.1), (0.75, 0.55, 0.2)),
            lL: L((0.14, -0.8, 0.55), (0.04, -0.75, -0.65)), lR: L((0.16, -0.95, -0.25), (0.04, -0.55, -0.85)),
            foot: (35, 35), flat: false, plant: 0),
    ])
    /// Head-down plunge; the body axis is supplied by the animator.
    static let dive = Clip(loop: true, [
        Key(0, spine: (-9, 0, 0), head: (-24, 0, 0),
            aL: L((0.42, -0.85, -0.45), (0.3, -0.9, -0.45)), aR: L((0.42, -0.85, -0.45), (0.3, -0.9, -0.45)),
            lL: L((0.03, -1, -0.12), (0.02, -0.95, -0.25)), lR: L((0.05, -1, 0.06), (0.02, -0.9, -0.42)),
            foot: (65, 65), flat: false, plant: 0),
        Key(0.3, spine: (-11, 2, 1), head: (-24, 2, 0),
            aL: L((0.48, -0.85, -0.4), (0.33, -0.9, -0.4)), aR: L((0.4, -0.85, -0.5), (0.28, -0.9, -0.5)),
            lL: L((0.03, -1, -0.06), (0.02, -0.95, -0.3)), lR: L((0.05, -1, 0.0), (0.02, -0.92, -0.38)),
            foot: (65, 65), flat: false, plant: 0),
        Key(0.6, spine: (-9, 0, 0), head: (-24, 0, 0),
            aL: L((0.42, -0.85, -0.45), (0.3, -0.9, -0.45)), aR: L((0.42, -0.85, -0.45), (0.3, -0.9, -0.45)),
            lL: L((0.03, -1, -0.12), (0.02, -0.95, -0.25)), lR: L((0.05, -1, 0.06), (0.02, -0.9, -0.42)),
            foot: (65, 65), flat: false, plant: 0),
    ])

    // MARK: Swinging. Time is the swing phase: 0 top of the back-swing, 0.5 bottom, 1 top of the front-swing.
    // Keyed holding on with the RIGHT hand.

    static let swings: [Clip] = [
        Clip([ // Long and loose: coil on the drop, whip through the bottom, legs kick out over the top.
            Key(0, pel: (20, -10, 0), spine: (8, -16, 0), head: (-16, 10, 0),
                aL: L((0.35, 0.35, 0.85), (0.05, 0.85, 0.5)), aR: L((0.1, 1, 0.15), (0.02, 1, 0.05)),
                lL: L((0.08, -0.45, 0.9), (0.02, -0.75, -0.65)), lR: L((0.08, -0.95, 0.25), (0.02, -0.45, -0.9)),
                foot: (35, 45), flat: false, plant: 0),
            Key(0.27, pel: (12, -13, 0), spine: (-4, -18, 0), head: (-6, 13, 0),
                aL: L((0.75, 0.25, 0.4), (0.6, 0.6, 0.25)), aR: L((0.08, 1, 0.1), (0.02, 1, 0.02)),
                lL: L((0.09, -0.8, 0.45), (0.02, -0.65, -0.8)), lR: L((0.09, -0.98, -0.08), (0.02, -0.35, -0.95)),
                foot: (45, 55), flat: false, plant: 0),
            Key(0.5, pel: (-6, -14, 0), spine: (-20, -20, 0), head: (10, 16, 0),
                aL: L((0.85, -0.15, -0.5), (0.65, 0.1, -0.75)), aR: L((0.06, 1, 0.0), (0.02, 1, -0.02)),
                lL: L((0.1, -0.95, -0.36), (0.02, -0.85, -0.5)), lR: L((0.1, -0.95, -0.55), (0.02, -0.5, -0.86)),
                foot: (60, 60), flat: false, plant: 0),
            Key(0.74, pel: (-22, -12, 0), spine: (0, -17, 0), head: (8, 13, 0),
                aL: L((0.85, -0.4, 0.05), (0.7, -0.25, 0.4)), aR: L((0.07, 1, -0.06), (0.02, 1, -0.01)),
                lL: L((0.1, -0.75, 0.6), (0.03, -0.7, 0.45)), lR: L((0.1, -0.72, 0.5), (0.02, -0.95, -0.4)),
                foot: (62, 52), flat: false, plant: 0),
            Key(1, pel: (-28, -8, 0), spine: (24, -12, 0), head: (6, 8, 0),
                aL: L((0.6, -0.35, 0.6), (0.25, 0.1, 0.95)), aR: L((0.08, 1, -0.1), (0.02, 1, 0)),
                lL: L((0.1, -0.3, 0.95), (0.03, -0.35, 0.95)), lR: L((0.1, -0.05, 1), (0.02, -0.95, 0.15)),
                foot: (55, 40), flat: false, plant: 0),
        ]),
        Clip([ // Both hands on the line, knees drawn up, then a full pike.
            Key(0, pel: (12, 0, 0), spine: (12, -4, 0), head: (-10, 0, 0),
                aL: L((-0.02, 0.8, 0.55), (-0.35, 0.95, 0.1)), aR: L((0.1, 1, 0.12), (0.02, 1, 0.05)),
                lL: L((0.1, -0.2, 0.98), (0.02, -0.85, -0.55)), lR: L((0.1, -0.35, 0.95), (0.02, -0.75, -0.65)),
                foot: (30, 30), flat: false, plant: 0),
            Key(0.28, pel: (8, 0, 0), spine: (-2, -4, 0), head: (-2, 0, 0),
                aL: L((-0.01, 0.84, 0.52), (-0.35, 0.95, 0.07)), aR: L((0.08, 1, 0.06), (0.02, 1, 0.02)),
                lL: L((0.08, -0.75, 0.6), (0.02, -0.75, -0.7)), lR: L((0.08, -0.85, 0.45), (0.02, -0.6, -0.82)),
                foot: (42, 48), flat: false, plant: 0),
            Key(0.5, pel: (-6, 0, 0), spine: (-18, -4, 0), head: (8, 0, 0),
                aL: L((0.0, 0.85, 0.5), (-0.35, 0.95, 0.05)), aR: L((0.06, 1, 0), (0.02, 1, 0)),
                lL: L((0.06, -1, -0.32), (0.02, -0.95, -0.4)), lR: L((0.06, -1, -0.2), (0.02, -0.85, -0.55)),
                foot: (62, 62), flat: false, plant: 0),
            Key(0.75, pel: (-24, 0, 0), spine: (4, -4, 0), head: (8, 0, 0),
                aL: L((-0.01, 0.85, 0.5), (-0.35, 0.95, 0.05)), aR: L((0.07, 1, -0.05), (0.02, 1, 0)),
                lL: L((0.11, -0.68, 0.72), (0.06, -0.75, 0.5)), lR: L((0.11, -0.75, 0.64), (0.06, -0.85, 0.35)),
                foot: (60, 60), flat: false, plant: 0),
            Key(1, pel: (-32, 0, 0), spine: (28, -4, 0), head: (10, 0, 0),
                aL: L((-0.02, 0.85, 0.5), (-0.35, 0.95, 0.05)), aR: L((0.08, 1, -0.08), (0.02, 1, 0)),
                lL: L((0.16, 0.0, 1), (0.1, 0.0, 1)), lR: L((0.16, -0.1, 1), (0.1, -0.1, 1)),
                foot: (55, 55), flat: false, plant: 0),
        ]),
        Clip([ // Side-on carve: hips turned out, one knee hooked, free hand skimming.
            Key(0, pel: (12, 28, 6), spine: (4, -8, -4), head: (-8, -22, 0),
                aL: L((0.9, 0.3, 0.25), (0.6, 0.75, 0.3)), aR: L((0.12, 1, 0.1), (0.02, 1, 0.05)),
                lL: L((0.3, -0.75, 0.55), (0.05, -0.65, -0.75)), lR: L((0.05, -0.9, 0.45), (0.02, -0.3, -0.95)),
                foot: (40, 40), flat: false, plant: 0),
            Key(0.27, pel: (8, 36, 9), spine: (-4, -10, -7), head: (-2, -28, 0),
                aL: L((0.98, 0.1, 0.02), (0.85, 0.25, 0.15)), aR: L((0.09, 1, 0.05), (0.02, 1, 0.02)),
                lL: L((0.38, -0.86, 0.28), (0.18, -0.8, -0.5)), lR: L((0.03, -0.82, 0.55), (-0.04, -0.25, -0.98)),
                foot: (50, 45), flat: false, plant: 0),
            Key(0.5, pel: (0, 40, 11), spine: (-13, -10, -9), head: (4, -30, 0),
                aL: L((1, -0.25, -0.12), (0.9, -0.38, 0.02)), aR: L((0.06, 1, 0), (0.02, 1, 0)),
                lL: L((0.42, -0.9, 0.02), (0.3, -0.95, -0.14)), lR: L((0.02, -0.85, 0.5), (-0.1, -0.35, -0.95)),
                foot: (60, 50), flat: false, plant: 0),
            Key(0.76, pel: (-12, 32, 8), spine: (2, -8, -6), head: (4, -25, 0),
                aL: L((0.95, 0.0, 0.25), (0.8, 0.15, 0.45)), aR: L((0.07, 1, -0.05), (0.02, 1, 0)),
                lL: L((0.3, -0.68, 0.64), (0.15, -0.85, 0.3)), lR: L((0.06, -0.5, 0.82), (-0.06, -0.6, -0.8)),
                foot: (60, 46), flat: false, plant: 0),
            Key(1, pel: (-20, 22, 4), spine: (15, -6, -2), head: (4, -18, 0),
                aL: L((0.75, 0.3, 0.6), (0.4, 0.75, 0.55)), aR: L((0.08, 1, -0.08), (0.02, 1, 0)),
                lL: L((0.2, -0.3, 0.95), (0.05, -0.5, 0.85)), lR: L((0.1, -0.1, 1), (-0.02, -0.75, -0.6)),
                foot: (55, 40), flat: false, plant: 0),
        ]),
    ]
    /// Off the line: legs carry through, the chest opens, arms sweep down and out to balance.
    static let release = Clip([
        Key(0, pel: (-20, 0, 0), spine: (10, -6, 0), head: (2, 4, 0),
            aL: L((0.7, 0.1, 0.55), (0.4, 0.4, 0.75)), aR: L((0.2, 1, 0.05), (0.1, 1, 0.15)),
            lL: L((0.1, -0.5, 0.85), (0.03, -0.8, 0.3)), lR: L((0.1, -0.35, 0.92), (0.02, -0.95, -0.1)),
            foot: (55, 45), flat: false, plant: 0),
        Key(0.22, pel: (2, 0, 0), spine: (-20, 0, 0), head: (-4, 0, 0),
            aL: L((0.95, 0.4, -0.2), (0.85, 0.55, -0.1)), aR: L((0.85, 0.65, -0.15), (0.7, 0.75, -0.05)),
            lL: L((0.08, -0.98, 0.12), (0.02, -0.9, -0.4)), lR: L((0.1, -0.85, 0.45), (0.02, -0.75, -0.62)),
            foot: (60, 50), flat: false, plant: 0),
        Key(0.6, pel: (15, 0, 0), spine: (-11, 3, 0), head: (4, 0, 0),
            aL: L((0.97, 0.22, 0.0), (0.8, 0.5, 0.2)), aR: L((0.97, 0.3, 0.0), (0.75, 0.6, 0.25)),
            lL: L((0.14, -0.85, 0.4), (0.04, -0.72, -0.68)), lR: L((0.16, -0.95, -0.12), (0.04, -0.58, -0.82)),
            foot: (38, 38), flat: false, plant: 0),
    ])

    // MARK: Air tricks

    private static func airKey(_ t: Float, spin: (Float, Float, Float), bend: Float, _ aL: Limb, _ aR: Limb,
                               _ lL: Limb, _ lR: Limb, head: Float = 0) -> Key {
        Key(t, spin: spin, spine: (bend, 0, 0), head: (head, 0, 0), aL: aL, aR: aR, lL: lL, lR: lR,
            foot: (50, 50), flat: false, plant: 0)
    }
    private static let openArm = L((0.95, 0.3, 0.1), (0.8, 0.55, 0.15))
    private static let highArm = L((0.4, 0.9, 0.1), (0.2, 1, 0.1))
    private static let hugArm = L((0.15, -0.75, 0.6), (-0.8, 0.15, 0.55))
    private static let longLeg = L((0.05, -1, -0.08), (0.02, -1, -0.14))
    private static let bentLeg = L((0.12, -0.8, 0.5), (0.03, -0.7, -0.7))

    static let tricks: [(name: String, clip: Clip)] = [
        ("Slipflip", Clip([
            airKey(0, spin: (0, 0, 0), bend: -8, highArm, highArm, longLeg, bentLeg),
            airKey(0.16, spin: (70, 0, 0), bend: 28, tuckArm, tuckArm, tuckLeg, tuckLeg, head: 20),
            airKey(0.42, spin: (275, 0, 0), bend: 30, tuckArm, tuckArm, tuckLeg, tuckLeg, head: 20),
            airKey(0.6, spin: (352, 0, 0), bend: -6, openArm, openArm, bentLeg, longLeg),
            airKey(0.72, spin: (360, 0, 0), bend: -8, openArm, openArm, bentLeg, longLeg),
        ])),
        ("Long Gainer", Clip([
            airKey(0, spin: (0, 0, 0), bend: 6, highArm, highArm, bentLeg, longLeg),
            airKey(0.18, spin: (-45, 0, 0), bend: -22, highArm, highArm, longLeg, longLeg, head: -18),
            airKey(0.5, spin: (-190, 0, 0), bend: -26, openArm, openArm, longLeg, L((0.1, -0.7, 0.6), (0, -0.4, -0.9)), head: -22),
            airKey(0.8, spin: (-325, 0, 0), bend: -8, openArm, openArm, bentLeg, longLeg),
            airKey(0.95, spin: (-360, 0, 0), bend: 0, openArm, openArm, bentLeg, longLeg),
        ])),
        ("Drill Line", Clip([
            airKey(0, spin: (0, 0, 0), bend: 0, highArm, highArm, longLeg, longLeg),
            airKey(0.2, spin: (72, 60, 0), bend: -4, hugArm, hugArm, longLeg, longLeg, head: -16),
            airKey(0.68, spin: (78, 640, 0), bend: -4, hugArm, hugArm, longLeg, longLeg, head: -16),
            airKey(0.88, spin: (18, 716, 0), bend: -10, openArm, openArm, bentLeg, longLeg),
            airKey(1.0, spin: (0, 720, 0), bend: -8, openArm, openArm, bentLeg, longLeg),
        ])),
        ("Windmill", Clip([
            airKey(0, spin: (0, 0, 0), bend: 0, openArm, highArm, bentLeg, longLeg),
            airKey(0.18, spin: (8, 0, 60), bend: 0, L((1, 0.1, 0), (1, 0.1, 0)), L((1, 0.1, 0), (1, 0.1, 0)),
                   L((0.75, -0.7, 0), (0.7, -0.7, -0.1)), L((0.75, -0.7, 0), (0.7, -0.7, -0.1))),
            airKey(0.6, spin: (8, 0, 300), bend: 0, L((1, 0.1, 0), (1, 0.1, 0)), L((1, 0.1, 0), (1, 0.1, 0)),
                   L((0.75, -0.7, 0), (0.7, -0.7, -0.1)), L((0.75, -0.7, 0), (0.7, -0.7, -0.1))),
            airKey(0.8, spin: (0, 0, 360), bend: -6, openArm, openArm, bentLeg, longLeg),
        ])),
        ("Full Spool", Clip([
            airKey(0, spin: (0, 0, 0), bend: 0, highArm, highArm, longLeg, bentLeg),
            airKey(0.2, spin: (-60, 40, 0), bend: -14, highArm, hugArm, longLeg, longLeg, head: -12),
            airKey(0.5, spin: (-215, 210, 0), bend: -8, hugArm, hugArm, longLeg, longLeg, head: -10),
            airKey(0.8, spin: (-335, 350, 0), bend: 4, openArm, openArm, bentLeg, longLeg),
            airKey(0.95, spin: (-360, 360, 0), bend: 0, openArm, openArm, bentLeg, longLeg),
        ])),
    ]

    // MARK: Traversal moves

    static let zip = Clip([
        Key(0, pel: (30, 0, 0), spine: (10, 0, 0), head: (-26, 0, 0),
            aL: L((0.12, 0.55, 0.85), (0, 0.5, 0.9)), aR: L((0.12, 0.55, 0.85), (0, 0.5, 0.9)),
            lL: L((0.1, -0.5, 0.85), (0.02, -0.75, -0.65)), lR: L((0.1, -0.7, 0.6), (0.02, -0.4, -0.95)),
            foot: (30, 30), flat: false, plant: 0),
        Key(0.18, pel: (64, 0, 0), spine: (-12, 0, 0), head: (-40, 0, 0),
            aL: L((0.4, -0.75, -0.5), (0.25, -0.9, -0.3)), aR: L((0.4, -0.75, -0.5), (0.25, -0.9, -0.3)),
            lL: L((0.05, -1, -0.05), (0.02, -0.95, -0.25)), lR: L((0.06, -0.9, 0.3), (0.02, -0.65, -0.8)),
            foot: (65, 55), flat: false, plant: 0),
        Key(0.5, pel: (58, 0, 0), spine: (-14, 0, 0), head: (-38, 0, 0),
            aL: L((0.55, -0.65, -0.5), (0.35, -0.9, -0.25)), aR: L((0.55, -0.65, -0.5), (0.35, -0.9, -0.25)),
            lL: L((0.05, -1, 0.0), (0.02, -0.92, -0.35)), lR: L((0.06, -0.85, 0.45), (0.02, -0.6, -0.85)),
            foot: (65, 55), flat: false, plant: 0),
    ])
    /// Quick forward pull on both lines when there is nothing to swing from.
    static let airPull = Clip([
        Key(0, pel: (8, 0, 0), spine: (-6, 0, 0), head: (-4, 0, 0),
            aL: L((0.15, 0.3, 0.95), (0.05, 0.25, 1)), aR: L((0.15, 0.3, 0.95), (0.05, 0.25, 1)),
            lL: L((0.1, -0.95, -0.2), (0.02, -0.6, -0.85)), lR: L((0.1, -0.7, 0.6), (0.02, -0.7, -0.7)),
            foot: (45, 45), flat: false, plant: 0),
        Key(0.14, pel: (38, 0, 0), spine: (-10, 0, 0), head: (-26, 0, 0),
            aL: L((0.45, -0.7, -0.55), (0.2, -0.75, 0.2)), aR: L((0.45, -0.7, -0.55), (0.2, -0.75, 0.2)),
            lL: L((0.08, -1, -0.1), (0.02, -0.95, -0.3)), lR: L((0.08, -1, 0.05), (0.02, -0.85, -0.5)),
            foot: (60, 60), flat: false, plant: 0),
        Key(0.42, pel: (22, 0, 0), spine: (-8, 0, 0), head: (-10, 0, 0), aL: openArm, aR: openArm,
            lL: bentLeg, lR: longLeg, foot: (45, 45), flat: false, plant: 0),
    ])
    static let perch = Clip(loop: true, [
        Key(0, hip: (0, -0.5, -0.04), pel: (26, -8, 0), spine: (22, 6, 0), head: (-30, 4, 0),
            aL: L((0.25, -0.75, 0.6), (-0.05, -1, 0.15)), aR: L((0.35, -0.6, 0.55), (-0.4, -0.55, 0.65)),
            lL: L((0.42, 0.12, 0.9), (0.05, -0.95, -0.42)), lR: L((0.5, -0.12, 0.85), (0.05, -0.85, -0.55)), foot: (0, 14)),
        Key(1.6, hip: (0, -0.52, -0.04), pel: (28, -10, 0), spine: (18, 8, 0), head: (-28, -10, 0),
            aL: L((0.25, -0.75, 0.6), (-0.05, -1, 0.12)), aR: L((0.35, -0.6, 0.52), (-0.4, -0.55, 0.62)),
            lL: L((0.42, 0.15, 0.9), (0.05, -0.95, -0.46)), lR: L((0.5, -0.1, 0.85), (0.05, -0.85, -0.58)), foot: (0, 14)),
        Key(3.2, hip: (0, -0.5, -0.04), pel: (26, -8, 0), spine: (22, 6, 0), head: (-30, 4, 0),
            aL: L((0.25, -0.75, 0.6), (-0.05, -1, 0.15)), aR: L((0.35, -0.6, 0.55), (-0.4, -0.55, 0.65)),
            lL: L((0.42, 0.12, 0.9), (0.05, -0.95, -0.42)), lR: L((0.5, -0.12, 0.85), (0.05, -0.85, -0.55)), foot: (0, 14)),
    ])
    /// Explosive take-off from a perch: coil, full extension, half-turn tuck.
    static let launch = Clip([
        Key(0, hip: (0, -0.45, 0), pel: (38, 0, 0), spine: (24, 0, 0), head: (-34, 0, 0),
            aL: L((0.35, -0.5, -0.85), (0.2, -0.6, -0.7)), aR: L((0.35, -0.5, -0.85), (0.2, -0.6, -0.7)),
            lL: L((0.25, -0.15, 1), (0.05, -0.8, -0.6)), lR: L((0.25, -0.15, 1), (0.05, -0.8, -0.6)), plant: 0),
        Key(0.12, pel: (34, 0, 0), spine: (-14, 0, 0), head: (-24, 0, 0),
            aL: L((0.15, 0.85, 0.5), (0.05, 0.95, 0.3)), aR: L((0.2, 0.8, 0.6), (0.05, 0.95, 0.35)),
            lL: L((0.04, -1, -0.1), (0.02, -1, -0.12)), lR: L((0.04, -1, 0.0), (0.02, -0.95, -0.25)),
            foot: (65, 65), flat: false, plant: 0),
        Key(0.32, spin: (120, 0, 0), spine: (24, 0, 0), head: (10, 0, 0), aL: tuckArm, aR: tuckArm, lL: tuckLeg, lR: tuckLeg,
            foot: (40, 40), flat: false, plant: 0),
        Key(0.56, spin: (330, 0, 0), spine: (6, 0, 0), aL: openArm, aR: openArm, lL: bentLeg, lR: longLeg,
            foot: (40, 40), flat: false, plant: 0),
        Key(0.68, spin: (360, 0, 0), spine: (-6, 0, 0), aL: openArm, aR: openArm, lL: bentLeg, lR: longLeg,
            foot: (40, 40), flat: false, plant: 0),
    ])
    static let wallKick = Clip([
        Key(0, pel: (20, 0, 0), spine: (20, 0, 0), aL: tuckArm, aR: tuckArm, lL: tuckLeg, lR: tuckLeg,
            foot: (10, 10), flat: false, plant: 0),
        Key(0.1, spin: (-20, 0, 0), spine: (-18, 0, 0), aL: highArm, aR: highArm, lL: longLeg, lR: longLeg,
            foot: (60, 60), flat: false, plant: 0),
        Key(0.36, spin: (-205, 170, 0), spine: (-14, 0, 0), aL: openArm, aR: hugArm, lL: longLeg, lR: bentLeg,
            foot: (50, 50), flat: false, plant: 0),
        Key(0.66, spin: (-360, 360, 0), spine: (0, 0, 0), aL: openArm, aR: openArm, lL: bentLeg, lR: longLeg,
            foot: (40, 40), flat: false, plant: 0),
    ])
    /// Over the lip of a roof at the end of a wall run: hands plant, knees shoot through, straight into a stride.
    /// The hop is short, so there is no flip to get caught halfway through.
    static let vault = Clip([
        Key(0, pel: (30, 0, 0), spine: (22, 0, 0), head: (-24, 0, 0),
            aL: L((0.2, 0.2, 0.95), (0.05, -0.3, 0.95)), aR: L((0.2, 0.2, 0.95), (0.05, -0.3, 0.95)),
            lL: L((0.1, -0.7, 0.6), (0.02, -0.6, -0.8)), lR: L((0.1, -0.95, -0.2), (0.02, -0.7, -0.7)),
            foot: (30, 45), flat: false, plant: 0),
        Key(0.12, pel: (44, 0, 8), spine: (18, 0, 0), head: (-36, 0, 0),
            aL: L((0.25, -0.75, 0.6), (0.05, -1, 0.2)), aR: L((0.6, -0.5, 0.5), (0.4, -0.3, 0.8)),
            lL: L((0.3, -0.05, 0.95), (0.1, -0.7, -0.7)), lR: L((0.35, -0.3, 0.9), (0.1, -0.5, -0.85)),
            foot: (30, 30), flat: false, plant: 0),
        Key(0.28, pel: (8, 14, -4), spine: (14, -18, 0), head: (-16, 0, 0),
            aL: L((0.7, -0.4, -0.6), (0.5, -0.5, -0.4)), aR: L((0.5, -0.3, 0.8), (0.1, 0.2, 0.95)),
            lL: L((0.08, -0.35, 0.95), (0.02, -0.95, 0.2)), lR: L((0.1, -0.75, 0.35), (0.02, -0.45, -0.9)),
            foot: (5, 35), flat: false, plant: 0),
        Key(0.46, pel: (12, 8, 0), spine: (6, -10, 0), head: (-12, 0, 0),
            aL: openArm, aR: L((0.8, -0.1, 0.4), (0.5, 0.3, 0.7)),
            lL: L((0.08, -0.75, 0.6), (0.02, -0.98, -0.1)), lR: L((0.1, -0.95, -0.2), (0.02, -0.55, -0.85)),
            foot: (10, 40), flat: false, plant: 0),
    ])
    static let land = Clip([
        Key(0, hip: (0, -0.12, 0), pel: (10, 0, 0), spine: (8, 0, 0), head: (-8, 0, 0),
            aL: L((0.8, -0.1, 0.2), (0.5, 0.4, 0.6)), aR: L((0.8, -0.1, 0.2), (0.5, 0.4, 0.6)),
            lL: L((0.16, -0.85, 0.55), (0.05, -0.95, -0.3)), lR: L((0.16, -0.95, 0.25), (0.05, -0.85, -0.55)), foot: (6, 16)),
        Key(0.09, hip: (0, -0.36, -0.02), pel: (26, 0, 0), spine: (24, 0, 0), head: (-28, 0, 0),
            aL: L((0.55, -0.75, 0.2), (0.2, -0.7, 0.7)), aR: L((0.55, -0.75, 0.1), (0.2, -0.75, 0.6)),
            lL: L((0.24, -0.4, 0.9), (0.05, -0.9, -0.5)), lR: L((0.24, -0.6, 0.75), (0.05, -0.75, -0.7)), foot: (0, 16)),
        Key(0.32, hip: (0, -0.03, 0), pel: (4, -4, 0), spine: (6, 2, 0), head: (-6, 0, 0)),
    ])
    /// Three-point landing for big drops.
    static let heavyLand = Clip([
        Key(0, hip: (0, -0.2, 0), pel: (14, 0, 0), spine: (10, 0, 0), aL: openArm, aR: openArm,
            lL: L((0.2, -0.7, 0.7), (0.05, -0.95, -0.35)), lR: L((0.2, -0.8, 0.5), (0.05, -0.85, -0.55)), foot: (0, 10)),
        Key(0.08, hip: (0, -0.58, 0.02), pel: (34, 14, 0), spine: (30, 12, 0), head: (-34, -8, 0),
            aL: L((0.2, -0.95, 0.4), (0.05, -1, 0.15)), aR: L((0.8, 0.35, -0.6), (0.6, 0.7, -0.5)),
            lL: L((0.3, 0.1, 0.95), (0.05, -0.95, -0.4)), lR: L((0.75, -0.6, -0.1), (0.35, -0.55, -0.8)), foot: (0, 40)),
        Key(0.34, hip: (0, -0.54, 0.02), pel: (30, 14, 0), spine: (28, 12, 0), head: (-42, -10, 0),
            aL: L((0.2, -0.95, 0.4), (0.05, -1, 0.15)), aR: L((0.85, 0.2, -0.5), (0.65, 0.55, -0.55)),
            lL: L((0.3, 0.05, 0.95), (0.05, -0.95, -0.4)), lR: L((0.72, -0.62, -0.1), (0.35, -0.55, -0.8)), foot: (0, 40)),
        Key(0.62, hip: (0, -0.03, 0), pel: (4, -4, 0), spine: (6, 2, 0), head: (-6, 0, 0)),
    ])
    static let roll = Clip([
        Key(0, hip: (0, -0.25, 0), pel: (20, 0, 0), spine: (24, 0, 0), head: (10, 0, 0),
            aL: L((0.25, -0.2, 0.95), (0.05, -0.6, 0.8)), aR: L((0.25, -0.2, 0.95), (0.05, -0.6, 0.8)),
            lL: L((0.12, -0.7, 0.7), (0.05, -0.9, -0.5)), lR: L((0.12, -0.9, 0.3), (0.05, -0.7, -0.75)), foot: (0, 20)),
        Key(0.13, hip: (0, -0.52, 0), spin: (120, 0, 0), spine: (46, 0, 0), head: (34, 0, 0), aL: tuckArm, aR: tuckArm,
            lL: tuckLeg, lR: tuckLeg, foot: (20, 20), flat: false, plant: 0),
        Key(0.28, hip: (0, -0.6, 0), spin: (260, 0, 0), spine: (46, 0, 0), head: (34, 0, 0), aL: tuckArm, aR: tuckArm,
            lL: tuckLeg, lR: tuckLeg, foot: (10, 10), flat: false, plant: 0),
        Key(0.42, hip: (0, -0.42, 0), spin: (352, 0, 0), pel: (18, 0, 0), spine: (24, 0, 0), head: (-14, 0, 0),
            aL: L((0.35, -0.8, 0.4), (0, -0.2, 0.95)), aR: L((0.4, -0.7, -0.5), (0.2, -0.75, 0.4)),
            lL: L((0.15, -0.35, 0.95), (0.05, -0.95, -0.4)), lR: L((0.15, -0.75, 0.55), (0.05, -0.6, -0.8)),
            foot: (0, 0), flat: false, plant: 0.6),
        Key(0.56, hip: (0, -0.1, 0), spin: (360, 0, 0), pel: (12, -8, 0), spine: (12, 12, 0), head: (-14, -6, 0),
            aL: L((0.35, -0.75, -0.6), (0.2, -0.75, 0.45)), aR: L((0.3, -0.85, 0.4), (-0.25, 0.15, 0.95)),
            lL: L((0.03, -0.88, 0.48), (0.02, -0.92, -0.38)), lR: L((0.03, -1, -0.05), (0.02, -0.3, -1)), foot: (0, 60)),
    ])
    /// Botched trick landing.
    static let stumble = Clip([
        Key(0, hip: (0, -0.3, 0), pel: (36, 0, 0), spine: (30, 10, 0), head: (-10, 0, 0),
            aL: L((0.6, 0.2, 0.8), (0.3, 0.1, 0.95)), aR: L((0.8, 0.3, 0.4), (0.5, 0.4, 0.7)),
            lL: L((0.15, -0.6, 0.8), (0.05, -0.95, -0.4)), lR: L((0.2, -0.9, -0.3), (0.05, -0.6, -0.8)), foot: (0, 30)),
        Key(0.2, hip: (0, -0.42, 0.05), pel: (48, 12, 0), spine: (30, -14, 0), head: (-30, 0, 0),
            aL: L((0.4, -0.7, 0.7), (0.1, -1, 0.3)), aR: L((0.8, 0.1, -0.6), (0.6, 0.4, -0.5)),
            lL: L((0.2, -0.7, 0.3), (0.05, -0.5, -0.85)), lR: L((0.15, -0.2, 0.98), (0.05, -0.95, -0.35)), foot: (30, 0)),
        Key(0.45, hip: (0, -0.2, 0), pel: (26, -10, 0), spine: (18, 10, 0), head: (-16, 0, 0),
            aL: L((0.6, -0.4, 0.5), (0.3, -0.2, 0.9)), aR: L((0.5, -0.8, -0.3), (0.3, -0.6, 0.6)),
            lL: L((0.15, -0.65, 0.75), (0.05, -0.95, -0.35)), lR: L((0.2, -0.95, 0.1), (0.05, -0.7, -0.7)), foot: (0, 24)),
        Key(0.72, hip: (0, -0.03, 0), pel: (4, -4, 0), spine: (6, 2, 0), head: (-6, 0, 0)),
    ])

    // MARK: Hero combat. Impact frames are listed in Moves.

    private static func guardKey(_ t: Float) -> Key {
        Key(t, hip: (0, -0.1, 0), pel: (6, -28, 0), spine: (12, 12, 0), head: (-10, 14, 0),
            aL: guardL, aR: guardR, lL: frontLeg, lR: backLeg, foot: (0, 18))
    }
    static let straight = Clip([
        Key(0, hip: (0, -0.12, -0.03), pel: (4, -40, 0), spine: (10, -24, 0), head: (-8, 48, 0),
            aL: guardL, aR: L((0.55, -0.5, -0.7), (-0.05, 0.25, 0.95)), lL: frontLeg, lR: backLeg, foot: (0, 20)),
        Key(0.12, hip: (0, -0.18, 0.14), pel: (12, 24, 0), spine: (16, 42, 0), head: (-14, -52, 0),
            aL: L((0.4, -0.75, -0.55), (-0.15, 0.5, 0.8)), aR: L((-0.12, 0.05, 1), (-0.05, 0.06, 1)),
            lL: L((0.18, -0.72, 0.72), (0.04, -1, -0.12)), lR: L((0.2, -0.85, -0.55), (0.1, -0.8, -0.62)), foot: (0, 42)),
        Key(0.2, hip: (0, -0.18, 0.15), pel: (12, 26, 0), spine: (16, 44, 0), head: (-14, -54, 0),
            aL: L((0.4, -0.75, -0.55), (-0.15, 0.5, 0.8)), aR: L((-0.12, 0.05, 1), (-0.05, 0.04, 1)),
            lL: L((0.18, -0.72, 0.72), (0.04, -1, -0.12)), lR: L((0.2, -0.85, -0.55), (0.1, -0.8, -0.62)), foot: (0, 44)),
        guardKey(0.46),
    ])
    static let hook = Clip([
        Key(0, hip: (0, -0.17, 0.08), pel: (10, 24, 0), spine: (14, 34, -6), head: (-10, -44, 0),
            aL: L((0.8, -0.3, -0.5), (0.1, 0.35, 0.9)), aR: guardR,
            lL: L((0.18, -0.75, 0.62), (0.04, -1, -0.2)), lR: backLeg, foot: (0, 30)),
        Key(0.12, hip: (0, -0.16, 0.12), pel: (8, -38, 4), spine: (12, -44, 8), head: (-8, 62, 0),
            aL: L((0.55, 0.05, 0.85), (-0.85, 0.05, 0.5)), aR: guardR,
            lL: L((0.22, -0.8, 0.55), (0.05, -0.95, -0.35)), lR: L((0.25, -0.95, 0.0), (0.12, -0.85, -0.6)), foot: (22, 6)),
        Key(0.2, hip: (0, -0.16, 0.11), pel: (8, -46, 4), spine: (12, -52, 8), head: (-8, 70, 0),
            aL: L((0.25, 0.08, 0.95), (-1, 0.0, 0.1)), aR: guardR,
            lL: L((0.22, -0.8, 0.55), (0.05, -0.95, -0.35)), lR: L((0.25, -0.95, 0.0), (0.12, -0.85, -0.6)), foot: (26, 6)),
        guardKey(0.46),
    ])
    static let roundhouse = Clip([
        Key(0, hip: (0, -0.14, 0.04), pel: (4, -46, 0), spine: (8, -20, 0), head: (-6, 52, 0),
            aL: guardL, aR: guardR, lL: frontLeg, lR: backLeg, foot: (0, 24)),
        Key(0.1, hip: (0, -0.02, 0.1), spin: (0, 50, 0), pel: (0, 0, 10), spine: (4, 14, -8), head: (-6, -30, 0),
            aL: L((0.6, -0.4, 0.6), (-0.1, 0.6, 0.7)), aR: L((0.7, -0.5, -0.4), (0.3, -0.2, 0.8)),
            lL: L((0.08, -1, 0.05), (0.05, -1, -0.15)), lR: L((0.6, -0.15, 0.75), (0.1, -0.5, -0.85)),
            foot: (10, 30), flat: false, plant: 1),
        Key(0.18, hip: (0, 0.02, 0.12), spin: (0, 110, 0), pel: (-8, 0, 24), spine: (0, 8, -14), head: (-4, -66, 0),
            aL: L((0.75, -0.45, -0.3), (0.3, 0.4, 0.75)), aR: L((0.6, -0.75, -0.3), (0.55, -0.7, 0.4)),
            lL: L((0.02, -1, 0), (0.02, -1, -0.08)), lR: L((0.98, 0.3, 0.18), (0.98, 0.35, 0.1)),
            foot: (0, 45), flat: false, plant: 1),
        Key(0.27, hip: (0, -0.02, 0.1), spin: (0, 200, 0), pel: (-2, 0, 16), spine: (4, 16, -6), head: (-4, -40, 0),
            aL: L((0.7, -0.4, 0.2), (0.1, 0.4, 0.85)), aR: L((0.7, -0.6, 0.1), (0.4, 0, 0.9)),
            lL: L((0.05, -1, 0.08), (0.04, -1, -0.18)), lR: L((0.8, -0.35, 0.35), (0.35, -0.75, -0.55)),
            foot: (6, 30), flat: false, plant: 1),
        Key(0.42, hip: (0, -0.12, 0.02), spin: (0, 330, 0), pel: (6, -18, 0), spine: (12, 10, 0), head: (-10, 10, 0),
            aL: guardL, aR: guardR, lL: frontLeg, lR: backLeg, foot: (0, 18)),
        { var k = guardKey(0.54); k.pose.spin.y = 2 * .pi; return k }(),
    ])
    /// Combo ender: back-flip double kick.
    static let riser = Clip([
        Key(0, hip: (0, -0.34, 0), pel: (28, 0, 0), spine: (22, 0, 0), head: (-30, 0, 0),
            aL: L((0.35, -0.6, -0.75), (0.2, -0.7, -0.4)), aR: L((0.35, -0.6, -0.75), (0.2, -0.7, -0.4)),
            lL: L((0.18, -0.45, 0.88), (0.05, -0.9, -0.5)), lR: L((0.18, -0.65, 0.7), (0.05, -0.75, -0.7)), foot: (0, 14)),
        Key(0.12, hip: (0, 0.12, 0.08), spin: (-38, 0, 0), spine: (-14, 0, 0), head: (0, 0, 0), aL: highArm, aR: openArm,
            lL: L((0.04, -1, 0.12), (0.02, -0.95, -0.25)), lR: L((0.06, -0.3, 0.95), (0.02, -0.35, 0.85)),
            foot: (50, 50), flat: false, plant: 0),
        Key(0.22, hip: (0, 0.42, 0.05), spin: (-105, 0, 0), spine: (-10, 0, 0), head: (-10, 0, 0), aL: openArm, aR: openArm,
            lL: L((0.06, -0.1, 1), (0.02, -0.12, 1)), lR: L((0.06, -0.95, 0.2), (0.02, -0.9, -0.3)),
            foot: (55, 55), flat: false, plant: 0),
        Key(0.4, hip: (0, 0.46, -0.2), spin: (-270, 0, 0), spine: (10, 0, 0), aL: openArm, aR: openArm,
            lL: tuckLeg, lR: bentLeg, foot: (30, 30), flat: false, plant: 0),
        Key(0.54, hip: (0, -0.22, -0.2), spin: (-356, 0, 0), pel: (20, 0, 0), spine: (20, 0, 0), head: (-26, 0, 0),
            aL: L((0.7, -0.5, 0.2), (0.3, -0.3, 0.8)), aR: L((0.7, -0.5, -0.3), (0.4, -0.5, 0.5)),
            lL: L((0.2, -0.55, 0.8), (0.05, -0.92, -0.45)), lR: L((0.2, -0.75, 0.5), (0.05, -0.75, -0.7)), foot: (0, 14)),
        { var k = guardKey(0.72); k.pose.spin.x = -2 * .pi; return k }(),
    ])
    static let launcher = Clip([
        Key(0, hip: (0, -0.36, 0), pel: (26, -30, 0), spine: (26, -22, 0), head: (-30, 36, 0),
            aL: guardL, aR: L((0.35, -0.95, -0.2), (0.0, -0.8, 0.6)),
            lL: L((0.2, -0.4, 0.9), (0.05, -0.92, -0.45)), lR: L((0.26, -0.7, 0.4), (0.1, -0.65, -0.8)), foot: (0, 26)),
        Key(0.12, hip: (0, -0.2, 0.1), pel: (10, 10, 0), spine: (6, 22, 0), head: (-14, -24, 0),
            aL: L((0.5, -0.8, -0.3), (0, 0.2, 0.95)), aR: L((0.05, -0.4, 0.95), (0, 0.75, 0.75)),
            lL: L((0.15, -0.8, 0.6), (0.05, -0.98, -0.25)), lR: L((0.2, -0.95, -0.3), (0.1, -0.85, -0.55)), foot: (0, 36)),
        Key(0.2, hip: (0, 0.12, 0.12), pel: (-10, 34, 0), spine: (-18, 26, 0), head: (-16, -30, 0),
            aL: L((0.55, -0.75, -0.45), (0.2, -0.3, 0.8)), aR: L((0.02, 0.95, 0.4), (0, 1, 0.08)),
            lL: L((0.05, -1, -0.1), (0.02, -1, -0.16)), lR: L((0.1, -0.5, 0.85), (0.02, -0.85, -0.6)),
            foot: (50, 40), flat: false, plant: 0),
        Key(0.36, hip: (0, 0.14, 0.12), pel: (-6, 46, 0), spine: (-12, 24, 0), head: (-10, -36, 0),
            aL: L((0.65, -0.65, -0.35), (0.35, -0.3, 0.75)), aR: L((0.1, 0.9, 0.3), (0.05, 1, 0.05)),
            lL: L((0.08, -1, -0.1), (0.02, -0.9, -0.4)), lR: L((0.12, -0.6, 0.75), (0.02, -0.8, -0.65)),
            foot: (45, 40), flat: false, plant: 0),
        guardKey(0.6),
    ])
    static let airKick = Clip([
        Key(0, pel: (0, -30, 0), spine: (10, -14, 0), head: (0, 36, 0), aL: openArm, aR: guardR,
            lL: bentLeg, lR: L((0.15, -0.3, 0.9), (0, -0.6, -0.8)), foot: (40, 30), flat: false, plant: 0),
        Key(0.1, pel: (-26, 26, 0), spine: (14, 12, 0), head: (6, -30, 0), aL: openArm, aR: L((0.6, -0.5, -0.6), (0.3, -0.3, 0.7)),
            lL: L((0.12, -0.85, -0.3), (0, -0.3, -0.95)), lR: L((-0.05, 0.05, 1), (-0.02, 0.05, 1)),
            foot: (45, 20), flat: false, plant: 0),
        Key(0.18, pel: (-26, 28, 0), spine: (14, 12, 0), head: (6, -32, 0), aL: openArm, aR: L((0.6, -0.5, -0.6), (0.3, -0.3, 0.7)),
            lL: L((0.12, -0.85, -0.3), (0, -0.3, -0.95)), lR: L((-0.05, 0.02, 1), (-0.02, 0.0, 1)),
            foot: (45, 20), flat: false, plant: 0),
        Key(0.4, spine: (0, 0, 0), aL: openArm, aR: openArm, lL: bentLeg, lR: longLeg, foot: (40, 40), flat: false, plant: 0),
    ])
    static let airSpin = Clip([
        Key(0, pel: (0, 20, 0), spine: (6, 20, 0), aL: hugArm, aR: openArm, lL: bentLeg, lR: bentLeg,
            foot: (40, 40), flat: false, plant: 0),
        Key(0.13, spin: (0, -190, 0), pel: (0, 0, -12), spine: (0, -16, 0), head: (0, 20, 0),
            aL: L((0.95, -0.2, 0.3), (0.95, -0.1, 0.3)), aR: hugArm,
            lL: L((0.95, 0.1, -0.2), (0.98, 0.12, -0.1)), lR: L((0.05, -0.9, 0.4), (0, -0.5, -0.85)),
            foot: (30, 40), flat: false, plant: 0),
        Key(0.22, spin: (0, -290, 0), pel: (0, 0, -8), spine: (0, -10, 0),
            aL: L((0.95, -0.1, 0.1), (0.9, 0.1, 0.3)), aR: openArm,
            lL: L((0.85, -0.35, 0.1), (0.5, -0.7, -0.4)), lR: bentLeg, foot: (35, 40), flat: false, plant: 0),
        Key(0.42, spin: (0, -360, 0), aL: openArm, aR: openArm, lL: bentLeg, lR: longLeg, foot: (40, 40), flat: false, plant: 0),
    ])
    /// Overhead axe kick that drives an airborne target into the ground.
    static let axe = Clip([
        Key(0, pel: (-10, 0, 0), spine: (-12, 0, 0), aL: openArm, aR: openArm, lL: longLeg,
            lR: L((0.05, 0.2, 1), (0, 0.4, 0.95)), foot: (40, 40), flat: false, plant: 0),
        Key(0.14, spin: (110, 0, 0), pel: (-20, 0, 0), spine: (18, 0, 0), head: (0, 0, 0), aL: openArm, aR: openArm, lL: bentLeg,
            lR: L((0.03, 0.85, 0.6), (0, 0.95, 0.4)), foot: (40, 20), flat: false, plant: 0),
        Key(0.26, spin: (335, 0, 0), pel: (6, 0, 0), spine: (24, 0, 0), head: (-8, 0, 0), aL: openArm, aR: openArm, lL: tuckLeg,
            lR: L((0.03, -0.55, 0.85), (0, -0.6, 0.8)), foot: (30, 20), flat: false, plant: 0),
        Key(0.36, spin: (372, 0, 0), pel: (10, 0, 0), spine: (26, 0, 0), head: (-12, 0, 0), aL: openArm, aR: openArm, lL: tuckLeg,
            lR: L((0.03, -0.95, 0.2), (0, -1, 0.1)), foot: (30, 20), flat: false, plant: 0),
        Key(0.52, spin: (360, 0, 0), aL: openArm, aR: openArm, lL: bentLeg, lR: longLeg, foot: (40, 40), flat: false, plant: 0),
    ])
    /// Feet-first flying kick at the end of a line.
    static let lineStrike = Clip([
        Key(0, pel: (34, 0, 0), spine: (6, 0, 0), head: (-28, 0, 0),
            aL: L((0.1, 0.35, 0.95), (0, 0.3, 1)), aR: L((0.1, 0.35, 0.95), (0, 0.3, 1)),
            lL: L((0.1, -0.9, -0.2), (0.02, -0.5, -0.9)), lR: L((0.1, -0.7, 0.4), (0.02, -0.5, -0.9)),
            foot: (40, 40), flat: false, plant: 0),
        Key(0.16, pel: (-50, 14, 0), spine: (30, 6, 0), head: (14, -14, 0),
            aL: L((0.6, 0.1, 0.7), (0.2, 0.6, 0.7)), aR: L((0.7, -0.4, -0.5), (0.5, -0.3, 0.5)),
            lL: L((0.12, -0.35, 0.8), (0.02, -0.9, -0.5)), lR: L((-0.02, -0.55, 0.85), (-0.02, -0.5, 0.88)),
            foot: (30, 10), flat: false, plant: 0),
        Key(0.6, pel: (-52, 14, 0), spine: (30, 6, 0), head: (14, -14, 0),
            aL: L((0.6, 0.1, 0.7), (0.2, 0.6, 0.7)), aR: L((0.7, -0.4, -0.5), (0.5, -0.3, 0.5)),
            lL: L((0.12, -0.35, 0.8), (0.02, -0.9, -0.5)), lR: L((-0.02, -0.55, 0.85), (-0.02, -0.5, 0.88)),
            foot: (30, 10), flat: false, plant: 0),
    ])
    static let lineThrow = Clip([
        Key(0, hip: (0, -0.12, -0.03), pel: (4, 30, 0), spine: (8, 26, 0), head: (-8, -46, 0),
            aL: L((0.5, -0.4, -0.75), (0.0, 0.3, 0.9)), aR: guardR, lL: frontLeg, lR: backLeg, foot: (0, 18)),
        Key(0.1, hip: (0, -0.16, 0.1), pel: (8, -36, 0), spine: (12, -30, 0), head: (-10, 54, 0),
            aL: L((-0.05, 0.08, 1), (-0.02, 0.1, 1)), aR: L((0.5, -0.8, -0.4), (0.1, 0.1, 0.95)),
            lL: L((0.16, -0.72, 0.68), (0.04, -1, -0.15)), lR: L((0.24, -0.9, -0.3), (0.12, -0.85, -0.6)), foot: (0, 32)),
        Key(0.22, hip: (0, -0.16, 0.08), pel: (8, -36, 0), spine: (12, -30, 0), head: (-10, 54, 0),
            aL: L((-0.05, 0.08, 1), (-0.02, 0.1, 1)), aR: L((0.35, -0.6, 0.6), (-0.6, 0.25, 0.8)),
            lL: L((0.16, -0.72, 0.68), (0.04, -1, -0.15)), lR: L((0.24, -0.9, -0.3), (0.12, -0.85, -0.6)), foot: (0, 32)),
        Key(0.34, hip: (0, -0.24, -0.12), pel: (-6, 34, 0), spine: (-4, 34, 0), head: (-4, -52, 0),
            aL: L((0.6, -0.45, -0.65), (0.1, -0.1, 0.95)), aR: L((0.6, -0.55, -0.55), (0.1, -0.2, 0.95)),
            lL: L((0.16, -0.75, 0.65), (0.04, -0.98, 0.1)), lR: L((0.26, -0.75, 0.3), (0.12, -0.7, -0.75)), foot: (-6, 20)),
        guardKey(0.58),
    ])
    static let dodgeBack = Clip([
        Key(0, hip: (0, -0.28, 0), pel: (10, 0, 0), spine: (-6, 0, 0), head: (-10, 0, 0), aL: highArm, aR: highArm,
            lL: L((0.15, -0.6, 0.75), (0.05, -0.9, -0.5)), lR: L((0.15, -0.6, 0.75), (0.05, -0.9, -0.5))),
        Key(0.12, hip: (0, 0.0, 0), spin: (-95, 0, 0), spine: (-34, 0, 0), head: (-26, 0, 0), aL: highArm, aR: highArm,
            lL: L((0.08, -1, 0.1), (0.02, -1, -0.1)), lR: L((0.08, -0.8, 0.5), (0.02, -0.9, -0.3)),
            foot: (55, 55), flat: false, plant: 0),
        Key(0.24, hip: (0, 0.1, 0), spin: (-195, 0, 0), spine: (-24, 0, 0), head: (-20, 0, 0), aL: highArm, aR: highArm,
            lL: L((0.3, -0.8, 0.45), (0.2, -0.9, 0.1)), lR: L((0.3, -0.8, -0.35), (0.2, -0.8, -0.5)),
            foot: (55, 55), flat: false, plant: 0),
        Key(0.38, hip: (0, -0.14, 0), spin: (-325, 0, 0), pel: (10, 0, 0), spine: (20, 0, 0), aL: openArm, aR: openArm,
            lL: L((0.15, -0.5, 0.85), (0.05, -0.95, -0.35)), lR: L((0.15, -0.7, 0.65), (0.05, -0.9, -0.5)),
            foot: (10, 10), flat: false, plant: 0),
        { var k = guardKey(0.52); k.pose.spin.x = -2 * .pi; k.pose.shift.y = -0.18; return k }(),
    ])
    /// One-handed cartwheel to the character's left.
    static let dodgeLeft = Clip([
        Key(0, hip: (0, -0.22, 0), pel: (8, 0, -14), spine: (10, 0, -14), head: (-8, 0, 0),
            aL: L((0.9, -0.2, 0.2), (0.7, -0.6, 0.2)), aR: openArm,
            lL: L((0.35, -0.75, 0.4), (0.15, -0.95, -0.3)), lR: L((0.4, -0.9, 0.1), (0.3, -0.9, -0.3)), foot: (0, 14)),
        Key(0.13, hip: (0, -0.08, 0), spin: (0, 0, -105), spine: (4, 0, -8), aL: L((0.4, 0.9, 0.1), (0.15, 1, 0.05)),
            aR: openArm, lL: L((0.6, -0.8, 0.1), (0.4, -0.85, -0.3)), lR: L((0.6, -0.8, 0.05), (0.55, -0.8, -0.1)),
            foot: (50, 50), flat: false, plant: 0),
        Key(0.26, hip: (0, 0.02, 0), spin: (0, 0, -215), spine: (6, 0, -6), aL: highArm, aR: openArm,
            lL: L((0.65, -0.7, 0.1), (0.5, -0.8, -0.2)), lR: L((0.5, -0.8, 0.3), (0.2, -0.75, -0.6)),
            foot: (50, 50), flat: false, plant: 0),
        Key(0.38, hip: (0, -0.18, 0), spin: (0, 0, -338), pel: (12, 0, 0), spine: (16, 0, 0), aL: openArm, aR: guardR,
            lL: L((0.3, -0.7, 0.6), (0.1, -0.95, -0.35)), lR: L((0.3, -0.75, 0.4), (0.1, -0.85, -0.55)),
            foot: (10, 10), flat: false, plant: 0.4),
        { var k = guardKey(0.52); k.pose.spin.z = -2 * .pi; k.pose.shift.y = -0.16; return k }(),
    ])
    static let dodgeRight = dodgeLeft.mirrored
    /// Leap onto the target, wind the line around it, heel-drop.
    static let finisherA = Clip([
        Key(0, hip: (0, -0.34, 0), pel: (26, 0, 0), spine: (20, 0, 0), head: (-28, 0, 0),
            aL: L((0.35, -0.6, -0.75), (0.2, -0.7, -0.4)), aR: L((0.35, -0.6, -0.75), (0.2, -0.7, -0.4)),
            lL: L((0.18, -0.45, 0.88), (0.05, -0.9, -0.5)), lR: L((0.18, -0.65, 0.7), (0.05, -0.75, -0.7)), foot: (0, 14)),
        Key(0.2, hip: (0, 0.9, 0), spin: (60, 200, 0), spine: (-8, 0, 0), aL: highArm, aR: hugArm, lL: longLeg, lR: longLeg,
            foot: (55, 55), flat: false, plant: 0),
        Key(0.45, hip: (0, 1.5, 0), spin: (175, 520, 0), spine: (-6, 0, 0), aL: highArm, aR: highArm, lL: longLeg,
            lR: L((0.1, -0.7, 0.6), (0, -0.5, -0.85)), foot: (55, 55), flat: false, plant: 0),
        Key(0.68, hip: (0, 1.4, 0), spin: (290, 700, 0), spine: (20, 0, 0), aL: openArm, aR: openArm, lL: bentLeg,
            lR: L((0.03, 0.75, 0.7), (0, 0.9, 0.5)), foot: (40, 20), flat: false, plant: 0),
        Key(0.86, hip: (0, 0.5, 0), spin: (376, 720, 0), pel: (6, 0, 0), spine: (28, 0, 0), aL: openArm, aR: openArm, lL: tuckLeg,
            lR: L((0.03, -0.4, 0.9), (0, -0.45, 0.88)), foot: (30, 15), flat: false, plant: 0),
        Key(1.0, hip: (0, -0.5, 0), spin: (362, 720, 0), pel: (28, 12, 0), spine: (28, 10, 0), head: (-34, -8, 0),
            aL: L((0.2, -0.95, 0.4), (0.05, -1, 0.15)), aR: L((0.8, 0.35, -0.6), (0.6, 0.7, -0.5)),
            lL: L((0.3, 0.05, 0.95), (0.05, -0.95, -0.4)), lR: L((0.72, -0.62, -0.1), (0.35, -0.55, -0.8)), foot: (0, 40), plant: 0.8),
        Key(1.2, hip: (0, -0.5, 0), spin: (360, 720, 0), pel: (28, 12, 0), spine: (28, 10, 0), head: (-38, -8, 0),
            aL: L((0.2, -0.95, 0.4), (0.05, -1, 0.15)), aR: L((0.85, 0.2, -0.5), (0.65, 0.55, -0.55)),
            lL: L((0.3, 0.05, 0.95), (0.05, -0.95, -0.4)), lR: L((0.72, -0.62, -0.1), (0.35, -0.55, -0.8)), foot: (0, 40)),
        { var k = guardKey(1.5); k.pose.spin = Vec3(2 * .pi, 4 * .pi, 0); return k }(),
    ])
    /// Three-hit whirl: hook, back-kick, rising knee.
    static let finisherB = Clip([
        hook.keys[0],
        { var k = hook.keys[1]; k.t = 0.16; return k }(),
        Key(0.3, hip: (0, -0.12, 0.1), spin: (0, -140, 0), pel: (6, -20, 0), spine: (14, -20, 0), aL: hugArm, aR: hugArm,
            lL: L((0.1, -0.95, 0.2), (0.05, -0.95, -0.3)), lR: L((0.15, -0.6, 0.75), (0, -0.7, -0.75)),
            foot: (0, 30), flat: false, plant: 1),
        Key(0.44, hip: (0, -0.04, 0.1), spin: (0, -180, 0), pel: (46, 0, 0), spine: (10, 0, 0), head: (-20, 40, 0),
            aL: L((0.4, -0.6, 0.7), (0, 0.2, 0.95)), aR: L((0.4, -0.6, 0.7), (0, 0.2, 0.95)),
            lL: L((0.05, -0.75, 0.66), (0.02, -0.8, 0.6)), lR: L((0.05, -0.75, -0.72), (0.02, -0.72, -0.76)),
            foot: (0, -20), flat: false, plant: 1),
        Key(0.62, hip: (0, -0.3, 0.06), spin: (0, -340, 0), pel: (24, 0, 0), spine: (22, 0, 0), head: (-26, 0, 0),
            aL: L((0.35, -0.6, -0.75), (0.2, -0.7, -0.4)), aR: L((0.35, -0.6, -0.75), (0.2, -0.7, -0.4)),
            lL: L((0.18, -0.5, 0.85), (0.05, -0.9, -0.5)), lR: L((0.2, -0.8, 0.3), (0.05, -0.75, -0.7)), foot: (0, 14)),
        Key(0.78, hip: (0, 0.4, 0.2), spin: (-14, -360, 0), spine: (-10, 0, 0), head: (0, 0, 0),
            aL: L((0.6, 0.5, 0.5), (0.3, 0.9, 0.3)), aR: L((0.6, -0.7, -0.3), (0.3, -0.7, 0.5)),
            lL: L((0.05, -1, -0.15), (0.02, -0.95, -0.35)), lR: L((0.05, 0.25, 0.98), (0, -0.75, -0.65)),
            foot: (55, 40), flat: false, plant: 0),
        Key(0.95, hip: (0, 0.45, 0.2), spin: (-10, -360, 0), spine: (-8, 0, 0),
            aL: openArm, aR: openArm, lL: longLeg, lR: L((0.05, 0.0, 1), (0, -0.8, -0.6)), foot: (55, 40), flat: false, plant: 0),
        Key(1.15, hip: (0, -0.3, 0.1), spin: (0, -360, 0), pel: (22, 0, 0), spine: (20, 0, 0), head: (-26, 0, 0),
            aL: L((0.7, -0.5, 0.2), (0.3, -0.3, 0.8)), aR: L((0.7, -0.5, -0.3), (0.4, -0.5, 0.5)),
            lL: L((0.2, -0.5, 0.85), (0.05, -0.92, -0.45)), lR: L((0.2, -0.75, 0.5), (0.05, -0.75, -0.7)), foot: (0, 14)),
        { var k = guardKey(1.4); k.pose.spin.y = -2 * .pi; return k }(),
    ])
    static let heal = Clip([
        guardKey(0),
        Key(0.2, hip: (0, -0.1, 0), pel: (6, -10, 0), spine: (20, 0, 0), head: (14, 0, 0),
            aL: L((0.15, -0.8, 0.5), (-0.75, 0.35, 0.6)), aR: L((0.2, -0.7, 0.6), (-0.7, 0.45, 0.5)), lL: frontLeg, lR: backLeg, foot: (0, 18)),
        Key(0.45, hip: (0, -0.04, 0), pel: (-4, -10, 0), spine: (-14, 0, 0), head: (-12, 0, 0),
            aL: L((0.75, -0.6, -0.1), (0.5, -0.4, 0.75)), aR: L((0.75, -0.6, -0.1), (0.5, -0.4, 0.75)), lL: frontLeg, lR: backLeg, foot: (0, 18)),
        guardKey(0.7),
    ])

    // MARK: Damage (shared by hero and enemies)

    static let hitHigh = Clip([
        Key(0, hip: (0, -0.08, 0), pel: (4, -20, 0), spine: (8, 6, 0), aL: guardL, aR: guardR, lL: frontLeg, lR: backLeg, foot: (0, 18)),
        Key(0.07, hip: (0, -0.1, -0.12), pel: (-12, 10, 6), spine: (-24, 36, 10), head: (-24, 40, 12),
            aL: L((0.8, -0.3, 0.4), (0.4, 0.1, 0.85)), aR: L((0.7, -0.5, -0.5), (0.6, -0.4, 0.4)),
            lL: L((0.16, -0.95, 0.4), (0.06, -1, 0.15)), lR: L((0.26, -0.95, -0.35), (0.12, -0.95, -0.4)), foot: (-8, 16)),
        Key(0.22, hip: (0, -0.16, -0.14), pel: (4, 6, 4), spine: (6, 26, 6), head: (6, 22, 6),
            aL: L((0.6, -0.6, 0.4), (0.2, -0.2, 0.9)), aR: L((0.6, -0.7, -0.3), (0.4, -0.5, 0.6)),
            lL: L((0.16, -0.85, 0.5), (0.06, -1, -0.1)), lR: L((0.26, -0.9, -0.1), (0.12, -0.8, -0.65)), foot: (0, 20)),
        guardKey(0.44),
    ])
    static let hitHighR = hitHigh.mirrored
    static let hitGut = Clip([
        Key(0, hip: (0, -0.08, 0), pel: (4, -20, 0), spine: (8, 6, 0), aL: guardL, aR: guardR, lL: frontLeg, lR: backLeg, foot: (0, 18)),
        Key(0.07, hip: (0, -0.14, -0.2), pel: (22, -8, 0), spine: (44, 0, 0), head: (18, 0, 0),
            aL: L((0.35, -0.5, 0.85), (0.1, -0.5, 0.9)), aR: L((0.35, -0.5, 0.85), (0.1, -0.5, 0.9)),
            lL: L((0.16, -0.8, 0.65), (0.06, -1, 0.05)), lR: L((0.22, -0.95, 0.1), (0.1, -0.95, -0.4)), foot: (0, 20)),
        Key(0.26, hip: (0, -0.2, -0.2), pel: (20, -10, 0), spine: (34, 4, 0), head: (0, 0, 0),
            aL: L((0.2, -0.85, 0.5), (-0.7, -0.1, 0.6)), aR: L((0.25, -0.85, 0.45), (-0.7, -0.2, 0.6)),
            lL: L((0.18, -0.75, 0.68), (0.06, -1, -0.15)), lR: L((0.24, -0.9, 0.2), (0.1, -0.8, -0.65)), foot: (0, 20)),
        guardKey(0.52),
    ])
    /// Loose tumble used while launched or thrown.
    static let tumble = Clip(loop: true, [
        Key(0, spin: (0, 0, 0), spine: (-14, 0, 6), head: (-18, 10, 0), aL: L((0.8, 0.5, 0.2), (0.6, 0.7, 0.4)),
            aR: L((0.7, 0.2, 0.7), (0.3, 0.5, 0.8)), lL: L((0.2, -0.8, 0.5), (0.05, -0.8, -0.5)),
            lR: L((0.25, -0.9, -0.2), (0.1, -0.5, -0.8)), foot: (35, 35), flat: false, plant: 0),
        Key(0.45, spin: (-180, 30, 0), spine: (14, 0, -6), head: (14, -10, 0), aL: L((0.7, 0.1, 0.7), (0.4, 0.3, 0.85)),
            aR: L((0.85, 0.5, 0.0), (0.7, 0.7, 0.2)), lL: L((0.2, -0.6, 0.75), (0.05, -0.6, -0.75)),
            lR: L((0.25, -0.75, 0.45), (0.1, -0.9, -0.4)), foot: (35, 35), flat: false, plant: 0),
        Key(0.9, spin: (-360, 0, 0), spine: (-14, 0, 6), head: (-18, 10, 0), aL: L((0.8, 0.5, 0.2), (0.6, 0.7, 0.4)),
            aR: L((0.7, 0.2, 0.7), (0.3, 0.5, 0.8)), lL: L((0.2, -0.8, 0.5), (0.05, -0.8, -0.5)),
            lR: L((0.25, -0.9, -0.2), (0.1, -0.5, -0.8)), foot: (35, 35), flat: false, plant: 0),
    ])
    /// Popped straight up: folded over the blow, limbs trailing. Used for juggles.
    static let juggled = Clip(loop: true, [
        Key(0, spin: (-50, 0, 0), spine: (10, 0, 8), head: (-20, 10, 0), aL: L((0.6, -0.1, 0.85), (0.3, -0.5, 0.85)),
            aR: L((0.7, 0.1, 0.7), (0.4, -0.4, 0.85)), lL: L((0.2, -0.75, 0.55), (0.05, -0.9, -0.3)),
            lR: L((0.25, -0.9, 0.2), (0.1, -0.7, -0.7)), foot: (35, 35), flat: false, plant: 0),
        Key(0.5, spin: (-62, 0, 6), spine: (16, 0, 2), head: (-10, -8, 0), aL: L((0.7, 0.1, 0.75), (0.4, -0.3, 0.85)),
            aR: L((0.6, -0.1, 0.8), (0.3, -0.5, 0.85)), lL: L((0.2, -0.85, 0.35), (0.05, -0.8, -0.6)),
            lR: L((0.25, -0.75, 0.45), (0.1, -0.85, -0.5)), foot: (35, 35), flat: false, plant: 0),
        Key(1, spin: (-50, 0, 0), spine: (10, 0, 8), head: (-20, 10, 0), aL: L((0.6, -0.1, 0.85), (0.3, -0.5, 0.85)),
            aR: L((0.7, 0.1, 0.7), (0.4, -0.4, 0.85)), lL: L((0.2, -0.75, 0.55), (0.05, -0.9, -0.3)),
            lR: L((0.25, -0.9, 0.2), (0.1, -0.7, -0.7)), foot: (35, 35), flat: false, plant: 0),
    ])
    /// Flat on the back, then up. The first 0.3 s is the slap onto the floor.
    static let floored = Clip([
        Key(0, hip: (0, -0.68, 0), spin: (-80, 0, 0), spine: (14, 0, 0), head: (14, 0, 0), aL: openArm, aR: openArm,
            lL: L((0.2, -0.75, 0.65), (0.05, -0.9, -0.3)), lR: L((0.25, -0.9, 0.35), (0.1, -0.95, -0.1)),
            foot: (30, 30), flat: false, plant: 0),
        Key(0.14, hip: (0, -0.84, 0), spin: (-90, 0, 0), spine: (-4, 0, 0), head: (-6, 14, 0),
            aL: L((0.95, 0.2, -0.12), (0.8, 0.6, 0)), aR: L((0.9, -0.4, -0.12), (0.8, -0.6, 0)),
            lL: L((0.2, -0.85, 0.4), (0.1, -0.9, -0.38)), lR: L((0.25, -1, 0.02), (0.15, -1, 0)),
            foot: (30, 40), flat: false, plant: 0),
        Key(0.8, hip: (0, -0.85, 0), spin: (-90, 0, 0), spine: (-2, 0, 0), head: (-4, -16, 0),
            aL: L((0.95, 0.15, -0.12), (0.8, 0.6, 0)), aR: L((0.9, -0.45, -0.12), (0.8, -0.6, 0)),
            lL: L((0.2, -0.85, 0.42), (0.1, -0.9, -0.4)), lR: L((0.25, -1, 0.02), (0.15, -1, 0)),
            foot: (30, 40), flat: false, plant: 0),
        Key(1.1, hip: (0, -0.66, 0), spin: (-40, -20, 0), spine: (30, 0, 14), head: (10, 0, 0),
            aL: L((0.6, -0.4, 0.4), (0.3, -0.2, 0.9)), aR: L((0.6, -0.75, -0.45), (0.3, -0.95, -0.1)),
            lL: L((0.25, -0.1, 0.95), (0.05, -0.85, -0.5)), lR: L((0.35, -0.5, 0.75), (0.1, -0.7, 0.2)),
            foot: (10, 20), flat: false, plant: 0),
        Key(1.4, hip: (0, -0.42, 0), pel: (30, 0, 0), spine: (26, 0, 0), head: (-26, 0, 0),
            aL: L((0.3, -0.85, 0.4), (0.05, -0.85, 0.5)), aR: L((0.4, -0.85, 0.2), (0.1, -0.85, 0.45)),
            lL: L((0.2, -0.3, 0.95), (0.05, -0.95, -0.35)), lR: L((0.26, -0.85, 0.1), (0.1, -0.45, -0.9)), foot: (0, 40)),
        guardKey(1.7),
    ])
    static let stunned = Clip(loop: true, [
        Key(0, hip: (0.03, -0.14, 0), pel: (16, 10, 4), spine: (22, 6, 6), head: (24, 0, 8),
            aL: L((0.35, -0.95, 0.2), (0.15, -0.9, 0.4)), aR: L((0.35, -0.95, 0.25), (0.15, -0.9, 0.4)),
            lL: L((0.2, -0.85, 0.5), (0.08, -0.95, -0.35)), lR: L((0.24, -0.95, 0.1), (0.1, -0.85, -0.55)), foot: (0, 10)),
        Key(0.45, hip: (-0.04, -0.17, 0), pel: (14, -10, -4), spine: (26, -8, -6), head: (20, 0, -10),
            aL: L((0.4, -0.95, 0.1), (0.2, -0.95, 0.3)), aR: L((0.35, -0.95, 0.35), (0.12, -0.85, 0.5)),
            lL: L((0.2, -0.82, 0.55), (0.08, -0.95, -0.4)), lR: L((0.24, -0.93, 0.15), (0.1, -0.82, -0.6)), foot: (0, 10)),
        Key(0.9, hip: (0.03, -0.14, 0), pel: (16, 10, 4), spine: (22, 6, 6), head: (24, 0, 8),
            aL: L((0.35, -0.95, 0.2), (0.15, -0.9, 0.4)), aR: L((0.35, -0.95, 0.25), (0.15, -0.9, 0.4)),
            lL: L((0.2, -0.85, 0.5), (0.08, -0.95, -0.35)), lR: L((0.24, -0.95, 0.1), (0.1, -0.85, -0.55)), foot: (0, 10)),
    ])

    // MARK: Enemy attacks. Long readable wind-ups; impact times live in EnemyKind.

    static let haymaker = Clip([
        guardKey(0),
        Key(0.3, hip: (0, -0.12, -0.12), pel: (-4, -50, 0), spine: (0, -44, -6), head: (-4, 82, 0),
            aL: L((0.4, -0.3, 0.8), (0, 0.4, 0.9)), aR: L((0.85, 0.25, -0.6), (0.2, 0.85, -0.3)),
            lL: L((0.16, -0.95, 0.35), (0.06, -1, 0.05)), lR: L((0.28, -0.8, -0.05), (0.12, -0.75, -0.7)), foot: (0, 10)),
        Key(0.62, hip: (0, -0.16, -0.16), pel: (-4, -56, 0), spine: (-2, -52, -8), head: (-4, 90, 0),
            aL: L((0.4, -0.3, 0.8), (0, 0.4, 0.9)), aR: L((0.85, 0.3, -0.7), (0.3, 0.8, -0.5)),
            lL: L((0.16, -0.95, 0.35), (0.06, -1, 0.05)), lR: L((0.28, -0.75, 0), (0.12, -0.7, -0.75)), foot: (0, 10)),
        Key(0.76, hip: (0, -0.2, 0.22), pel: (16, 34, 4), spine: (20, 44, 6), head: (-14, -60, 0),
            aL: L((0.5, -0.7, -0.6), (0.2, -0.4, 0.7)), aR: L((0.15, 0.1, 0.98), (-0.45, -0.05, 0.9)),
            lL: L((0.18, -0.68, 0.74), (0.04, -1, -0.1)), lR: L((0.2, -0.8, -0.6), (0.1, -0.8, -0.62)), foot: (0, 44)),
        Key(0.9, hip: (0, -0.24, 0.2), pel: (20, 52, 4), spine: (26, 56, 8), head: (-14, -80, 0),
            aL: L((0.5, -0.7, -0.6), (0.2, -0.4, 0.7)), aR: L((-0.35, -0.2, 0.9), (-0.95, -0.2, 0.2)),
            lL: L((0.18, -0.68, 0.74), (0.04, -1, -0.1)), lR: L((0.2, -0.8, -0.6), (0.1, -0.8, -0.62)), foot: (0, 44)),
        guardKey(1.35),
    ])
    static let overhead = Clip([
        guardKey(0),
        Key(0.45, hip: (0, -0.06, -0.12), pel: (-14, 0, 0), spine: (-26, 0, 0), head: (16, 0, 0),
            aL: L((0.3, 0.9, 0.05), (-0.3, 0.7, -0.6)), aR: L((0.3, 0.9, 0.05), (-0.3, 0.7, -0.6)),
            lL: L((0.18, -0.92, 0.42), (0.06, -1, 0.05)), lR: L((0.26, -0.9, 0), (0.12, -0.85, -0.55)), foot: (0, 10)),
        Key(0.95, hip: (0, -0.08, -0.16), pel: (-18, 0, 0), spine: (-32, 0, 0), head: (20, 0, 0),
            aL: L((0.3, 0.95, -0.05), (-0.3, 0.6, -0.75)), aR: L((0.3, 0.95, -0.05), (-0.3, 0.6, -0.75)),
            lL: L((0.18, -0.92, 0.42), (0.06, -1, 0.05)), lR: L((0.26, -0.88, 0.05), (0.12, -0.82, -0.6)), foot: (0, 10)),
        Key(1.1, hip: (0, -0.42, 0.18), pel: (44, 0, 0), spine: (52, 0, 0), head: (-30, 0, 0),
            aL: L((0.1, -0.35, 0.95), (-0.15, -0.6, 0.8)), aR: L((0.1, -0.35, 0.95), (-0.15, -0.6, 0.8)),
            lL: L((0.24, -0.4, 0.9), (0.06, -0.95, -0.35)), lR: L((0.28, -0.75, 0.2), (0.12, -0.6, -0.8)), foot: (0, 34)),
        Key(1.45, hip: (0, -0.44, 0.18), pel: (46, 0, 0), spine: (50, 0, 0), head: (-34, 0, 0),
            aL: L((0.1, -0.45, 0.9), (-0.15, -0.7, 0.7)), aR: L((0.1, -0.45, 0.9), (-0.15, -0.7, 0.7)),
            lL: L((0.24, -0.4, 0.9), (0.06, -0.95, -0.35)), lR: L((0.28, -0.75, 0.2), (0.12, -0.6, -0.8)), foot: (0, 34)),
        guardKey(2.0),
    ])
    static let aim = Clip([
        guardKey(0),
        Key(0.25, hip: (0, -0.1, 0), pel: (2, 34, 0), spine: (4, 24, 0), head: (-4, -56, 0),
            aL: L((-0.3, -0.35, 0.9), (-0.65, 0.35, 0.7)), aR: L((-0.45, -0.02, 0.9), (-0.8, 0.03, 0.62)),
            lL: L((0.22, -0.95, 0.2), (0.08, -0.95, -0.3)), lR: L((0.22, -0.95, 0.35), (0.08, -1, -0.15)), foot: (10, 0)),
        Key(1.0, hip: (0, -0.12, 0), pel: (2, 34, 0), spine: (5, 24, 0), head: (-4, -56, 0),
            aL: L((-0.3, -0.35, 0.9), (-0.65, 0.35, 0.7)), aR: L((-0.45, -0.02, 0.9), (-0.8, 0.0, 0.62)),
            lL: L((0.22, -0.95, 0.2), (0.08, -0.95, -0.3)), lR: L((0.22, -0.95, 0.35), (0.08, -1, -0.15)), foot: (10, 0)),
        Key(1.07, hip: (0, -0.12, -0.1), pel: (-8, 30, 0), spine: (-8, 16, 0), head: (0, -46, 0),
            aL: L((-0.2, -0.1, 0.95), (-0.6, 0.6, 0.6)), aR: L((-0.35, 0.3, 0.9), (-0.65, 0.5, 0.65)),
            lL: L((0.22, -0.95, 0.1), (0.08, -0.95, -0.3)), lR: L((0.22, -0.92, 0.45), (0.08, -1, 0.0)), foot: (10, -4)),
        guardKey(1.5),
    ])
}

/// Ground locomotion: which cycle to show at a given speed, and how fast to turn it over.
enum Gait {
    static func pose(speed s: Float, phase: Float) -> Pose {
        if s < 3 { return Clips.walk.sample(phase) }
        let run = Clips.run.sample(phase)
        if s < 6 { return Pose.blend(Clips.walk.sample(phase), run, smoothstep(3, 5.5, s)) }
        return s < 8.5 ? run : Pose.blend(run, Clips.sprint.sample(phase), smoothstep(8.5, 12.5, s))
    }

    /// Cycles per second that make the planted foot travel backwards exactly as fast as the body moves
    /// forwards. Measured from the clips, so re-keying a gait can never make the feet slide.
    private static let table: [Float] = (0...32).map { i in
        let s = Float(i) * 0.5
        func toe(_ phase: Float) -> Float {
            var k = Skeleton()
            let p = pose(speed: s, phase: phase)
            k.solve(p, origin: p.shift, rotation: .identity)
            return k[.toeL].z
        }
        let sweep = (toe(0.04) - toe(0.20)) / 0.16
        return min(s / max(sweep, 0.5), 3.4)
    }
    static func rate(_ s: Float) -> Float {
        let x = clamp(s * 2, 0, 31.99), i = Int(x)
        return lerp(table[i], table[i + 1], x - Float(i))
    }
}
