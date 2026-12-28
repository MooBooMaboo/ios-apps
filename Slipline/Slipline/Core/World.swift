import Foundation

/// The whole game state. Platform-free: feed it input and a time step, read back characters, camera and effects.
final class World {
    /// Combat is parked while traversal is being tuned: no encounters spawn and strike inputs do nothing.
    var combatEnabled = false

    let city: City
    var player = Player()
    var enemies: [Enemy] = []
    var bolts: [Bolt] = []
    var particles: [Particle] = []
    var encounter: Encounter?
    var cleared = 0
    var camera = ChaseCamera()
    var events: [GameEvent] = []

    /// Real seconds left at reduced speed.
    private(set) var slowmo: Float = 0
    private(set) var hitstop: Float = 0
    private(set) var timeScale: Float = 1
    private(set) var clock: Float = 0
    /// Best rooftop to zip to right now, for the reticle.
    private(set) var zipSpot: Vec3?
    private var zipTimer: Float = 0
    private var intermission: Float = 5
    private var strikeHold: Float = -1
    private var stepSide = false
    private var rng = RNG(99)

    let hero: Animator
    private(set) var enemyAnimators: [Animator] = []

    var inCombat: Bool { encounter?.engaged ?? false }

    init(seed: UInt64 = 7) {
        city = City(seed: seed)
        hero = Animator(scale: 1)
        // Start perched high in the core, looking down a long street.
        var spot = Vec3(38, 60, 38)
        var bestY: Float = 0
        for s in city.solids where s.roof && s.box.hi.y > bestY && s.box.hi.y < 70 && abs(s.box.center.x) < 160 && abs(s.box.center.z) < 160 {
            bestY = s.box.hi.y
            spot = Vec3(s.box.hi.x - 0.4, s.box.hi.y, s.box.center.z)
        }
        player.pos = spot + Vec3(0, Player.half, 0)
        player.facing = .pi / 2
        player.enter(.perch)
        camera.reset(player)
    }

    func spawn(_ kinds: [EnemyKind], around c: Vec3) {
        for (i, k) in kinds.enumerated() {
            let a = Float(i) / Float(kinds.count) * 2 * .pi + rng.unit()
            let d = rng.range(4, 9) + (k == .gunner ? 5 : 0)
            enemies.append(Enemy(k, at: c + heading(a) * d, orbit: rng.chance(0.5) ? 1 : -1, cooldown: rng.range(0.8, 2.6)))
            enemyAnimators.append(Animator(scale: k.scale))
        }
    }

    /// Advances by one display frame.
    func update(_ realDt: Float, _ input: PadInput) {
        let real = min(realDt, 1 / 15)
        slowmo = max(0, slowmo - real)
        let goal: Float = slowmo > 0 ? 0.28 : 1
        timeScale += (goal - timeScale) * damp(slowmo > 0 ? 30 : 7, real)
        var dt = real * timeScale
        if hitstop > 0 {
            hitstop -= real
            dt = real * 0.04
        }
        clock += dt

        zipTimer -= real
        if zipTimer <= 0 {
            zipTimer = 0.1
            zipSpot = inCombat && player.state == .ground ? nil
                : Player.findZip(from: player.pos, eye: camera.eye, look: camera.look, city: city)
        }

        let n = max(1, Int((dt * 120).rounded(.up)))
        var step = input
        for i in 0..<n {
            tick(dt / Float(n), step)
            if i == 0 { // edges fire once
                step.swingPressed = false; step.strike = false; step.dodge = false; step.tether = false
                step.zip = false; step.trick = false; step.finisher = false; step.heal = false
            }
        }
        updateParticles(dt)
        ambience(dt)
        camera.update(self, input, real, dt)

        var shown = player
        shown.pos += player.glide
        hero.update(player: shown, world: self, dt: dt)
        for i in enemies.indices { enemyAnimators[i].update(enemy: enemies[i], playerHead: player.pos + Vec3(0, 0.6, 0), city: city, dt: dt) }
    }

    private func emit(_ e: GameEvent) {
        events.append(e)
        effects(e)
    }

    private func tick(_ dt: Float, _ input: PadInput) {
        player.time += dt
        player.invulnerable = max(0, player.invulnerable - dt)
        player.counterWindow = max(0, player.counterWindow - dt)
        player.comboTimer -= dt
        player.chainTimer -= dt
        if player.comboTimer <= 0 { player.combo = 0 }
        if player.chainTimer <= 0 { player.chain = 0 }
        for i in player.lines.indices { player.lines[i].life -= dt }
        player.lines.removeAll { $0.life <= 0 }
        if !inCombat { player.health = min(100, player.health + 6 * dt) }

        if input.strike { strikeHold = 0 }
        if !input.strikeHeld { strikeHold = -1 }
        if strikeHold >= 0 { strikeHold += dt }

        combat(dt, input)
        var pass = input
        if player.state != .air && player.state != .swing { pass.tether = false }
        // Collected first: effects read `player`, which must not happen while it is being mutated.
        var raised: [GameEvent] = []
        player.traverse(dt, pass, camera.yaw, city, zipSpot: zipSpot) { raised.append($0) }
        raised.forEach(emit)
        footsteps()
        guard combatEnabled else { return }
        updateEnemies(dt)
        updateBolts(dt)
        director(dt)
    }

    private func footsteps() {
        guard player.state == .ground || player.state == .wall, player.speed > 2 else { return }
        let side = player.gait.truncatingRemainder(dividingBy: 1) >= 0.5
        if side != stepSide {
            stepSide = side
            emit(.step)
        }
    }

    // MARK: Hero combat

    /// Closest enemy, favouring the one the stick (or body) points at.
    func pickTarget(_ range: Float, _ aim: Vec3) -> Int {
        var best = -1, score = Float.infinity
        for (i, e) in enemies.enumerated() where !e.dead && e.state != .floored {
            let d = e.pos - player.pos, l = length(d)
            guard l < range, abs(d.y) < 9 else { continue }
            let s = l * (1.6 - dot(unit(d.flat, aim), aim) * 0.9)
            if s < score { score = s; best = i }
        }
        return best
    }

    private func combat(_ dt: Float, _ input: PadInput) {
        var input = input
        if !combatEnabled {
            input.strike = false
            input.tether = false
            input.finisher = false
            input.heal = false
            strikeHold = -1
        }
        let wish = Player.wish(input.move, camera.yaw)
        let aim = length2(wish) > 0.05 ? unit(wish) : player.forward
        if input.strike { player.queued = .strike }
        if input.dodge { player.queued = .dodge }
        if input.tether && player.state != .air && player.state != .swing { player.queued = .tether }
        if strikeHold > 0.2 && !player.airborne {
            strikeHold = -1
            if case .attack = player.state, player.move?.effect == .launch {} else { player.queued = .launcher }
        }

        switch player.state {
        case .ground, .land, .perch:
            if input.finisher && startFinisher(aim) { return }
            if input.heal && player.focus >= 1 && player.health < 99 && player.state == .ground {
                player.focus -= 1
                player.health = min(100, player.health + 45)
                player.vel = .zero
                player.enter(.heal)
                emit(.healed)
                return
            }
            act(aim, wish)
        case .air, .swing:
            if let q = player.queued {
                player.queued = nil
                switch q {
                case .strike, .launcher:
                    if pickTarget(19, aim) >= 0 { attack(aim) }
                case .dodge:
                    if player.state == .air { // plunge
                        player.vel = player.vel.flat * 0.8 + Vec3(0, min(player.vel.y, -34), 0)
                        player.trick = -1
                        player.launchClip = .none
                    }
                case .tether: break
                }
            }
        case .attack: attacking(dt, aim, wish)
        case .dodge: dodging(dt, aim, wish)
        case .finisher: finishing(dt)
        case .hit:
            player.vel = player.vel.flat * expf(-6 * dt) + Vec3(0, player.vel.y - Player.gravity * dt, 0)
            player.step(dt, city)
            if player.time > 0.4 { player.enter(.ground); player.queued = nil }
        case .heal:
            if player.time > 0.6 { player.enter(.ground) }
        case .down:
            player.vel = player.vel.flat * expf(-4 * dt) + Vec3(0, player.vel.y - Player.gravity * dt, 0)
            player.step(dt, city)
            if player.time > 2.4 { revive() }
        default: player.queued = nil
        }
    }

    private func act(_ aim: Vec3, _ wish: Vec3) {
        guard let q = player.queued else { return }
        player.queued = nil
        switch q {
        case .strike: attack(aim)
        case .launcher: attack(aim, launcher: true)
        case .dodge: dodge(wish)
        case .tether: throwLine(aim)
        }
    }

    private func attack(_ aim: Vec3, launcher: Bool = false) {
        let t = pickTarget(19, aim)
        player.target = t
        player.struck = false
        player.trick = -1
        player.warpFrom = player.pos
        player.warpTo = player.pos + aim * 0.8
        var m: Move
        if player.chainTimer <= 0 { player.chain = 0 }
        if t >= 0 {
            let e = enemies[t]
            let d = e.pos - player.pos, l = length(d)
            let flying = e.airborne && e.pos.y - e.half > city.support(below: e.pos) + 0.8
            if l > 6.5 || (player.airborne && !flying) {
                let travel = clamp(l / 36, 0.1, 0.55)
                m = Move.lineStrike(travel: travel)
                player.lines = [(e.pos + Vec3(0, 0.4, 0), true, 0.16 + travel), (e.pos + Vec3(0, 0.4, 0), false, 0.16 + travel)]
                emit(.zip)
            } else if player.counterWindow > 0 && !flying {
                m = Move.counter
                player.counterWindow = 0
            } else if launcher && !flying {
                m = Move.launcher
            } else if flying {
                m = Move.aerial[player.chain % 4]
                player.chain += 1
            } else {
                m = Move.ground[player.chain % 4]
                player.chain += 1
            }
            let flat = unit(d.flat, aim)
            player.facing = yaw(of: flat)
            player.warpTo = e.pos - flat * (m.gap + (e.kind.scale - 1) * 0.6)
            if !m.air { player.warpTo.y = player.pos.y } else { player.warpTo.y = max(e.pos.y - 0.1, player.warpTo.y - 0.3) }
        } else {
            player.facing = yaw(of: aim)
            m = launcher ? Move.launcher : Move.ground[player.chain % 4]
            player.chain += 1
        }
        player.chainTimer = 0.95
        player.move = m
        player.vel = .zero
        player.enter(.attack)
    }

    private func throwLine(_ aim: Vec3) {
        guard player.tetherCooldown <= 0 else { return }
        let t = pickTarget(24, aim)
        player.target = t
        player.struck = false
        player.warpFrom = player.pos
        player.warpTo = player.pos
        if t >= 0 { player.facing = yaw(of: enemies[t].pos - player.pos) } else { player.facing = yaw(of: aim) }
        player.move = Move.lineThrow
        player.vel = .zero
        player.tetherCooldown = 0.7
        player.enter(.attack)
        emit(.tether)
    }

    private func attacking(_ dt: Float, _ aim: Vec3, _ wish: Vec3) {
        guard let m = player.move else { player.enter(.ground); return }
        let t = player.time
        let live = player.target >= 0 && player.target < enemies.count && !enemies[player.target].dead

        if m.effect == .pull {
            if t > 0.1 && player.lines.isEmpty && t < 0.3 {
                let end = live ? enemies[player.target].pos + Vec3(0, 0.25, 0) : player.pos + player.forward * 18 + Vec3(0, 0.4, 0)
                player.lines = [(end, true, 0.32)]
            }
            if live, !player.lines.isEmpty { player.lines[0].end = enemies[player.target].pos + Vec3(0, 0.25, 0) }
        }

        // Motion-warp onto the target so the pose connects, whatever the distance.
        if t < m.impact {
            let u = smoothstep(0, m.impact * 0.92, t)
            var goal = player.warpTo
            if live && m.effect != .pull {
                let e = enemies[player.target]
                let flat = unit((e.pos - player.warpFrom).flat, player.forward)
                goal = e.pos - flat * (m.gap + (e.kind.scale - 1) * 0.6)
                goal.y = m.air ? max(e.pos.y - 0.1, goal.y) : player.pos.y
            }
            let want = lerp(player.warpFrom, goal, u)
            let v = (want - player.pos) / max(dt, 1e-4)
            player.vel = v.limited(to: 60)
            if !m.air { player.vel.y = -2 }
            player.step(dt, city)
            player.vel = .zero
        } else {
            if !player.struck {
                player.struck = true
                connect(m, live)
            }
            if m.effect == .launch && live && enemies[player.target].airborne {
                // Ride up with the target.
                player.vel = Vec3(0, max(0, 11 - (t - m.impact) * 24), 0)
            } else if m.air {
                player.vel = lerp(player.vel, Vec3(0, m.effect == .slam ? -20 : -1.5, 0), damp(8, dt))
            } else {
                player.vel = Vec3(0, -2, 0)
            }
            let c = player.step(dt, city)
            if c.ground && m.air && t > m.cancel {
                player.enter(.land(m.effect == .slam ? .heavy : .light))
                return
            }
        }

        if t > m.cancel && player.queued != nil {
            // Dodge always wins; the rest continue the string.
            if player.queued == .dodge && player.pos.y - Player.half > city.support(below: player.pos, radius: 0.3) + 0.4 {
                player.queued = nil
            } else {
                act(aim, wish)
                return
            }
        }
        // A dodge may also break out early, before the hit lands.
        if player.queued == .dodge && !m.air && t < m.impact * 0.7 { act(aim, wish); return }
        if t > m.cancel + 0.04 && length2(wish) > 0.3 && !m.air && m.effect != .launch { player.enter(.ground); return }
        if t > max(m.clip.duration, m.cancel + 0.12) {
            let above = player.pos.y - Player.half - city.support(below: player.pos, radius: 0.3)
            if above > 0.25 {
                player.launchClip = .none
                player.airTime = 0
                player.reattach = 0.2
                player.enter(.air)
            } else {
                player.enter(.ground)
            }
        }
    }

    private func connect(_ m: Move, _ live: Bool) {
        guard live else { return }
        let i = player.target
        let d = enemies[i].pos - player.pos
        if m.effect == .pull {
            yank(i)
            return
        }
        guard length(d) < 3.4 * enemies[i].kind.scale else { return }
        let dir = unit(d.flat, player.forward)
        strike(i, m, dir)
        // Heavy ground moves sweep whoever is standing alongside.
        if m.heavy && !m.air {
            for j in enemies.indices where j != i && !enemies[j].dead && !enemies[j].airborne && distance(enemies[j].pos, player.pos) < 2.2 {
                strike(j, Move.ground[0], unit((enemies[j].pos - player.pos).flat, dir))
            }
        }
    }

    private func strike(_ i: Int, _ m: Move, _ dir: Vec3) {
        var e = enemies[i]
        let armored = e.armor && e.broken <= 0 && e.state != .stunned
        e.health -= m.damage * (armored ? 0.45 : 1)
        e.flash = 1
        player.combo += 1
        player.comboTimer = 3.2
        player.score += 10 * player.combo
        player.focus = min(3, player.focus + (m.heavy ? 0.08 : 0.05))
        let at = lerp(player.pos, e.pos, 0.72) + Vec3(0, m.effect == .launch ? 0.55 : 0.42, 0)
        burst(at, dir, heavy: m.heavy)
        hitstop = m.heavy ? 0.085 : 0.045
        camera.kick(m.heavy ? 0.5 : 0.22)
        emit(.hit(heavy: m.heavy))

        let lethal = e.health <= 0
        e.facing = yaw(of: -dir)
        if lethal {
            e.dead = true
            e.vel = dir * (m.effect == .slam ? 2 : 11) + Vec3(0, m.effect == .slam ? -26 : 7, 0)
            e.enter(.thrown)
            slowmo = max(slowmo, enemies.filter { !$0.dead }.count <= 1 ? 0.7 : 0)
            emit(.enemyDown)
        } else {
            switch m.effect {
            case .flinch where !armored:
                e.vel = dir * (m.heavy ? 5 : 3)
                e.enter(.hit(m.heavy ? 2 : player.combo % 2))
            case .knockback where !armored:
                e.vel = dir * 13 + Vec3(0, 6, 0)
                e.enter(.thrown)
            case .launch where !armored:
                e.vel = Vec3(dir.x, 12.5, dir.z)
                e.enter(.juggled)
            case .juggle where !armored:
                e.vel = dir * 1.2 + Vec3(0, 3.2, 0)
                e.enter(.juggled)
            case .slam:
                e.vel = dir * 3 + Vec3(0, -30, 0)
                e.enter(.thrown)
            default:
                e.vel = dir * 1.5
            }
        }
        enemies[i] = e
    }

    private func yank(_ i: Int) {
        var e = enemies[i]
        let to = unit((player.pos - e.pos).flat, -player.forward), l = distance(e.pos, player.pos)
        if e.airborne {
            e.vel = to * 4 + Vec3(0, -28, 0)
            e.enter(.thrown)
        } else if e.kind == .bruiser {
            e.broken = 4
            e.stun = 1.1
            e.vel = to * 3
            e.enter(.stunned)
        } else {
            e.vel = to * min(l * 2.6, 24) + Vec3(0, 2.5, 0)
            e.stun = 1.3
            e.enter(.stunned)
        }
        e.health -= Move.lineThrow.damage * (e.health > 6 ? 1 : 0)
        e.flash = 0.7
        enemies[i] = e
        player.combo += 1
        player.comboTimer = 3.2
        camera.kick(0.2)
        burst(e.pos + Vec3(0, 0.3, 0), to, heavy: false)
    }

    private func dodge(_ wish: Vec3) {
        // What are we dodging?
        var threat = -1, soonest: Float = 0.42
        for (i, e) in enemies.enumerated() {
            if let t = e.threat, t < soonest, e.kind == .gunner || distance(e.pos, player.pos) < e.kind.reach + 3.5 { soonest = t; threat = i }
        }
        let bolt = bolts.contains { distance($0.pos, player.pos) < 12 && dot($0.vel, player.pos - $0.pos) > 0 }
        let focus = threat >= 0 ? threat : pickTarget(12, player.forward)
        if focus >= 0 { player.facing = yaw(of: enemies[focus].pos - player.pos) }
        var dir = length2(wish) > 0.05 ? unit(wish) : -player.forward
        if length2(wish) <= 0.05 && focus < 0 { dir = player.forward }
        if focus < 0 { player.facing = yaw(of: dir) }
        let f = dot(dir, player.forward), l = dot(dir, cross(worldUp, player.forward))
        player.dodgeStyle = f > 0.7 ? 1 : f < -0.5 ? 0 : (l > 0 ? 2 : 3)
        if player.dodgeStyle == 1 { player.facing = yaw(of: dir) }
        player.dodgeDir = dir
        player.invulnerable = max(player.invulnerable, 0.42)
        player.enter(.dodge)
        let perfect = threat >= 0 || bolt
        if perfect {
            slowmo = 0.75
            player.counterWindow = 1.6
            player.focus = min(3, player.focus + 0.25)
            player.invulnerable = 0.8
        }
        emit(.dodge(perfect: perfect))
    }

    private func dodging(_ dt: Float, _ aim: Vec3, _ wish: Vec3) {
        let s = 15.5 * (1 - smoothstep(0.12, 0.46, player.time))
        player.vel = player.dodgeDir * s + Vec3(0, -3, 0)
        player.step(dt, city)
        if player.time > 0.3, let q = player.queued, q != .dodge || player.time > 0.4 { act(aim, wish); return }
        if player.time > 0.5 || (player.time > 0.42 && length2(wish) > 0.2) { player.enter(.ground) }
    }

    private func startFinisher(_ aim: Vec3) -> Bool {
        let t = pickTarget(7, aim)
        guard player.focus >= 1, t >= 0, !enemies[t].airborne else { return false }
        player.focus -= 1
        player.target = t
        player.finisherStyle = (player.finisherStyle + 1) % 2
        player.warpFrom = player.pos
        let dir = unit((enemies[t].pos - player.pos).flat, aim)
        player.warpTo = enemies[t].pos - dir * (1.15 + (enemies[t].kind.scale - 1) * 0.6)
        player.warpTo.y = player.pos.y
        player.facing = yaw(of: dir)
        player.vel = .zero
        player.invulnerable = 2
        player.chain = 0
        player.enter(.finisher)
        enemies[t].enter(.held)
        enemies[t].facing = yaw(of: -dir)
        slowmo = 0.25
        camera.cinematic = 1.3
        emit(.finisher)
        return true
    }

    static let finisherHits: [[Float]] = [[0.93], [0.16, 0.44, 0.78]]
    private func finishing(_ dt: Float) {
        let hits = World.finisherHits[player.finisherStyle], t = player.time
        let clip = player.finisherStyle == 0 ? Clips.finisherA : Clips.finisherB
        if t < 0.16 {
            let want = lerp(player.warpFrom, player.warpTo, smoothstep(0, 0.14, t))
            player.vel = ((want - player.pos) / max(dt, 1e-4)).limited(to: 50)
            player.step(dt, city)
        }
        player.vel = .zero
        guard player.target >= 0, player.target < enemies.count else { player.enter(.ground); return }
        for (k, h) in hits.enumerated() where t >= h && t - dt < h {
            var e = enemies[player.target]
            let dir = unit((e.pos - player.pos).flat, player.forward), last = k == hits.count - 1
            burst(lerp(player.pos, e.pos, 0.75) + Vec3(0, 0.4, 0), dir, heavy: last)
            e.flash = 1
            hitstop = last ? 0.13 : 0.06
            camera.kick(last ? 0.9 : 0.35)
            emit(.hit(heavy: last))
            player.combo += 1
            player.comboTimer = 3.2
            if last {
                e.health -= 95
                e.broken = 5
                e.dead = e.health <= 0
                e.vel = player.finisherStyle == 0 ? dir * 4 + Vec3(0, 3, 0) : dir * 13 + Vec3(0, 10, 0)
                e.enter(.thrown)
                shock(player.pos + dir - Vec3(0, Player.half - 0.05, 0), 5)
                for j in enemies.indices where j != player.target && !enemies[j].dead && distance(enemies[j].pos, player.pos) < 4.5 {
                    strike(j, Move.counter, unit((enemies[j].pos - player.pos).flat, dir))
                }
                slowmo = 0.45
                if e.dead { emit(.enemyDown) }
            } else {
                e.motion += 1
            }
            enemies[player.target] = e
        }
        if t > clip.duration - 0.12 { player.enter(.ground) }
    }

    private func hurt(_ amount: Float, from: Vec3, heavy: Bool) {
        guard player.invulnerable <= 0, player.state != .down else { return }
        player.health -= amount
        player.combo = 0
        player.chain = 0
        player.trick = -1
        player.queued = nil
        player.lines = []
        let dir = unit((player.pos - from).flat, -player.forward)
        player.hurtDir = dir
        player.facing = yaw(of: -dir)
        player.vel = dir * (heavy ? 11 : 6) + Vec3(0, heavy ? 4 : 0, 0)
        player.invulnerable = 0.7
        hitstop = 0.06
        camera.kick(heavy ? 0.8 : 0.45)
        burst(player.pos + Vec3(0, 0.4, 0), dir, heavy: heavy)
        emit(.hurt)
        if player.health <= 0 {
            player.health = 0
            player.vel = dir * 7 + Vec3(0, 5, 0)
            player.enter(.down)
            slowmo = 0.8
            emit(.playerDown)
        } else {
            player.enter(.hit)
        }
    }

    private func revive() {
        player.health = 100
        player.invulnerable = 2
        player.enter(.ground)
        // The crew backs off so the retry is fair.
        for i in enemies.indices where !enemies[i].dead {
            enemies[i].health = min(enemies[i].kind.health, enemies[i].health + 20)
            enemies[i].cooldown = rng.range(1.5, 3)
            if enemies[i].state == .attack { enemies[i].enter(.move) }
        }
    }

    // MARK: Enemies

    private func updateEnemies(_ dt: Float) {
        let targetable = player.state != .down && player.state != .finisher
        var melee = enemies.filter { $0.state == .attack && $0.kind != .gunner }.count
        var ranged = enemies.filter { $0.state == .attack && $0.kind == .gunner }.count
        for i in enemies.indices {
            var e = enemies[i]
            e.time += dt
            e.flash = max(0, e.flash - dt * 6)
            e.broken = max(0, e.broken - dt)
            let to = (player.pos - e.pos), flat = to.flat, dist = length(flat), dir = unit(flat)
            let awake = inCombat && targetable

            switch e.state {
            case .idle, .move:
                e.cooldown -= dt
                e.facing += wrapAngle(yaw(of: dir) - e.facing) * damp(awake ? 8 : 1.5, dt)
                var want = Vec3.zero
                if awake {
                    let ring = e.kind.ring, side = cross(worldUp, dir) * e.orbit
                    if dist > ring + 1 { want = dir * e.kind.speed * (dist > ring + 5 ? 1.35 : 1) + side * 0.8 }
                    else if dist < ring - 1 { want = -dir * e.kind.speed * 0.5 + side * 1.2 }
                    else { want = side * e.kind.speed * 0.32 }
                    // Keep out of each other's way.
                    for (j, o) in enemies.enumerated() where j != i && !o.dead {
                        let s = (e.pos - o.pos).flat, l = length(s)
                        if l < 2.4 && l > 0.01 { want += s / l * (2.4 - l) * 2.4 }
                    }
                    let level = abs(to.y) < 2.5
                    if e.cooldown <= 0 {
                        if e.kind == .gunner {
                            if ranged < 1 && dist < 34 { ranged += 1; e.enter(.attack) }
                        } else if melee < (enemies.count > 4 ? 2 : 1) && dist < e.kind.ring + 1.6 && level {
                            melee += 1
                            e.enter(.attack)
                        }
                        if e.state != .attack { e.cooldown = rng.range(0.2, 0.6) }
                    }
                }
                let v = lerp(e.vel.flat, want, damp(7, dt))
                e.vel = Vec3(v.x, e.vel.y - Player.gravity * dt, v.z)
                e.gait += dt * player.strideRate(length(v)) * 0.95
                if e.state != .attack { e.state = length(v) > 0.4 ? .move : .idle }
            case .attack: enemyAttack(&e, dt, dir, dist, to)
            case .hit(let k):
                e.vel = e.vel.flat * expf(-6 * dt) + Vec3(0, e.vel.y - Player.gravity * dt, 0)
                if e.time > (k == 2 ? 0.55 : 0.46) { e.cooldown = max(e.cooldown, rng.range(0.3, 0.9)); e.enter(.move) }
            case .stunned:
                e.vel = e.vel.flat * expf((dist < 2 ? -14 : -2.6) * dt) + Vec3(0, e.vel.y - Player.gravity * dt, 0)
                if e.time > e.stun { e.enter(.move) }
            case .held:
                e.vel = .zero
                if player.state != .finisher { e.enter(.move) }
            case .juggled:
                // Generous hang time while the hero keeps the string going.
                e.vel.y -= (e.vel.y > 0 ? 24 : 9) * dt
                e.vel = e.vel.flat * expf(-2 * dt) + Vec3(0, e.vel.y, 0)
            case .thrown:
                e.vel.y -= Player.gravity * dt
            case .floored:
                e.vel = e.vel.flat * expf(-7 * dt) + Vec3(0, e.vel.y - Player.gravity * dt, 0)
                if e.dead {
                    e.fade = max(0, (e.time - 0.7) / 0.8)
                } else if e.time > 1.6 {
                    e.cooldown = rng.range(0.4, 1.2)
                    e.enter(.move)
                }
            }

            let falling = e.vel.y, slide = e.vel
            e.pos += e.vel * dt
            let c = city.resolve(&e.pos, radius: 0.45 * e.kind.scale, half: e.half)
            if c.ground {
                e.vel.y = max(0, e.vel.y)
                if e.airborne && falling < 1 && e.time > 0.08 {
                    if falling < -16 {
                        shock(e.feet + Vec3(0, 0.05, 0), 3)
                        camera.kick(0.45)
                    }
                    dust(e.feet, 5)
                    e.vel = slide.flat * 0.5
                    e.enter(.floored)
                }
            }
            if let w = c.wall {
                if e.state == .thrown && dot(slide, w) < -7 { // bounced off a wall: bonus damage
                    e.vel = w * 4 + Vec3(0, 2, 0)
                    e.flash = 1
                    if !e.dead { e.health -= 8; if e.health <= 0 { e.dead = true; emit(.enemyDown) } }
                    dust(e.pos, 4)
                } else { e.vel -= w * min(0, dot(e.vel, w)) }
            }
            if c.water && !e.dead {
                e.dead = true
                e.fade = 1
                emit(.enemyDown)
            }
            enemies[i] = e
        }
        for i in enemies.indices.reversed() where enemies[i].fade >= 1 {
            if i == player.target { player.target = -1 } else if i < player.target { player.target -= 1 }
            enemies.remove(at: i)
            enemyAnimators.remove(at: i)
        }
    }

    private func enemyAttack(_ e: inout Enemy, _ dt: Float, _ dir: Vec3, _ dist: Float, _ to: Vec3) {
        let k = e.kind, left = k.impact - e.time
        if left > 0.12 { e.facing += wrapAngle(yaw(of: dir) - e.facing) * damp(10, dt) }
        if !e.warned && left < 0.45 {
            e.warned = true
            emit(.warn)
        }
        e.vel = Vec3(0, e.vel.y - Player.gravity * dt, 0)
        let f = heading(e.facing)
        if k == .gunner {
            e.aimPoint = left > 0.16 ? player.pos + Vec3(0, 0.2, 0) : e.aimPoint
        } else if left < 0.24 && left > 0 && dist > 1.3 * k.scale {
            // Committed lunge.
            e.vel += f * min(13, (dist - 1.1 * k.scale) / max(left, 0.05))
        }
        if !e.struck && left <= 0 {
            e.struck = true
            switch k {
            case .gunner:
                let muzzle = e.pos + Vec3(0, 0.45, 0) + f * 0.8
                bolts.append(Bolt(pos: muzzle, vel: unit(e.aimPoint - muzzle, f) * 38, life: 1.6))
                burst(muzzle, f, heavy: false)
                emit(.shot)
            case .bruiser:
                let at = e.feet + f * 1.6 + Vec3(0, 0.05, 0)
                shock(at, 4.5)
                dust(at, 14)
                camera.kick(0.7)
                if distance(player.feet, at) < k.reach { hurt(k.damage, from: e.pos, heavy: true) }
            case .brawler:
                if dist < k.reach && abs(to.y) < 1.8 && dot(dir, f) > 0.3 { hurt(k.damage, from: e.pos, heavy: false) }
            }
        }
        if e.time > k.attack.duration {
            e.cooldown = rng.range(1.4, 3.2)
            e.enter(.move)
        }
    }

    private func updateBolts(_ dt: Float) {
        for i in bolts.indices.reversed() {
            bolts[i].life -= dt
            let step = bolts[i].vel * dt
            if distance(bolts[i].pos, player.pos) < 1.0 && player.invulnerable <= 0 {
                hurt(EnemyKind.gunner.damage, from: bolts[i].pos - bolts[i].vel, heavy: false)
                bolts.remove(at: i)
                continue
            }
            let wall = city.raycast(bolts[i].pos, unit(step), length(step) + 0.1) != nil || bolts[i].pos.y < 0
            if wall { burst(bolts[i].pos, -unit(step), heavy: false) }
            if wall || bolts[i].life <= 0 { bolts.remove(at: i) } else { bolts[i].pos += step }
        }
    }

    // MARK: Encounters

    private static let titles = ["Cargo hijack", "Rustwake shakedown", "Relay sabotage", "Dockside ambush", "Courier in trouble"]
    private func director(_ dt: Float) {
        guard var e = encounter else {
            intermission -= dt
            if intermission <= 0 { nextEncounter() }
            return
        }
        let d = distance(player.pos.flat, e.center.flat)
        if !e.engaged {
            if d < 24 && player.pos.y < 26 {
                e.engaged = true
                encounter = e
                emit(.wave(1, e.waves.count))
            }
            return
        }
        if d > 95 {
            // Left the scene: they regroup and wait.
            e.engaged = false
            encounter = e
            return
        }
        if enemies.allSatisfy(\.dead) {
            e.wave += 1
            if e.wave < e.waves.count {
                spawn(e.waves[e.wave], around: e.center)
                emit(.wave(e.wave + 1, e.waves.count))
                encounter = e
            } else if enemies.isEmpty {
                cleared += 1
                player.score += 1000
                player.focus = min(3, player.focus + 0.5)
                encounter = nil
                intermission = 5
                emit(.cleared(cleared))
            }
        }
    }

    private func nextEncounter() {
        // Far enough to be worth swinging to, near enough to see the beacon.
        let ranked = city.arenas.filter { distance($0, player.pos.flat) > 70 }.sorted { distance($0, player.pos.flat) < distance($1, player.pos.flat) }
        guard let c = ranked.prefix(3).randomElement(using: &systemRNG) ?? city.arenas.first else { return }
        startEncounter(at: c)
    }
    private var systemRNG = SystemRandomNumberGenerator()

    func startEncounter(at c: Vec3) {
        let level = cleared
        var waves: [[EnemyKind]] = [[.brawler, .brawler, .brawler]]
        if level >= 1 { waves[0].append(.gunner) }
        waves.append(level == 0 ? [.brawler, .brawler, .gunner] : [.brawler, .brawler, .bruiser, .gunner])
        if level >= 2 { waves.append([.bruiser, .brawler, .brawler, .brawler, .gunner] + (level >= 4 ? [.bruiser] : [])) }
        enemies.removeAll()
        enemyAnimators.removeAll()
        player.target = -1
        encounter = Encounter(center: c, waves: waves, title: World.titles[level % World.titles.count])
        spawn(waves[0], around: c)
        emit(.encounter(encounter!.title))
    }

    // MARK: Effects

    static let amber = Vec3(1.0, 0.62, 0.16), teal = Vec3(0.30, 0.95, 0.88), danger = Vec3(1.0, 0.25, 0.18)

    private func updateParticles(_ dt: Float) {
        for i in particles.indices {
            particles[i].life -= dt
            particles[i].vel *= expf(-particles[i].drag * dt)
            particles[i].vel.y -= particles[i].gravity * dt
            particles[i].pos += particles[i].vel * dt
            particles[i].size += particles[i].grow * dt
        }
        particles.removeAll { $0.life <= 0 }
    }
    private func burst(_ p: Vec3, _ dir: Vec3, heavy: Bool) {
        for _ in 0..<(heavy ? 22 : 11) {
            let v = (dir * 0.9 + rng.direction()) * rng.range(5, heavy ? 17 : 11), l = rng.range(0.15, 0.38)
            particles.append(Particle(pos: p, vel: v, color: rng.chance(0.3) ? World.teal : World.amber, life: l, span: l,
                                      size: rng.range(0.03, 0.07), glow: 5, drag: 4, gravity: 12))
        }
        let l: Float = heavy ? 0.22 : 0.15
        particles.append(Particle(pos: p, vel: .zero, color: Vec3(1, 0.9, 0.7), life: l, span: l, size: 0.15, grow: heavy ? 9 : 6, glow: 3, shape: .ring))
    }
    private func dust(_ p: Vec3, _ n: Int) {
        for _ in 0..<n {
            let v = Vec3(rng.range(-1, 1), rng.range(0.1, 0.5), rng.range(-1, 1)) * 4, l = rng.range(0.35, 0.7)
            particles.append(Particle(pos: p + Vec3(0, 0.15, 0), vel: v, color: Vec3(0.72, 0.62, 0.55), life: l, span: l,
                                      size: rng.range(0.2, 0.4), grow: 1.3, drag: 4, shape: .puff))
        }
    }
    /// Expanding ring on the floor.
    private func shock(_ p: Vec3, _ r: Float) {
        for k in 0..<28 {
            let a = Float(k) / 28 * 2 * .pi
            particles.append(Particle(pos: p, vel: heading(a) * r * 5, color: World.amber, life: 0.3, span: 0.3, size: 0.09, glow: 3, drag: 5))
        }
    }
    private func ambience(_ dt: Float) {
        // Streaks of light peel off at speed.
        if player.airborne && player.speed > 24 && rng.chance(min(1, dt * 50)) {
            let side = rng.direction() * 3.5
            particles.append(Particle(pos: player.pos + unit(player.vel) * 10 + side, vel: player.vel * 0.1, color: Vec3(1, 0.93, 0.85),
                                      life: 0.35, span: 0.35, size: 0.012, glow: 0.5, drag: 0))
        }
    }
    private func effects(_ e: GameEvent) {
        switch e {
        case .landed(let v) where v > 8:
            dust(player.feet, Int(min(v, 40) / 3))
            if v > 24 { shock(player.feet, 3); camera.kick(0.5) }
        case .splash:
            for _ in 0..<30 {
                let l = rng.range(0.4, 0.9)
                particles.append(Particle(pos: player.feet, vel: Vec3(rng.range(-5, 5), rng.range(6, 15), rng.range(-5, 5)), color: Vec3(0.75, 0.9, 0.95),
                                          life: l, span: l, size: rng.range(0.08, 0.2), glow: 0.2, drag: 0.5, gravity: 24, shape: .puff))
            }
        case .release(perfect: true):
            particles.append(Particle(pos: player.pos, vel: player.vel * 0.5, color: World.teal, life: 0.3, span: 0.3, size: 0.3, grow: 9, glow: 2, shape: .ring))
        case .dodge(perfect: true):
            particles.append(Particle(pos: player.pos, vel: .zero, color: World.teal, life: 0.45, span: 0.45, size: 0.4, grow: 14, glow: 2, shape: .ring))
        case .healed:
            for _ in 0..<24 {
                let l = rng.range(0.4, 0.8), a = rng.range(0, 6.28)
                particles.append(Particle(pos: player.feet + heading(a) * 0.6, vel: Vec3(0, rng.range(1.5, 4), 0), color: World.teal,
                                          life: l, span: l, size: 0.05, glow: 4, drag: 0.5))
            }
        case .step where player.sprint > 0.9 && player.state == .ground: dust(player.feet, 1)
        default: break
        }
    }
}
