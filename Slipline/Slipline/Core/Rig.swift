import Foundation

/// The humanoid skeleton shared by the hero and every enemy. Bind pose: standing, arms hanging,
/// all joints at identity.
enum Bone: Int, CaseIterable {
    case hips, spine, chest, neck, head
    case armL, foreL, handL, armR, foreR, handR
    case thighL, shinL, footL, toeL, thighR, shinR, footR, toeR

    static let count = Bone.allCases.count
    static let parent: [Int] = [-1, 0, 1, 2, 3, 2, 5, 6, 2, 8, 9, 0, 11, 12, 13, 0, 15, 16, 17]
    /// Same bone on the other side of the body.
    static let mirror: [Int] = [0, 1, 2, 3, 4, 8, 9, 10, 5, 6, 7, 15, 16, 17, 18, 11, 12, 13, 14]
}

enum Rig {
    static let hipHeight: Float = 0.96
    static let upperArm: Float = 0.29, foreArm: Float = 0.27
    static let thigh: Float = 0.45, shin: Float = 0.44
    /// Ankle height above the sole.
    static let ankle: Float = 0.08

    /// Offset of each bone from its parent in the bind pose. The hips' entry is from the ground.
    static let offset: [Vec3] = [
        Vec3(0, hipHeight, 0), Vec3(0, 0.11, 0), Vec3(0, 0.17, 0), Vec3(0, 0.24, 0), Vec3(0, 0.09, 0.01),
        Vec3(0.185, 0.17, 0), Vec3(0, -upperArm, 0), Vec3(0, -foreArm, 0),
        Vec3(-0.185, 0.17, 0), Vec3(0, -upperArm, 0), Vec3(0, -foreArm, 0),
        Vec3(0.095, 0.01, 0), Vec3(0, -thigh, 0), Vec3(0, -shin, 0), Vec3(0, -0.045, 0.13),
        Vec3(-0.095, 0.01, 0), Vec3(0, -thigh, 0), Vec3(0, -shin, 0), Vec3(0, -0.045, 0.13),
    ]
    static let bind: [Vec3] = {
        var p = offset
        for i in 1..<Bone.count { p[i] += p[Bone.parent[i]] }
        return p
    }()

    /// Orientation of a limb's root bone, plus the hinge rotation of the next one, so the segments point
    /// along `a` then `b` (both in the parent's space). Arms hinge forwards, legs backwards.
    static func limb(_ a: Vec3, _ b: Vec3, isLeg: Bool, pole: Vec3? = nil) -> (Quat, Quat) {
        let up = unit(a, Vec3(0, -1, 0)), lo = unit(b, up)
        let sign: Float = isLeg ? -1 : 1
        // A straight limb has no bend plane; fall back to the twist-free one so nothing spins.
        let arc = shortestArc(from: Vec3(0, -1, 0), to: up)
        let rest = (pole.map { unit($0 - up * dot($0, up), arc.act(Vec3(0, 0, 1))) }) ?? arc.act(Vec3(0, 0, 1))
        let bend = (lo - up * dot(lo, up)) * sign
        let w = smoothstep(0.06, 0.35, length(bend))
        let z0 = unit(rest * (1 - w) + unit(bend, rest) * w, rest)
        let z = unit(z0 - up * dot(z0, up), rest)
        let q = Quat(x: cross(-up, z), y: -up, z: z)
        let local = q.inverse.act(lo)
        return (q, rx(-atan2f(local.z, -local.y)))
    }

    static func shortestArc(from a: Vec3, to b: Vec3) -> Quat {
        let d = dot(a, b)
        if d < -0.9999 { return Quat(.pi, Vec3(1, 0, 0)) }
        let c = cross(a, b)
        return Quat(v: Vec4(c.x, c.y, c.z, 1 + d)).normalized
    }
}

/// Joint rotations plus the root channels a clip can drive.
struct Pose {
    /// Pelvis displacement in body space, metres.
    var shift = Vec3.zero
    /// Whole-body rotation about the pelvis: x pitch (forward flip positive), y yaw, z roll. Radians, unwrapped,
    /// so a clip can go through any number of full turns.
    var spin = Vec3.zero
    /// 1 = the lowest foot must touch the floor, 0 = feet may leave it.
    var plant: Float = 1
    var q = [Quat](repeating: .identity, count: Bone.count)

    subscript(b: Bone) -> Quat {
        get { q[b.rawValue] }
        set { q[b.rawValue] = newValue }
    }

    var mirrored: Pose {
        var p = self
        p.shift.x = -shift.x
        p.spin.y = -spin.y
        p.spin.z = -spin.z
        for i in 0..<Bone.count {
            let s = q[Bone.mirror[i]].v
            p.q[i] = Quat(v: Vec4(s.x, -s.y, -s.z, s.w))
        }
        return p
    }

    static func blend(_ a: Pose, _ b: Pose, _ t: Float) -> Pose {
        if t <= 0 { return a }
        if t >= 1 { return b }
        var p = a
        p.shift = lerp(a.shift, b.shift, t)
        p.spin = lerp(a.spin, b.spin, t)
        p.plant = lerp(a.plant, b.plant, t)
        for i in 0..<Bone.count { p.q[i] = nlerp(a.q[i], b.q[i], t) }
        return p
    }
    /// Takes the listed bones from `other`.
    func overlay(_ other: Pose, bones: [Bone], _ t: Float) -> Pose {
        var p = self
        for b in bones { p[b] = nlerp(self[b], other[b], t) }
        return p
    }
}

/// World-space result of posing a skeleton.
struct Skeleton {
    var pos = [Vec3](repeating: .zero, count: Bone.count)
    var rot = [Quat](repeating: .identity, count: Bone.count)
    var scale: Float = 1

    mutating func solve(_ pose: Pose, origin: Vec3, rotation: Quat) {
        rot[0] = rotation * pose.q[0]
        pos[0] = origin
        for i in 1..<Bone.count { place(i, pose.q[i]) }
    }
    private mutating func place(_ i: Int, _ q: Quat) {
        let p = Bone.parent[i]
        pos[i] = pos[p] + rot[p].act(Rig.offset[i] * scale)
        rot[i] = rot[p] * q
    }
    subscript(b: Bone) -> Vec3 { pos[b.rawValue] }
    func rotation(_ b: Bone) -> Quat { rot[b.rawValue] }
    func point(_ b: Bone, _ local: Vec3) -> Vec3 { self[b] + rotation(b).act(local * scale) }

    /// Two-bone IK. Moves the end of an arm or leg to `target`, bending towards `pole` (world direction).
    mutating func reach(_ root: Bone, _ target: Vec3, pole: Vec3, weight: Float) {
        guard weight > 0.001 else { return }
        let i = root.rawValue, isLeg = root == .thighL || root == .thighR
        let l1 = (isLeg ? Rig.thigh : Rig.upperArm) * scale, l2 = (isLeg ? Rig.shin : Rig.foreArm) * scale
        let goal = lerp(pos[i + 2], target, weight)
        let to = goal - pos[i]
        let d = clamp(length(to), abs(l1 - l2) + 0.02, (l1 + l2) * 0.999)
        let dir = unit(to, Vec3(0, -1, 0))
        let side = unit(pole - dir * dot(pole, dir), rot[i].act(Vec3(0, 0, isLeg ? 1 : -1)))
        let along = (l1 * l1 + d * d - l2 * l2) / (2 * d)
        let knee = dir * along + side * max(0, l1 * l1 - along * along).squareRoot()
        let parent = rot[Bone.parent[i]].inverse
        let (a, b) = Rig.limb(parent.act(knee), parent.act(dir * d - knee), isLeg: isLeg)
        let endRot = rot[i + 2]
        place(i, a)
        place(i + 1, b)
        // Keep the hand or foot facing the way the clip had it.
        let last = isLeg ? i + 3 : i + 2
        let toe = isLeg ? rot[i + 2].inverse * rot[i + 3] : .identity
        pos[i + 2] = pos[i + 1] + rot[i + 1].act(Rig.offset[i + 2] * scale)
        rot[i + 2] = endRot
        if isLeg { place(last, toe) }
    }

    mutating func move(by d: Vec3) { for i in 0..<Bone.count { pos[i] += d } }

    /// Bind space to world, one per bone.
    func matrices() -> [Mat4] {
        (0..<Bone.count).map { i in Mat4.trs(pos[i] - rot[i].act(Rig.bind[i] * scale), rot[i], scale) }
    }
}
