import Foundation

/// One frame of intent. `move` is camera-relative: x right, y forward.
struct PadInput {
    var move = Vec2.zero
    var look = Vec2.zero
    /// Jump on the ground, swing while held in the air.
    var swing = false, swingPressed = false
    var strike = false, dodge = false, tether = false, zip = false, trick = false, finisher = false, heal = false
    /// Held, so a strike can turn into a launcher.
    var strikeHeld = false
}

enum GameEvent {
    case step, jump, landed(Float), attach, release(perfect: Bool), zip, wallRun, splash
    case trick(String), stumble
    case swingWhoosh, hit(heavy: Bool), hurt, dodge(perfect: Bool), tether, shot, warn
    case enemyDown, finisher, wave(Int, Int), encounter(String), cleared(Int), playerDown, healed
}

struct Player {
    enum State: Equatable {
        case ground, air, swing, wall, zip, perch
        case land(LandKind), attack, dodge, hit, finisher, heal, down
    }
    enum LandKind: Equatable { case light, heavy, roll, stumble }

    static let radius: Float = 0.42, half: Float = 0.96

    var pos = Vec3(0, 40, 0)
    var vel = Vec3.zero
    var facing: Float = 0
    var state = State.air
    /// Seconds in the current state.
    var time: Float = 0
    /// Bumped whenever a new motion starts, so the animator can tell a repeat from a continuation.
    var motion = 0

    // Traversal
    var anchor = Vec3.zero          // where the line is visually fixed
    var pivot = Vec3.zero           // what the pendulum turns about
    var rope: Float = 0
    var swingHand = 1               // +1 left hand, -1 right hand
    var swingStyle = 0
    var swingPhase: Float = 0       // 0 back, 0.5 bottom, 1 front
    var tension: Float = 0          // pull of the line, m/s²
    var stretch: Float = 0          // how far past its rest length the line is
    private var reel: Float = 0     // m/s of line being wound in
    private var turnRate: Float = 0 // eased steering
    private var travel = Vec3(0, 0, 1) // eased flat heading the arc is measured along
    private var aim = Vec3(0, 0, 1) // where the catch wants to send the body
    // A push spread over a moment instead of one frame.
    /// Where the body is drawn relative to where it is. Hops over ledges move `pos` at once; this glides after it.
    private(set) var glide = Vec3.zero
    private var glideRate = Vec3.zero
    private var push = Vec3.zero, pushTime: Float = 0, pushSpan: Float = 1
    var airTime: Float = 0
    var airJumps = 0                // air pulls used since the last contact
    var reattach: Float = 0
    var wallNormal = Vec3(0, 0, 1)
    var wallMiss: Float = 0
    var wallPhaseUp: Float = 1
    var zipTarget = Vec3.zero, zipFrom = Vec3.zero, zipNormal = Vec3.zero
    var zipLaunch = false
    var launchClip: LaunchKind = .jump
    enum LaunchKind { case jump, launch, wallKick, vault, airPull, release, none }
    var trick = -1, trickTime: Float = 0, nextTrick = 0
    var coyote: Float = 0
    var sprint: Float = 0
    var gait: Float = 0             // run-cycle phase
    var tetherCooldown: Float = 0
    /// Lines drawn by quick actions: world end point and remaining life.
    var lines: [(end: Vec3, left: Bool, life: Float)] = []
    var fallPeak: Float = 0

    // Combat
    var health: Float = 100
    var focus: Float = 0.5          // 0...3 bars
    var combo = 0, comboTimer: Float = 0
    var move: Move?
    var chain = 0, chainTimer: Float = 0
    var target = -1
    var struck = false
    var queued: Queued?
    enum Queued { case strike, launcher, dodge, tether }
    var invulnerable: Float = 0
    var dodgeDir = Vec3.zero, dodgeStyle = 0
    var counterWindow: Float = 0
    var warpFrom = Vec3.zero, warpTo = Vec3.zero
    var hurtDir = Vec3.zero
    var finisherStyle = 0
    var score = 0

    var feet: Vec3 { pos - Vec3(0, Player.half, 0) }
    var forward: Vec3 { heading(facing) }
    var airborne: Bool {
        switch state {
        case .air, .swing, .zip: return true
        case .attack: return move?.air ?? false
        default: return false
        }
    }
    var speed: Float { length(vel) }

    mutating func enter(_ s: State) {
        state = s
        time = 0
        motion += 1
    }
}

/// Traversal: running, swinging, wall-running, zipping, tricks. Combat states are driven by `World`.
extension Player {
    static let gravity: Float = 26

    /// Horizontal wish direction in world space from the camera-relative stick.
    static func wish(_ m: Vec2, _ camYaw: Float) -> Vec3 {
        let f = heading(camYaw), right = Vec3(-f.z, 0, f.x)
        return (f * m.y + right * m.x).limited(to: 1)
    }

    mutating func traverse(_ dt: Float, _ input: PadInput, _ camYaw: Float, _ city: City, zipSpot: Vec3?, _ emit: (GameEvent) -> Void) {
        let wish = Player.wish(input.move, camYaw)
        reattach = max(0, reattach - dt)
        tetherCooldown = max(0, tetherCooldown - dt)

        if input.zip, let z = zipSpot, state != .zip { startZip(z, emit) }
        if state == .air || state == .swing { applyPush(dt) } else { pushTime = 0 }
        // Critically damped, so the glide neither jerks nor overshoots.
        let k: Float = 16, e = expf(-k * dt), v = glideRate + glide * k
        glide = (glide + v * dt) * e
        glideRate = (glideRate - v * k * dt) * e

        switch state {
        case .ground, .land: run(dt, input, wish, city, emit)
        case .air: fly(dt, input, wish, city, emit)
        case .swing: swing(dt, input, wish, city, emit)
        case .wall: wallRun(dt, input, wish, city, emit)
        case .zip: zipping(dt, input, city, emit)
        case .perch: perched(input, wish, emit)
        default: break
        }
        if abs(pos.x) > City.half + 60 || abs(pos.z) > City.half + 60 {
            vel -= unit(pos.flat) * 60 * dt
        }
    }

    /// Puts the feet on top of a ledge and just past its lip.
    private mutating func hop(over top: Float, _ n: Vec3, clearance: Float) {
        let was = pos
        pos.y = top + Player.half + clearance
        pos -= n * 0.3
        glide += was - pos
    }

    /// Adds `dv` to the velocity over `span` seconds with a smooth rise and fall.
    private mutating func ease(_ dv: Vec3, over span: Float) {
        push = dv
        pushSpan = span
        pushTime = span
    }
    private mutating func applyPush(_ dt: Float) {
        guard pushTime > 0 else { return }
        // Exact integral of a raised cosine, so the total does not depend on the frame rate.
        func done(_ left: Float) -> Float { let u = 1 - left / pushSpan; return u - sinf(2 * .pi * u) / (2 * .pi) }
        let next = max(0, pushTime - dt)
        vel += push * (done(next) - done(pushTime))
        pushTime = next
    }

    // MARK: Ground

    private mutating func run(_ dt: Float, _ input: PadInput, _ wish: Vec3, _ city: City, _ emit: (GameEvent) -> Void) {
        var control: Float = 1
        if case .land(let kind) = state {
            let length: Float
            switch kind {
            case .light: length = 0.24; control = 0.85
            case .heavy: length = 0.55; control = time < 0.38 ? 0 : 0.5
            case .roll: length = 0.5; control = 0.9
            case .stumble: length = 0.7; control = 0.25
            }
            if time > length || (kind == .light && time > 0.1 && length2(wish) > 0.2) { enter(.ground) }
        }
        let want = min(1, length(wish))
        sprint = want > 0.85 ? min(1, sprint + dt / 1.1) : max(0, sprint - dt * 3)
        let top = lerp(8.2, 13.5, smoothstep(0.35, 1, sprint)) * want * control
        let v = vel.flat
        if want > 0.12 && control > 0 {
            let turn = damp(lerp(13, 7, saturate(length(v) / 13)), dt)
            facing += wrapAngle(yaw(of: wish) - facing) * turn
            // Run where the body points: turns become arcs instead of slides.
            let dir = unit(lerp(unit(wish), forward, 0.65), forward)
            vel = lerp(v, dir * top, damp(9, dt)) + Vec3(0, vel.y, 0)
        } else {
            vel = v * expf(-11 * dt) + Vec3(0, vel.y, 0)
        }
        vel.y = -2
        let s = length(vel.flat)
        gait += dt * strideRate(s)

        if input.swingPressed && control > 0 {
            jump(emit)
            step(dt, city)
            return
        }
        // Run straight up walls.
        let before = vel
        let contact = step(dt, city)
        if let n = contact.wall, contact.solid >= 0 {
            let b = city.solids[contact.solid].box
            let into = -dot(before.flat, n)
            if b.hi.y - feet.y < 1.6 && into > 2 { // vault low obstacles
                hop(over: b.hi.y, n, clearance: 0.05)
                vel = before.flat * 0.95 + Vec3(0, 3.5, 0)
                launchClip = .jump
                enter(.air)
                return
            }
            if into > 5 && b.hi.y - pos.y > 2 {
                startWall(n, before.flat + Vec3(0, into * 0.6 + 3, 0), emit)
                return
            }
        }
        if contact.water { splash(city, emit); return }
        if contact.ground { coyote = 0.12 } else {
            coyote -= dt
            if coyote <= 0 {
                launchClip = .none
                vel.y = 0
                airTime = 0
                airJumps = 0
                enter(.air)
            }
        }
    }

    func strideRate(_ s: Float) -> Float { Gait.rate(s) }

    private mutating func jump(_ emit: (GameEvent) -> Void) {
        vel = vel.flat * 1.08 + Vec3(0, 11.5 + 2 * sprint, 0)
        launchClip = .jump
        airTime = 0
        airJumps = 0
        reattach = 0.22
        fallPeak = pos.y
        enter(.air)
        emit(.jump)
    }

    // MARK: Air

    private mutating func fly(_ dt: Float, _ input: PadInput, _ wish: Vec3, _ city: City, _ emit: (GameEvent) -> Void) {
        airTime += dt
        fallPeak = max(fallPeak, pos.y)
        // Rising is floatier than falling; keeps arcs readable and dives fast.
        let g = Player.gravity * lerp(1.08, 0.85, smoothstep(-6, 6, vel.y))
        // Air drag grows with the square of the speed; a dive tops out near 64 m/s.
        vel.y += (min(vel.y, 0) * min(vel.y, 0) * 0.0068 - g) * dt
        let h = vel.flat, s = length(h)
        if length2(wish) > 0.02 {
            let cap = max(s, 13)
            vel += (((h + wish * 26 * dt).limited(to: cap)) - h)
            facing += wrapAngle(yaw(of: vel.flat) - facing) * damp(5, dt)
        } else if s > 2 {
            facing += wrapAngle(yaw(of: h) - facing) * damp(5, dt)
        }

        if trick >= 0 {
            trickTime += dt
            let c = Clips.tricks[trick]
            if trickTime >= c.clip.duration {
                score += 100
                focus = min(3, focus + 0.12)
                emit(.trick(c.name))
                trick = -1
            }
        } else if input.trick && airTime > 0.1 {
            startTrick(nextTrick)
        }

        if input.tether && tetherCooldown <= 0 && airJumps < 2 {
            airPull(wish, emit)
        }
        if (input.swingPressed || (input.swing && vel.y < 3)) && reattach <= 0 && trickTime(allowsSwing: input.swingPressed) {
            if attach(wish, city) {
                emit(.attach)
                step(dt, city)
                return
            }
            reattach = 0.08
        }

        let before = vel
        let c = step(dt, city)
        if c.water { splash(city, emit); return }
        if c.ground { touchDown(-before.y, wish, emit); return }
        if let n = c.wall, c.solid >= 0 {
            let b = city.solids[c.solid].box
            if b.hi.y - feet.y < 1.3 && b.hi.y - feet.y > 0 { // clipped the lip: hop over
                hop(over: b.hi.y, n, clearance: 0.02)
                vel = before.flat * 0.8 + Vec3(0, 2.5, 0)
                trick = -1
                launchClip = .vault
                enter(.air)
            } else if b.size.x > 3 || b.size.z > 3, feet.y > floorBelow(city) + 1 {
                startWall(n, before, emit)
            }
        }
    }

    private func floorBelow(_ city: City) -> Float { city.support(below: pos, radius: 0.3) }
    private func trickTime(allowsSwing pressed: Bool) -> Bool {
        trick < 0 || pressed || trickTime > Clips.tricks[trick].clip.duration * 0.92
    }

    mutating func startTrick(_ i: Int) {
        trick = i % Clips.tricks.count
        nextTrick = i + 1
        trickTime = 0
        motion += 1
    }

    /// Fires both lines ahead and hauls forward: speed when nothing is in reach.
    private mutating func airPull(_ wish: Vec3, _ emit: (GameEvent) -> Void) {
        let dir = length2(wish) > 0.05 ? unit(wish) : forward
        let s = max(24, min(length(vel.flat) + 5, 36))
        ease(dir * s + Vec3(0, max(vel.y * 0.2, 0) + 6.5, 0) - vel, over: 0.2)
        facing += wrapAngle(yaw(of: dir) - facing) * 0.5
        airJumps += 1
        tetherCooldown = 0.45
        trick = -1
        reattach = 0.3
        launchClip = .airPull
        lines = [(pos + dir * 26 + Vec3(0, 5, 0) + cross(worldUp, dir) * 3, true, 0.22),
                 (pos + dir * 26 + Vec3(0, 5, 0) - cross(worldUp, dir) * 3, false, 0.22)]
        enter(.air)
        emit(.zip)
    }

    private mutating func touchDown(_ impact: Float, _ wish: Vec3, _ emit: (GameEvent) -> Void) {
        vel.y = 0
        airJumps = 0
        let botched = trick >= 0 && trickTime > 0.12 && trickTime < Clips.tricks[trick].clip.duration * 0.88
        trick = -1
        emit(.landed(impact))
        if botched {
            vel *= 0.4
            emit(.stumble)
            enter(.land(.stumble))
        } else if length(vel.flat) > 7 && length2(wish) > 0.05 && impact > 13 {
            enter(.land(.roll))
        } else if impact > 24 {
            vel = .zero
            enter(.land(.heavy))
        } else {
            if length(vel.flat) > 9 { vel = vel.flat.limited(to: 13) }
            enter(.land(.light))
        }
        sprint = min(1, length(vel.flat) / 13)
    }

    /// Falling in the drink snaps a line back to the quay instead of ending the run.
    private mutating func splash(_ city: City, _ emit: (GameEvent) -> Void) {
        emit(.splash)
        trick = -1
        let home = abs(pos.x) > City.half || abs(pos.z) > City.half ? unit(-pos.flat)
            : Vec3(pos.x < City.canalX(pos.z) ? -1 : 1, 0, 0)
        pos.y = City.waterY + Player.half + 0.1
        // Bobs clear at once, then the line takes over.
        vel = home * 9 + Vec3(0, 11, 0)
        ease(home * 14 + Vec3(0, 18, 0), over: 0.3)
        facing = yaw(of: home)
        lines = [(pos + home * 30 + Vec3(0, 26, 0), true, 0.35)]
        airJumps = 0
        reattach = 0.5
        launchClip = .launch
        enter(.air)
    }

    // MARK: Swinging

    /// Looks for a building face, ledge or mast to hang from, ahead and above.
    private mutating func attach(_ wish: Vec3, _ city: City) -> Bool {
        let h = vel.flat
        let dir = length2(wish) > 0.05 ? unit(unit(wish) * 1.2 + unit(h, .zero) * min(1, length(h) / 14), forward)
            : (length(h) > 2 ? unit(h) : forward)
        let side = Vec3(dir.z, 0, -dir.x) // left
        var best: (score: Float, p: Vec3)?
        for pitch in [Float(34), 46, 58, 68] {
            for turn in [Float(0), 12, 22, 34, 48, 64] {
                for s in turn == 0 ? [Float(1)] : [Float(1), -1] {
                    let a = s * turn * degrees, e = pitch * degrees
                    let d = (dir * cosf(a) + side * sinf(a)) * cosf(e) + worldUp * sinf(e)
                    guard let hit = city.raycast(pos + Vec3(0, 0.6, 0), d, 95, anchorsOnly: true), hit.t > 9 else { continue }
                    let up = hit.point.y - pos.y
                    if up < 7 { continue }
                    var q: Float = 0
                    q -= abs(hit.t - 34) / 34
                    q -= abs(pitch - 50) / 60
                    q -= turn / 70
                    q += (s > 0) == (swingHand < 0) && turn > 0 ? 0.35 : 0 // alternate hands
                    if best == nil || q > best!.score { best = (q, hit.point) }
                }
            }
        }
        guard let b = best else { return false }
        anchor = b.p
        let off = (b.p - pos).flat
        let lateral = dot(off, side)
        swingHand = abs(lateral) < 1.5 ? -swingHand : (lateral > 0 ? 1 : -1)
        // Hang from almost overhead of the travel line so side walls guide the swing without dragging into it.
        pivot = b.p - side * lateral * 0.82
        rope = distance(pivot, pos)
        swingStyle = (swingStyle + 1) % Clips.swings.count
        airJumps = 0
        trick = -1
        // The body keeps every bit of the speed it came in with; the line takes it from here.
        aim = dir
        travel = length(h) > 3 ? unit(h) : dir
        tension = 0
        stretch = 0
        reel = 0
        turnRate = 0
        swingPhase = phase(arcAngle)
        enter(.swing)
        return true
    }

    /// Angle of the line from hanging straight down, positive once past the bottom.
    private var arcAngle: Float {
        let d = pivot - pos
        return atan2f(-dot(d, travel), d.y)
    }
    private func phase(_ angle: Float) -> Float { saturate(0.5 + angle / (2 * 62 * degrees)) }

    // The line behaves like a stiff bungee on a reel with a slipping brake.
    private static let stiffness: Float = 85, lineDamping: Float = 15, brake: Float = 135

    private mutating func swing(_ dt: Float, _ input: PadInput, _ wish: Vec3, _ city: City, _ emit: (GameEvent) -> Void) {
        let h = vel.flat, s = length(h)
        if s > 1 { travel = unit(lerp(travel, h / s, damp(9, dt)), travel) }
        let angle = arcAngle
        swingPhase += (phase(angle) - swingPhase) * damp(16, dt)
        // The grip closes over a fifth of a second, so a catch loads up instead of snapping.
        let grip = smoothstep(0, 0.2, time)

        // Steering: leaning off-line curves the arc, and the pivot comes round with it.
        let steering = length2(wish) > 0.04, settle = !steering && time < 0.7
        var want: Float = 0
        if s > 1 && (steering || settle || time < 0.5) {
            let goal = steering ? unit(wish) : aim
            want = clamp(wrapAngle(yaw(of: goal) - yaw(of: h)) * 1.8, -1, 1) * 1.75 * (steering ? min(1, length(wish)) : 0.8)
        }
        turnRate += (want - turnRate) * damp(7, dt)
        let q = ry(turnRate * dt)
        vel = q.act(vel)
        pivot = pos + q.act(pivot - pos)
        if s > 1 { facing += wrapAngle(yaw(of: vel) - facing) * damp(8, dt) }

        // Gravity, and air drag that only matters at speed.
        let sp = length(vel), dir = unit(vel, travel)
        vel.y -= Player.gravity * dt
        vel -= vel * (0.55 * smoothstep(36, 58, sp) * dt)
        // Pumping: the body drives through the fall and coasts up the far side.
        let along = saturate(0.6 + dot(unit(wish, travel), travel))
        let pump = 12.5 * (1 - smoothstep(-0.1, 0.6, angle)) * (1 - smoothstep(28, 42, sp)) + 16 * (1 - smoothstep(6, 15, sp))
        vel += unit(lerp(dir, travel, 1 - smoothstep(4, 14, sp)), travel) * (pump * along * grip * dt)

        // Wind line in so the bottom of the arc clears whatever is below.
        let ahead = pos + travel * min(18, s * 0.6)
        let ground = max(city.support(below: pos, radius: 0.5), city.support(below: Vec3(ahead.x, pos.y, ahead.z), radius: 0.5))
        let safe = pivot.y - (ground + 3.4 + Player.half)
        reel += ((safe > 5 ? clamp((rope - safe) * 3.5, 0, 21) : 0) - reel) * damp(10, dt)
        rope = max(5, rope - reel * dt)

        // The pull itself.
        let d = pos - pivot, l = max(length(d), 0.01), n = d / l
        let limit = lerp(8, Player.brake, grip)
        if (l - rope) * Player.stiffness > limit { rope = l - limit / Player.stiffness } // brake slips, line pays out
        stretch = max(0, l - rope)
        let out = dot(vel, n)
        tension = stretch > 0 ? clamp(stretch * Player.stiffness + out * Player.lineDamping * min(1, stretch / 0.4), 0, limit) : 0
        vel -= n * (tension * dt)
        // What the line takes out of a falling body it gives back along the arc, so dives turn into speed.
        if out > 0 {
            let t = vel - n * dot(vel, n)
            vel += unit(t, travel) * (min(tension * out / max(length(t), 9), 48) * 0.62 * dt)
        }

        // Air cushion under the feet: legs tuck and the arc skims instead of slapping down.
        let height = pos.y - Player.half - ground
        if height < 2.6 && height > -0.5 && vel.y < 2 {
            vel.y += ((2.6 - height) * 42 - min(vel.y, 0) * 5) * dt
        }

        let done = angle > 58 * degrees || (angle > 0.35 && vel.y < 1.5) || time > 4.5 || pivot.y - pos.y < 1
        if !input.swing || done {
            letGo(angle, manual: !input.swing, emit)
            _ = step(dt, city)
            return
        }

        let before = vel
        let c = step(dt, city)
        if c.water { splash(city, emit); return }
        if c.ground {
            if city.support(below: pos, radius: 0.3) >= pos.y - Player.half - 0.2 && before.y < -12 && safe <= 5 {
                touchDown(-before.y, wish, emit)
            } else {
                vel = before.flat + Vec3(0, 3, 0) // skim: legs tuck, keep going
            }
            return
        }
        if let n = c.wall, c.solid >= 0 {
            let b = city.solids[c.solid].box
            let into = -dot(before, n)
            if b.hi.y - feet.y < 2 {
                hop(over: b.hi.y, n, clearance: 0.05)
                vel = before.flat + Vec3(0, 5, 0)
                launchClip = .vault
                enter(.air)
            } else if into > length(before) * 0.45 || into > 14 {
                startWall(n, before, emit)
            } else {
                // Glancing contact: slide along while the pivot eases off the wall.
                vel = before + n * into
                pivot += n * (14 * dt)
                pos += n * 0.02
            }
        }
    }

    private mutating func letGo(_ angle: Float, manual: Bool, _ emit: (GameEvent) -> Void) {
        let perfect = manual && angle > 22 * degrees && angle < 54 * degrees
        let fwd = unit(vel.flat, forward)
        let lift: Float = perfect ? 8.5 : (angle > 0.1 ? 4.5 : 1.5)
        // Momentum carries straight on; the kick off the line comes in over the next quarter second.
        var goal = (vel + worldUp * lift + fwd * (perfect ? 5.5 : 2)).limited(to: max(52, length(vel)))
        goal.y = min(goal.y, max(22, vel.y))
        ease(goal - vel, over: 0.26)
        tension = 0
        stretch = 0
        reattach = manual ? 0.12 : 0.34
        airTime = 0.2
        fallPeak = pos.y
        launchClip = .release
        if perfect { focus = min(3, focus + 0.05); score += 25 }
        enter(.air)
        // A flourish on the way off, unless the player is about to grab the next line.
        if angle > 0.3 && (perfect || swingStyle == 0) { startTrick(perfect ? nextTrick : 0) }
        emit(.release(perfect: perfect))
    }

    // MARK: Walls

    private mutating func startWall(_ n: Vec3, _ v: Vec3, _ emit: (GameEvent) -> Void) {
        wallNormal = n
        let into = max(0, -dot(v, n))
        var along = v + n * into
        along.y = max(along.y, 0) * 0.8 + min(along.y, 0) * 0.15 + into * 0.75
        let s = clamp(length(along), 9, 22)
        vel = unit(along, worldUp) * s
        trick = -1
        airJumps = 0
        wallMiss = 0
        enter(.wall)
        emit(.wallRun)
    }

    private mutating func wallRun(_ dt: Float, _ input: PadInput, _ wish: Vec3, _ city: City, _ emit: (GameEvent) -> Void) {
        let n = wallNormal
        let t = cross(worldUp, n)
        let push = -dot(wish, n), side = dot(wish, t)
        var want = t * side + worldUp * push
        if length(want) < 0.15 {
            // Hands off: keep momentum a moment, then cling.
            want = time < 0.6 ? unit(vel, worldUp) : .zero
        }
        let top: Float = 15.5
        let m = length(want)
        vel = lerp(vel, unit(want, .zero) * top * min(1, m), damp(m > 0.1 ? 5 : 7, dt))
        vel -= n * dot(vel, n)
        let s = length(vel)
        gait += dt * strideRate(max(s, 0)) * 1.05

        if input.swingPressed {
            vel = n * 11 + worldUp * 9.5 + vel * 0.55
            facing = yaw(of: n * 0.6 + unit(vel.flat, n) * 0.4)
            launchClip = .wallKick
            airTime = 0
            reattach = 0.3
            fallPeak = pos.y
            pos += n * 0.1
            enter(.air)
            emit(.jump)
            step(dt, city)
            return
        }
        vel -= n * 4 // stick
        let stuck = vel
        let c = step(dt, city)
        vel = stuck + n * 4
        if c.ground && vel.y < 0.5 {
            facing = yaw(of: n)
            enter(.ground)
            return
        }
        // Still something to run on?
        let probe = city.raycast(pos, -n, Player.radius + 0.7)
        if let p = probe, dot(p.normal, n) > 0.9 {
            wallMiss = 0
            pos += n * (Player.radius + 0.01 - p.t) * damp(20, dt)
            // Inside corner: carry on along the next wall.
            if let w = c.wall, dot(w, n) < 0.5 {
                if time > 0.3 && dot(stuck, w) < -7 {
                    startWall(w, stuck * 0.9, emit)
                } else { // boxed in: the only way is up
                    vel = lerp(vel, worldUp * max(9, length(vel)), damp(10, dt))
                }
            }
        } else if let w = c.wall, dot(w, n) > 0.9, c.solid >= 0, city.solids[c.solid].box.hi.y > pos.y + 0.1,
                  city.solids[c.solid].box.lo.y < pos.y {
            // Shoulder over the corner but still touching: tuck back in rather than flicker off and on.
            let b = city.solids[c.solid].box
            let was = pos
            pos = Vec3(clamp(pos.x, b.lo.x - Player.radius - 0.01, b.hi.x + Player.radius + 0.01), pos.y,
                       clamp(pos.z, b.lo.z - Player.radius - 0.01, b.hi.z + Player.radius + 0.01))
            let inward = t * dot(b.center - pos, t)
            glide += was - pos
            pos += unit(inward, .zero) * min(length(inward), 6 * dt)
            if side * dot(t, inward) < -0.1 && length(vel.flat) > 5 { // ran off the end on purpose
                vel += n * 3 + worldUp * 3
                let clear = n * 0.1 + unit(vel.flat) * 0.5
                pos += clear
                glide -= clear
                launchClip = .none
                facing = yaw(of: vel)
                airTime = 0
                reattach = 0.1
                fallPeak = pos.y
                enter(.air)
            }
        } else {
            wallMiss += dt
            let overTop = vel.y > 3
            if overTop {
                vel = -n * 7.5 + worldUp * clamp(vel.y * 0.55, 5, 8) + (vel.flat * 0.5)
                launchClip = .vault
            } else {
                vel = vel * 1.1 + n * 3 + worldUp * 4
                launchClip = .none
            }
            facing = yaw(of: overTop ? -n : vel.flat)
            airTime = 0
            reattach = overTop ? 0.35 : 0.1
            fallPeak = pos.y
            enter(.air)
        }
    }

    // MARK: Zip and perch

    /// Best rooftop edge near the middle of the view.
    static func findZip(from p: Vec3, eye: Vec3, look: Vec3, city: City) -> Vec3? {
        var best: (Float, Vec3)?
        let reach: Float = 78
        let mid = p + look.flat * reach * 0.5
        let e = Vec3(repeating: reach * 0.6)
        var candidates: [(Float, Vec3)] = []
        city.near(mid - e, mid + e) { i, b in
            guard city.solids[i].anchorable, b.hi.y > 5 else { return }
            // Closest approach of the view ray to each top edge, plus the corners.
            let y = b.hi.y
            let inset: Float = min(0.35, min(b.size.x, b.size.z) / 2)
            let x0 = b.lo.x + inset, x1 = b.hi.x - inset, z0 = b.lo.z + inset, z1 = b.hi.z - inset
            let k = clamp(distance(eye.flat, b.center.flat) - 4, 8, reach)
            let aim = eye + look * k
            for q in [Vec3(clamp(aim.x, x0, x1), y, eye.z < b.center.z ? z0 : z1),
                      Vec3(eye.x < b.center.x ? x0 : x1, y, clamp(aim.z, z0, z1))] {
                let d = q - eye, l = length(d)
                let away = distance(q, p)
                guard away > 9, away < reach else { continue }
                let c = dot(d / l, look)
                if c > 0.955 { candidates.append((c - away * 0.0002, q)) }
            }
        }
        candidates.sort { $0.0 > $1.0 }
        for (s, q) in candidates.prefix(8) {
            if !zipClear(p, q + Vec3(0, half, 0), city) { continue }
            if city.contains(q + Vec3(0, 0.6, 0)) { continue } // covered by the next stage up
            best = (s, q)
            break
        }
        return best?.1
    }

    /// Straight to the ledge with a slight hop that clears its lip.
    private static func zipPoint(_ a: Vec3, _ b: Vec3, _ s: Float) -> Vec3 {
        lerp(a, b, s) + worldUp * sinf(s * .pi) * min(2.2, distance(a, b) * 0.05)
    }
    private static func zipClear(_ a: Vec3, _ b: Vec3, _ city: City) -> Bool {
        let n = 24
        var from = a
        for i in 1...n {
            let to = zipPoint(a, b, Float(i) / Float(n)), d = to - from, l = length(d)
            if l > 1e-3 && city.raycast(from, d / l, l) != nil { return false }
            from = to
        }
        return true
    }

    private mutating func startZip(_ z: Vec3, _ emit: (GameEvent) -> Void) {
        zipTarget = z + Vec3(0, Player.half, 0)
        zipFrom = pos
        zipLaunch = false
        trick = -1
        let d = zipTarget - pos
        facing = yaw(of: d)
        lines = [(z, true, 9), (z, false, 9)]
        enter(.zip)
        emit(.zip)
    }

    static let zipWindup: Float = 0.13
    var zipDuration: Float { clamp(distance(zipFrom, zipTarget) / 44, 0.24, 1.5) }

    private mutating func zipping(_ dt: Float, _ input: PadInput, _ city: City, _ emit: (GameEvent) -> Void) {
        if input.swingPressed || (input.swing && time > 0.3 && zipLaunch) { zipLaunch = true }
        guard time > Player.zipWindup else {
            vel *= expf(-6 * dt)
            step(dt, city)
            zipFrom = pos
            return
        }
        let u = min(1, (time - Player.zipWindup) / zipDuration)
        // Accelerate off the mark.
        let next = Player.zipPoint(zipFrom, zipTarget, u * u * (1.6 - 0.6 * u)), was = pos
        pos = next
        // Brush round corners the body is too wide for.
        _ = city.resolve(&pos, radius: 0.3, half: 0.6)
        vel = ((pos - was) / max(dt, 1e-4)).limited(to: 75) // a brushed corner is not speed
        if u >= 1 {
            lines = []
            pos = zipTarget
            airJumps = 0
            let dir = unit((zipTarget - zipFrom).flat, forward)
            facing = yaw(of: dir)
            if zipLaunch {
                launchFromPerch(dir, emit)
            } else {
                vel = .zero
                emit(.landed(6))
                enter(.perch)
            }
        }
    }

    private mutating func launchFromPerch(_ dir: Vec3, _ emit: (GameEvent) -> Void) {
        vel = dir * 25 + worldUp * 14
        launchClip = .launch
        airTime = 0
        reattach = 0.4
        fallPeak = pos.y
        focus = min(3, focus + 0.04)
        enter(.air)
        emit(.release(perfect: true))
    }

    private mutating func perched(_ input: PadInput, _ wish: Vec3, _ emit: (GameEvent) -> Void) {
        vel = .zero
        if input.swingPressed || (input.swing && time < 0.12) {
            let d = length2(wish) > 0.05 ? unit(wish) : forward
            facing = yaw(of: d)
            launchFromPerch(d, emit)
        } else if length2(wish) > 0.2 && time > 0.15 {
            facing = yaw(of: wish)
            coyote = 0.12
            enter(.ground)
        }
    }

    // MARK: Integration

    @discardableResult
    mutating func step(_ dt: Float, _ city: City) -> City.Contact {
        // Sub-steps no longer than the body radius, so nothing tunnels.
        let n = max(1, Int((length(vel) * dt / 0.3).rounded(.up)))
        var out = City.Contact()
        for _ in 0..<n {
            pos += vel * (dt / Float(n))
            let c = city.resolve(&pos, radius: Player.radius, half: Player.half)
            out.ground = out.ground || c.ground
            out.water = out.water || c.water
            out.ceiling = out.ceiling || c.ceiling
            if let w = c.wall {
                out.wall = w
                out.solid = c.solid
                let i = dot(vel, w)
                if i < 0 { vel -= w * i }
            }
            if c.ground && vel.y < 0 { vel.y = 0 }
            if c.ceiling && vel.y > 0 { vel.y = 0 }
        }
        return out
    }
}

@inline(__always) func length2(_ v: Vec3) -> Float { dot(v, v) }
