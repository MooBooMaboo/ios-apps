import Foundation

/// Turns gameplay state into a posed skeleton.
///
/// Each frame it picks a clip and a body frame, then layers on: inertial blending (a new motion starts at once and
/// the old one's offset and momentum decay on top, so nothing pops and inputs stay crisp), lean, head look, floor
/// contact, IK and secondary motion.
final class Animator {
    let scale: Float
    private(set) var skeleton = Skeleton()
    private(set) var matrices: [Mat4] = []
    /// Cloth streamers on the hero's harness.
    private(set) var ribbons: [[Vec3]] = []

    private var started = false
    private var token = Int.min
    private var clock: Float = 0

    // Last output and its rate of change, for inertialisation.
    private var last = Pose(), lastRoot = Quat.identity, lastOrigin = Vec3.zero
    private var spinRate = [Vec3](repeating: .zero, count: Bone.count)
    private var off = [Vec3](repeating: .zero, count: Bone.count), offRate = [Vec3](repeating: .zero, count: Bone.count)
    private var rootOff = Vec3.zero, rootOffRate = Vec3.zero, rootRate = Vec3.zero, originOff = Vec3.zero

    private var axis = worldUp             // smoothed body up
    private var lean = Vec2.zero           // x pitch, y roll
    private var lastFacing: Float = 0, lastSpeed: Float = 0
    private var glance: Float = 0, glanceUp: Float = 0
    private var plungeBlend: Float = 0
    private var armReach: Float = 0, gripArm = Bone.armL, gripPoint = Vec3.zero
    private var pullReach: Float = 0, pullPoint = Vec3.zero
    private var prevRibbons: [[Vec3]] = []

    // Loose limbs: a springy pendulum driven by the forces on the body, in body space (x left, z forward).
    private var sway = Vec2.zero, swayRate = Vec2.zero, swayAmount: Float = 0
    private var lastVel = Vec3.zero, force = Vec3.zero
    private var secondHand: Float = 0
    // Planted feet: where each one is pinned while it carries weight.
    private var pins = [Vec3](repeating: .zero, count: 2), pinned: [Float] = [0, 0], pinOff = [Vec3](repeating: .zero, count: 2)

    init(scale: Float) {
        self.scale = scale
        skeleton.scale = scale
    }

    private struct Target {
        var pose: Pose
        var up = worldUp, forward: Vec3
        var origin: Vec3
        /// Plane the feet meet, if any.
        var floor: Vec3?
        var token: Int
        /// Inertial blend rate; higher settles sooner.
        var blend: Float = 13
        var footIK = false
        /// How freely limbs trail the body's motion.
        var loose: Float = 0
        var axisRate: Float = 14
        var look: Vec3?
    }

    // MARK: Hero

    func update(player p: Player, world w: World, dt: Float) {
        clock += dt
        let fwd = p.forward
        var t = Target(pose: Pose(), forward: fwd, origin: p.feet + Vec3(0, Rig.hipHeight, 0), floor: p.feet, token: p.motion)
        let speed = length(p.vel.flat)
        var handLine: (Bone, Vec3)?

        switch p.state {
        case .ground:
            (t.pose, t.footIK) = locomotion(speed, p.gait, fight: w.inCombat, sprint: p.sprint)
            t.token = -2 // idle, walk and run share one continuous blend
        case .land(let k):
            switch k {
            case .light: t.pose = blendIntoRun(Clips.land, p, 0.05, 0.24)
            case .heavy: t.pose = Clips.heavyLand.sample(p.time); t.footIK = p.time > 0.1
            case .roll: t.pose = blendIntoRun(Clips.roll, p, 0.38, 0.5)
            case .stumble: t.pose = Clips.stumble.sample(p.time)
            }
            t.blend = 20
        case .air:
            t.floor = nil
            t.origin = p.pos
            t.token = p.motion &* 2 + (p.trick >= 0 ? 1 : 0) &+ 1_000_000
            t.loose = p.trick >= 0 ? 0.25 : 0.8 * (1 - 0.6 * plungeBlend)
            airPose(p, &t, dt)
        case .swing:
            t.floor = nil
            t.origin = p.pos
            let clip = Clips.swings[p.swingStyle]
            let pose = clip.sample(p.swingPhase)
            t.pose = p.swingHand > 0 ? pose.mirrored : pose
            let line = unit(p.anchor - p.pos, worldUp)
            // Hang along the line, but never fully give up the horizon.
            t.up = unit(unit(p.pivot - p.pos, worldUp) * 0.85 + line * 0.25 + worldUp * 0.15)
            t.forward = unit(p.vel, fwd)
            t.blend = 9
            t.axisRate = 8
            t.loose = 1
            handLine = (p.swingHand > 0 ? .armL : .armR, p.anchor)
        case .wall:
            let n = p.wallNormal, v = p.vel, s = length(v)
            t.floor = p.pos - n * Player.radius
            t.origin = t.floor! + n * Rig.hipHeight
            if s > 2 {
                let sideways = 1 - abs(unit(v).y)
                t.up = unit(n + worldUp * 1.7 * sideways)
                t.forward = unit(v)
                (t.pose, _) = locomotion(s, p.gait, fight: false, sprint: 0.4)
                t.token = -3
            } else {
                t.up = n
                t.forward = worldUp
                t.pose = Clips.perch.sample(clock)
                t.token = -4
                t.footIK = true
            }
            t.blend = 12
        case .zip:
            t.floor = nil
            t.origin = p.pos
            t.pose = Clips.zip.sample(p.time)
            let d = unit(p.zipTarget - p.pos, fwd)
            let tilt = p.time > Player.zipWindup ? -asinf(clamp(d.y, -1, 1)) * 0.75 : 0
            t.up = Quat(up: worldUp, forward: fwd).act(rx(tilt).act(worldUp))
            t.blend = 16
        case .perch:
            t.pose = Clips.perch.sample(p.time)
            t.footIK = true
            t.look = w.camera.look
            t.blend = 15
        case .attack:
            if let m = p.move {
                var time = p.time
                // The flying kick holds its shape for however long the flight takes.
                if m.clip.duration == Clips.lineStrike.duration && m.effect == .knockback && m.air { time = min(time, 0.6) }
                t.pose = m.clip.sample(time)
                if m.air { t.floor = nil; t.origin = p.pos }
                if m.effect == .launch && p.time > m.impact { t.floor = nil }
            }
            t.blend = 24
        case .dodge:
            t.pose = [Clips.dodgeBack, Clips.roll, Clips.dodgeLeft, Clips.dodgeRight][p.dodgeStyle].sample(p.time)
            t.blend = 26
        case .hit:
            t.pose = Clips.hitGut.sample(p.time)
            t.blend = 30
        case .finisher:
            t.pose = (p.finisherStyle == 0 ? Clips.finisherA : Clips.finisherB).sample(p.time)
            t.blend = 20
        case .heal:
            t.pose = Clips.heal.sample(p.time)
        case .down:
            t.pose = p.time < 0.35 ? Clips.tumble.sample(p.time) : Clips.floored.sample(min(p.time - 0.35, 1.7))
            t.token = p.motion &* 2 + (p.time < 0.35 ? 0 : 1)
            t.blend = 14
        }

        if p.state == .ground && w.inCombat {
            let k = w.pickTarget(14, fwd)
            if k >= 0 { t.look = w.enemies[k].pos - p.pos }
        } else if p.state == .ground && speed < 1 {
            t.look = w.camera.look
        }
        limbForces(p, t.loose, dt)
        let grounded = p.state == .ground
        solve(t, dt, speed: grounded ? speed : 0, facing: p.facing, bank: grounded)

        // The holding hand rides the line itself.
        if let (arm, anchor) = handLine {
            if arm != gripArm { armReach = 0 }
            gripArm = arm
            gripPoint = anchor
        }
        armReach += ((handLine == nil ? 0 : 1) - armReach) * damp(handLine == nil ? 9 : 14, dt)
        if armReach > 0.02 {
            let s = skeleton[gripArm], d = unit(gripPoint - s, worldUp)
            skeleton.reach(gripArm, s + d * 0.53, pole: skeleton.rotation(.chest).act(Vec3(gripArm == .armL ? 0.8 : -0.8, 0, -0.4)),
                           weight: smoothstep(0, 1, armReach))
        }
        // Two-handed style: the other hand closes on the same line, just below.
        let both = handLine != nil && p.swingStyle == 1
        secondHand += ((both ? 1 : 0) - secondHand) * damp(both ? 8 : 12, dt)
        if secondHand > 0.02 {
            let grip = skeleton[gripArm == .armL ? .handL : .handR], arm = gripArm == .armL ? Bone.armR : .armL
            skeleton.reach(arm, grip + unit(skeleton[gripArm] - gripPoint, -worldUp) * 0.13,
                           pole: skeleton.rotation(.chest).act(Vec3(arm == .armL ? 0.8 : -0.8, -0.3, 0.3)), weight: smoothstep(0, 1, secondHand))
        }
        plantFeet(p, dt)
        // Zips: both arms throw towards the ledge, then haul.
        let throwing = p.state == .zip && p.time < Player.zipWindup
        if throwing, let l = p.lines.first { pullPoint = l.end }
        pullReach += ((throwing ? 1 : 0) - pullReach) * damp(throwing ? 18 : 11, dt)
        if pullReach > 0.02 {
            let d = unit(pullPoint - p.pos, fwd)
            for arm in [Bone.armL, .armR] { skeleton.reach(arm, skeleton[arm] + d * 0.5, pole: Vec3(0, -1, 0), weight: smoothstep(0, 1, pullReach)) }
        }
        updateRibbons(dt, p)
        matrices = skeleton.matrices()
    }

    /// Works out how hard the body is being pulled and which way the wind blows, then lets the limbs lag behind.
    private func limbForces(_ p: Player, _ loose: Float, _ dt: Float) {
        guard dt > 1e-5 else { return }
        // Specific force: zero in free fall, along the line in a swing. Impacts are capped to a firm shake.
        let raw = ((p.vel - lastVel) / dt + worldUp * Player.gravity).limited(to: 120)
        lastVel = p.vel
        force += (raw - force) * damp(14, dt)
        let inv = lastRoot.inverse, f = inv.act(force), wind = inv.act(p.vel)
        let want = Vec2(clamp(-f.x * 0.010 - wind.x * 0.010, -0.55, 0.55), clamp(-f.z * 0.010 - wind.z * 0.007, -0.6, 0.6))
        let w: Float = 9.5, n = max(1, Int((dt * 120).rounded(.up))), h = dt / Float(n)
        for _ in 0..<n { // a little under-damped, for follow-through
            swayRate += ((want - sway) * (w * w) - swayRate * (2 * 0.5 * w)) * h
            sway += swayRate * h
        }
        swayAmount += (loose - swayAmount) * damp(8, dt)
    }

    /// Adds the lag to a pose. Joints further out trail more, the trunk counters a little.
    private func trail(_ pose: inout Pose) {
        guard swayAmount > 0.01 else { return }
        let s = Vec2(clamp(sway.x, -0.7, 0.7), clamp(sway.y, -0.75, 0.75)) * swayAmount
        // Rotation that carries a hanging limb towards (x, z).
        func swing(_ k: Float) -> Quat { Quat.exp(Vec3(-s.y * k, 0, s.x * k)) }
        pose[.spine] = swing(-0.12) * pose[.spine]
        pose[.chest] = swing(-0.14) * pose[.chest]
        pose[.head] = swing(0.12) * pose[.head]
        // The two legs never move as one.
        pose[.thighL] = swing(0.62) * pose[.thighL]
        pose[.thighR] = swing(0.5) * pose[.thighR]
        let fold = max(0, -s.y)
        pose[.shinL] = pose[.shinL] * rx(fold * 0.5)
        pose[.shinR] = pose[.shinR] * rx(fold * 0.7)
        pose[.armL] = swing(0.4) * pose[.armL]
        pose[.armR] = swing(0.4) * pose[.armR]
    }

    /// While a foot carries weight it stays where it landed; the leg does the travelling.
    private func plantFeet(_ p: Player, _ dt: Float) {
        let speed = length(p.vel.flat), run = p.state == .ground && speed > 1.2
        for (k, leg, foot, toe) in [(0, Bone.thighL, Bone.footL, Bone.toeL), (1, .thighR, .footR, .toeR)] {
            let phase = (p.gait + (k == 0 ? 0 : 0.5)).truncatingRemainder(dividingBy: 1)
            // The ball of the foot is what grips; the ankle rolls over it. Once it lifts, it is free to travel.
            let at = skeleton[toe]
            let stance = run && phase > 0.015 && phase < 0.2 && at.y - p.feet.y < 0.1
            if stance {
                if pinned[k] == 0 { pins[k] = at + pinOff[k]; pinned[k] = 1 }
                var d = pins[k] - at
                d.y = 0
                pinOff[k] = d.limited(to: 0.3)
            } else {
                pinned[k] = 0
                pinOff[k] *= expf(-13 * dt)
            }
            if length(pinOff[k]) > 0.004 {
                skeleton.reach(leg, skeleton[foot] + pinOff[k], pole: skeleton.rotation(.hips).act(Vec3(leg == .thighL ? 0.1 : -0.1, 0, 1)), weight: 1)
            }
        }
    }

    private func airPose(_ p: Player, _ t: inout Target, _ dt: Float) {
        let time = p.time
        var clip: Clip?
        switch p.launchClip {
        case .jump: clip = Clips.jump
        case .launch: clip = Clips.launch
        case .wallKick: clip = Clips.wallKick
        case .vault: clip = Clips.vault
        case .airPull: clip = Clips.airPull
        case .release: clip = Clips.release
        case .none: clip = nil
        }
        // Fast falls roll over into a head-first plunge.
        let plunging = p.trick < 0 && (clip == nil || time > clip!.duration * 0.9)
        let want = plunging ? smoothstep(-17, -30, p.vel.y) : 0
        plungeBlend += (want - plungeBlend) * damp(want > plungeBlend ? 5 : 9, dt)

        var pose = Pose.blend(Clips.fall.sample(clock), Clips.dive.sample(clock), plungeBlend)
        if p.trick >= 0 {
            pose = Clips.tricks[p.trick].clip.sample(p.trickTime)
            t.blend = 17
        } else if let c = clip, time < c.duration + 0.2 {
            pose = Pose.blend(c.sample(time), pose, smoothstep(c.duration - 0.02, c.duration + 0.2, time))
            // Clips that end on a full turn must not unwind as they fade.
            pose.spin = time < c.duration ? c.sample(time).spin : .zero
            t.blend = 20
        }
        t.pose = pose
        let v = unit(p.vel, worldUp), s = length(p.vel.flat)
        let head = acosf(clamp(v.y, -1, 1))
        let cruise = clamp(s / 60, 0, 0.4) * (p.vel.y > 0 ? 0.5 : 0.9)
        let pitch = lerp(cruise, head, plungeBlend)
        t.up = Quat(up: worldUp, forward: p.forward).act(rx(pitch).act(worldUp))
        t.forward = Quat(up: worldUp, forward: p.forward).act(rx(pitch).act(Vec3(0, 0, 1)))
        t.axisRate = 11
    }

    private func blendIntoRun(_ c: Clip, _ p: Player, _ a: Float, _ b: Float) -> Pose {
        let s = length(p.vel.flat)
        let into = smoothstep(a, b, p.time) * saturate(s / 5)
        var pose = Pose.blend(c.sample(p.time), locomotion(s, p.gait, fight: false, sprint: p.sprint).0, into)
        pose.spin = c.sample(p.time).spin
        return pose
    }

    private func locomotion(_ s: Float, _ gait: Float, fight: Bool, sprint: Float) -> (Pose, Bool) {
        let stand = fight ? Clips.fightIdle.sample(clock) : Clips.idle.sample(clock)
        if s < 0.15 { return (stand, true) }
        let moving = Gait.pose(speed: s, phase: gait)
        return (s < 1.6 ? Pose.blend(stand, moving, smoothstep(0.1, 1.6, s)) : moving, false)
    }

    // MARK: Enemies

    func update(enemy e: Enemy, playerHead: Vec3, city: City, dt: Float) {
        clock += dt * (e.kind == .bruiser ? 0.75 : 1)
        let fwd = heading(e.facing), hip = Rig.hipHeight * scale
        var t = Target(pose: Pose(), forward: fwd, origin: e.feet + Vec3(0, hip, 0), floor: e.feet, token: e.motion)
        let speed = length(e.vel.flat)
        switch e.state {
        case .idle, .move:
            (t.pose, t.footIK) = locomotion(speed / scale, e.gait, fight: true, sprint: 0)
            // Keep the guard up while circling.
            let guardUp = Clips.fightIdle.sample(clock)
            t.pose = t.pose.overlay(guardUp, bones: [.armL, .foreL, .handL, .armR, .foreR, .handR], 1 - smoothstep(4, 7, speed))
            // Backpedal: run the cycle in reverse when moving away from the facing.
            if speed > 0.5 && dot(e.vel, fwd) < -0.5 { t.pose = Pose.blend(guardUp, Clips.walk.sample(-e.gait), saturate(speed / 3)).overlay(guardUp, bones: [.armL, .foreL, .handL, .armR, .foreR, .handR, .spine, .chest], 1) }
            t.look = playerHead - e.pos
            t.token = -2
        case .attack: t.pose = e.kind.attack.sample(e.time); t.blend = 15
        case .hit(let k):
            t.pose = [Clips.hitHigh, Clips.hitHighR, Clips.hitGut][k].sample(e.time)
            t.blend = 34
        case .stunned: t.pose = Clips.stunned.sample(e.time); t.blend = 12
        case .held:
            t.pose = e.time < 0.2 ? Clips.stunned.sample(e.time) : Clips.hitGut.sample(min(0.3, (e.time - 0.2).truncatingRemainder(dividingBy: 0.3)))
        case .juggled: t.pose = Clips.juggled.sample(e.time); t.floor = nil; t.origin = e.pos; t.blend = 18
        case .thrown: t.pose = Clips.tumble.sample(e.time * (e.kind == .bruiser ? 0.7 : 1)); t.floor = nil; t.origin = e.pos; t.blend = 16
        case .floored:
            t.pose = Clips.floored.sample(e.dead ? min(e.time, 0.75) : e.time)
            t.blend = 14
        }
        solve(t, dt, speed: 0, facing: e.facing, bank: false)
        matrices = skeleton.matrices()
    }

    // MARK: Solve

    private func solve(_ t: Target, _ dt: Float, speed: Float, facing: Float, bank: Bool) {
        // Within a motion the body axis glides; across motions it snaps and the inertial blend hides it. Gliding
        // from a wall to upright would pass through the facing direction and spin the body.
        if t.token != token { axis = t.up }
        axis = unit(lerp(axis, t.up, damp(t.axisRate, dt)), t.up)

        // Lean into turns and accelerations.
        let turn = dt > 1e-5 ? clamp(wrapAngle(facing - lastFacing) / dt, -8, 8) : 0
        let accel = dt > 1e-5 ? clamp((speed - lastSpeed) / dt, -40, 40) : 0
        let want = bank ? Vec2(accel * 0.006, -turn * speed * 0.0062) : .zero
        lean += (want - lean) * damp(8, dt)
        lastFacing = facing
        lastSpeed = speed

        var frame = Quat(up: axis, forward: t.forward)
        frame = frame * rz(clamp(lean.y, -0.45, 0.45)) * rx(clamp(lean.x, -0.2, 0.25))
        var pose = t.pose
        let spin = rz(pose.spin.z) * rx(pose.spin.x) * ry(pose.spin.y)
        var root = frame * spin
        var origin = t.origin + frame.act(pose.shift * scale)

        if let l = t.look {
            let local = root.inverse.act(unit(l, t.forward))
            let y = abs(atan2f(local.x, local.z)) < 2.3 ? clamp(atan2f(local.x, local.z), -1.2, 1.2) : 0
            glance += (y - glance) * damp(7, dt)
            glanceUp += (clamp(-asinf(clamp(local.y, -1, 1)), -0.5, 0.5) - glanceUp) * damp(7, dt)
        } else {
            glance += (0 - glance) * damp(9, dt)
            glanceUp += (0 - glanceUp) * damp(9, dt)
        }
        let already = t.look == nil ? 0 : 0.35
        pose[.neck] = ry(glance * 0.35) * nlerp(pose[.neck], .identity, Float(already))
        pose[.head] = ry(glance * 0.5) * rx(glanceUp * 0.7) * nlerp(pose[.head], .identity, Float(already))

        // Inertial blending.
        if t.token != token {
            if started {
                for i in 0..<Bone.count {
                    off[i] = (last.q[i] * pose.q[i].inverse).log
                    offRate[i] = spinRate[i].limited(to: 14)
                }
                rootOff = (lastRoot * root.inverse).log
                rootOffRate = rootRate.limited(to: 7)
                originOff = (lastOrigin - origin).limited(to: 1.2)
            }
            token = t.token
        }
        // Critically damped: offset and momentum die out together. Bigger changes take a little longer.
        func settleOffset(_ x: inout Vec3, _ rate: inout Vec3) {
            let k = t.blend / (1 + 0.3 * length(x)), e = expf(-k * dt), v = rate + x * k
            x = (x + v * dt) * e
            rate = (rate - v * k * dt) * e
        }
        for i in 0..<Bone.count {
            settleOffset(&off[i], &offRate[i])
            pose.q[i] = (Quat.exp(off[i]) * pose.q[i]).normalized
        }
        trail(&pose)
        settleOffset(&rootOff, &rootOffRate)
        originOff *= expf(-t.blend * dt)
        root = (Quat.exp(rootOff) * root).normalized
        origin += originOff

        if dt > 1e-5 && started {
            for i in 0..<Bone.count { spinRate[i] = (pose.q[i] * last.q[i].inverse).log / max(dt, 1 / 240) }
            rootRate = (root * lastRoot.inverse).log / max(dt, 1 / 240)
        }
        last = pose
        lastRoot = root
        started = true

        skeleton.solve(pose, origin: origin, rotation: root)
        if let f = t.floor { settle(f, axis: t.up == worldUp ? worldUp : axis, plant: pose.plant, ik: t.footIK) }
        // Carry the uncorrected origin so a landing does not inherit the floor fix.
        lastOrigin = skeleton[.hips]
    }

    private static let soles: [(Bone, Vec3)] = [
        (.footL, Vec3(0, -0.08, -0.07)), (.toeL, Vec3(0, -0.035, 0.07)), (.footR, Vec3(0, -0.08, -0.07)), (.toeR, Vec3(0, -0.035, 0.07)),
    ]
    /// Puts the feet on the floor: never through it, and touching it when the clip says so.
    private func settle(_ floor: Vec3, axis up: Vec3, plant: Float, ik: Bool) {
        func height(_ i: Int) -> Float { dot(skeleton.point(Animator.soles[i].0, Animator.soles[i].1) - floor, up) }
        let h = (0..<4).map(height)
        let low = h.min()!
        skeleton.move(by: up * (low < 0 ? -low : -low * plant * plant * plant))
        // Rolls and floor work can also bury the trunk or the head.
        for (b, r) in [(Bone.hips, Float(0.12)), (.chest, 0.13), (.head, 0.1)] {
            let d = dot(skeleton[b] - floor, up) - r * scale
            if d < 0 { skeleton.move(by: up * -d) }
        }
        if ik {
            for (leg, i, foot) in [(Bone.thighL, 0, Bone.footL), (.thighR, 2, .footR)] {
                let g = min(height(i), height(i + 1))
                if g > 0.004 && g < 0.3 {
                    skeleton.reach(leg, skeleton[foot] - up * g, pole: skeleton.rotation(.hips).act(Vec3(leg == .thighL ? 0.25 : -0.25, 0, 1)), weight: 1)
                }
            }
        }
    }

    // MARK: Streamers

    private static let links = 11, link: Float = 0.105
    private func updateRibbons(_ dt: Float, _ p: Player) {
        let roots = [Vec3(0.075, 0.06, -0.17), Vec3(-0.075, 0.06, -0.17)].map { skeleton.point(.chest, $0) }
        let back = skeleton.rotation(.chest).act(Vec3(0, -0.4, -1))
        if ribbons.isEmpty {
            ribbons = roots.map { r in (0..<Animator.links).map { r + back * (Float($0) * Animator.link) } }
            prevRibbons = ribbons
        }
        guard dt > 1e-5 else { return }
        let air = 1 + length(p.vel) * 0.35
        for k in 0..<2 {
            for i in 1..<Animator.links {
                let cur = ribbons[k][i]
                var v = (cur - prevRibbons[k][i]) * expf(-5 * dt)
                let phase = clock * (7 + air) - Float(i) * 0.9 + Float(k) * 1.7
                let side = skeleton.rotation(.chest).act(Vec3(1, 0, 0))
                // Gravity, flutter, and a push off the wearer's back.
                var push = Vec3(0, -9, 0) + back * (i < 5 ? 9 : 2)
                push += side * (sinf(phase) * 2 * air)
                push += worldUp * (cosf(phase * 0.8) * 1.2 * air)
                v += push * (dt * dt)
                prevRibbons[k][i] = cur
                ribbons[k][i] = cur + v.limited(to: 1.5)
            }
            ribbons[k][0] = roots[k]
            for i in 1..<Animator.links {
                let d = ribbons[k][i] - ribbons[k][i - 1]
                ribbons[k][i] = ribbons[k][i - 1] + unit(d, back) * Animator.link
            }
        }
    }
}
