import Foundation

/// Third-person camera: trails the hero, swings round behind the direction of travel, opens up with speed.
struct ChaseCamera {
    var yaw: Float = 0, pitch: Float = 0.12
    var eye = Vec3.zero, look = Vec3(0, 0, 1), up = worldUp
    var fov: Float = 62 * degrees
    /// Seconds of finisher framing left.
    var cinematic: Float = 0

    private var focus = Vec3.zero, distance: Float = 5.5, pulled: Float = 1
    private var roll: Float = 0, idle: Float = 0, trauma: Float = 0, clock: Float = 0
    private var swayYaw: Float = 0
    private var pullRate: Float = 0
    private var focusVel = Vec3.zero, yawRate: Float = 0, pitchRate: Float = 0

    mutating func reset(_ p: Player) {
        yaw = p.facing
        focus = p.pos + Vec3(0, 0.55, 0)
        focusVel = .zero
        eye = p.pos - heading(yaw) * 6 + Vec3(0, 1.5, 0)
        look = heading(yaw)
    }
    mutating func kick(_ a: Float) { trauma = min(1, trauma + a) }

    /// `real` is wall time (the camera stays responsive in slow motion), `dt` is game time.
    mutating func update(_ w: World, _ input: PadInput, _ real: Float, _ dt: Float) {
        let p = w.player
        clock += real
        cinematic = max(0, cinematic - real)
        trauma = max(0, trauma - real * 1.9)

        let manual = abs(input.look.x) + abs(input.look.y) > 0.0005
        idle = manual ? 0 : idle + real
        yaw = wrapAngle(yaw - input.look.x)
        pitch = clamp(pitch + input.look.y, -0.9, 1.15)

        let flat = length(p.vel.flat), speed = length(p.vel)
        let moving = p.state == .air || p.state == .swing || p.state == .zip
        // Each frame asks for a turn rate; the camera accelerates towards it, so it never starts or stops dead.
        var wantYaw: Float = 0, wantPitch: Float = 0
        if idle > 0.7 {
            if moving && flat > 5 {
                wantYaw = wrapAngle(travelYaw(p.vel) - yaw) * 2.5 * smoothstep(0.7, 1.4, idle)
                // Look down into dives, up into climbs.
                let tilt = clamp(0.14 - p.vel.y * 0.0125, -0.3, 0.75)
                wantPitch = (tilt - pitch) * 2
            } else if p.state == .wall {
                wantYaw = wrapAngle(travelYaw(-p.wallNormal + unit(p.vel.flat, .zero) * 1.4) - yaw) * 2.3
                wantPitch = (lerp(0.05, -0.28, smoothstep(2, 8, p.vel.y)) - pitch) * 2.6
            } else if p.state == .ground && flat > 3 && !w.inCombat {
                wantYaw = wrapAngle(p.facing - yaw) * 1.4
                wantPitch = (0.14 - pitch) * 1.3
            } else if w.inCombat {
                wantPitch = (0.3 - pitch) * 1.6
            }
        }
        if manual { // the thumb always wins, at once
            yawRate = 0
            pitchRate = 0
        }
        yawRate += (wantYaw.limited(2.6) - yawRate) * damp(7, real)
        pitchRate += (wantPitch.limited(1.4) - pitchRate) * damp(7, real)
        yaw = wrapAngle(yaw + yawRate * real)
        pitch = clamp(pitch + pitchRate * real, -0.9, 1.15)

        // Frame the fight: drift the focus towards the middle of the nearby crew.
        var goal = p.pos + p.glide + Vec3(0, 0.55, 0)
        var want = lerp(4.4, 5.9, smoothstep(8, 40, speed))
        if w.inCombat && !moving {
            var c = Vec3.zero, n: Float = 0
            for e in w.enemies where !e.dead && length(e.pos - p.pos) < 12 { c += e.pos; n += 1 }
            if n > 0 { goal = lerp(goal, c / n, 0.22) }
            want = 6.6
        }
        if p.state == .perch { want = 5.4 }
        if cinematic > 0 {
            want = 3.6
            swayYaw += real * 0.75
        } else {
            swayYaw += (0 - swayYaw) * damp(4, real)
        }
        // A critically damped spring that already knows how fast the body moves: no lag at steady speed, and a
        // sudden change of pace shows as the hero drifting in frame rather than as a jolt.
        let pace = p.vel * (dt / max(real, 1e-5)), n = max(1, Int((real * 120).rounded(.up))), h = real / Float(n), w0: Float = 10
        for i in 1...n {
            let g = goal - pace * (real - h * Float(i))
            focusVel += ((g - focus) * (w0 * w0) + (pace - focusVel) * (2 * w0)) * h
            focus += focusVel * h
        }
        let off = focus - goal, far = length(off)
        if far > 1.2 { focus = goal + off / far * (1.2 + 0.9 * tanhf((far - 1.2) / 0.9)) } // soft leash
        distance += (want - distance) * damp(3, real)

        let a = yaw + swayYaw, cp = cosf(pitch), dir = Vec3(sinf(a) * cp, -sinf(pitch), cosf(a) * cp)
        let right = unit(cross(dir, worldUp), Vec3(-1, 0, 0))
        let pivot = focus + right * (w.inCombat ? 0.25 : 0.5) + Vec3(0, 0.25, 0)
        var clear: Float = 1
        if let h = w.city.raycast(pivot, -dir, distance + 0.4) { clear = max(0.16, (h.t - 0.35) / distance) }
        // Feelers either side start the move before a corner actually crosses the view.
        for (x, y) in [(Float(0.35), Float(0)), (-0.35, 0), (0.18, 0.12), (-0.18, 0.12), (0, 0.25)] {
            let d = unit(-dir + right * x + worldUp * y)
            if let h = w.city.raycast(pivot, d, distance + 0.4) {
                let near = max(0.16, (h.t - 0.35) / distance)
                clear = min(clear, lerp(1, near, 0.65 - abs(x)))
            }
        }
        // Quick in, slow out, both eased. Walls are drawn from the outside only, so the instant spent behind one
        // while the camera moves in still shows the hero.
        let rate = (clear - pulled) * (clear < pulled ? 17 : 3)
        pullRate += (rate - pullRate) * damp(clear < pulled ? 45 : 14, real)
        pulled = clamp(pulled + pullRate * real, 0.16, 1)
        eye = pivot - dir * distance * pulled
        eye.y = max(eye.y, w.city.floor(eye.x, eye.z) + 0.35)

        var bank: Float = 0
        if p.state == .swing {
            let side = cross(worldUp, heading(p.facing))
            bank = clamp(dot(unit(p.pivot - p.pos), side) * 0.3 + Float(p.swingHand) * 0.035, -0.16, 0.16)
        } else if p.state == .wall {
            bank = dot(p.wallNormal, cross(worldUp, heading(yaw))) * 0.12
        }
        roll += (bank - roll) * damp(4, real)

        let s = trauma * trauma * 0.055
        let shake = Vec3(sinf(clock * 61) + sinf(clock * 97), sinf(clock * 71 + 1) + sinf(clock * 113), sinf(clock * 83 + 2)) * s
        look = unit(dir + shake)
        let r = unit(cross(look, worldUp), right)
        up = Quat(-roll, look).act(cross(r, look))
        let wide = (62 + 19 * smoothstep(12, 46, speed) - (cinematic > 0 ? 10 : 0)) * degrees
        fov += (wide - fov) * damp(4, real)
    }

    func view() -> Mat4 { Mat4.view(eye: eye, forward: look, up: up) }
}

private extension Float {
    func limited(_ m: Float) -> Float { clamp(self, -m, m) }
}

/// `yaw(of:)`, which the camera's own `yaw` would shadow.
private func travelYaw(_ v: Vec3) -> Float { atan2f(v.x, v.z) }
