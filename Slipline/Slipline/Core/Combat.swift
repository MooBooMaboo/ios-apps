import Foundation

/// A hero attack: what plays, when it connects, and what the hit does.
struct Move {
    enum Effect { case flinch, knockback, launch, juggle, slam, pull }
    let clip: Clip
    let impact: Float
    /// From here the next input may interrupt.
    let cancel: Float
    let damage: Float
    let effect: Effect
    var air = false
    var heavy = false
    /// How close the hero stops to the target.
    var gap: Float = 1.15

    static let ground: [Move] = [
        Move(clip: Clips.straight, impact: 0.12, cancel: 0.23, damage: 9, effect: .flinch),
        Move(clip: Clips.hook, impact: 0.12, cancel: 0.23, damage: 9, effect: .flinch),
        Move(clip: Clips.roundhouse, impact: 0.18, cancel: 0.36, damage: 13, effect: .flinch, heavy: true, gap: 1.35),
        Move(clip: Clips.riser, impact: 0.2, cancel: 0.56, damage: 20, effect: .knockback, heavy: true, gap: 1.2),
    ]
    static let aerial: [Move] = [
        Move(clip: Clips.airKick, impact: 0.1, cancel: 0.21, damage: 9, effect: .juggle, air: true, gap: 1.3),
        Move(clip: Clips.airSpin, impact: 0.13, cancel: 0.25, damage: 9, effect: .juggle, air: true, gap: 1.3),
        Move(clip: Clips.airKick, impact: 0.1, cancel: 0.21, damage: 9, effect: .juggle, air: true, gap: 1.3),
        Move(clip: Clips.axe, impact: 0.3, cancel: 0.44, damage: 24, effect: .slam, air: true, heavy: true, gap: 1.1),
    ]
    static let launcher = Move(clip: Clips.launcher, impact: 0.17, cancel: 0.34, damage: 10, effect: .launch, heavy: true, gap: 1.05)
    static let counter = Move(clip: Clips.roundhouse, impact: 0.18, cancel: 0.4, damage: 30, effect: .knockback, heavy: true, gap: 1.35)
    static let lineThrow = Move(clip: Clips.lineThrow, impact: 0.3, cancel: 0.4, damage: 5, effect: .pull)
    /// Timing is stretched to the distance covered.
    static func lineStrike(travel: Float) -> Move {
        Move(clip: Clips.lineStrike, impact: 0.12 + travel, cancel: 0.24 + travel, damage: 16, effect: .knockback, air: true, heavy: true, gap: 0.95)
    }
}

enum EnemyKind: Int, CaseIterable {
    case brawler, gunner, bruiser
    var health: Float { [60, 45, 170][rawValue] }
    var scale: Float { [1.04, 1.0, 1.42][rawValue] }
    var speed: Float { [5.2, 4.2, 3.4][rawValue] }
    var attack: Clip { [Clips.haymaker, Clips.aim, Clips.overhead][rawValue] }
    var impact: Float { [0.76, 1.05, 1.1][rawValue] }
    var reach: Float { [2.1, 40, 4.0][rawValue] }
    var damage: Float { [12, 10, 24][rawValue] }
    /// Distance it likes to hold while waiting its turn.
    var ring: Float { [3.6, 13, 4.6][rawValue] }
}

struct Enemy {
    enum State: Equatable { case idle, move, attack, hit(Int), juggled, thrown, floored, stunned, held }

    var kind: EnemyKind
    var pos: Vec3
    var vel = Vec3.zero
    var facing: Float = 0
    var state = State.idle
    var time: Float = 0
    var motion = 0
    var health: Float
    var cooldown: Float
    var stun: Float = 0
    /// Bruisers shrug off light hits until this runs down.
    var armor: Bool
    var broken: Float = 0
    var orbit: Float
    var gait: Float = 0
    var warned = false, struck = false
    var flash: Float = 0
    var dead = false
    /// 0 solid ... 1 gone.
    var fade: Float = 0
    var aimPoint = Vec3.zero

    init(_ kind: EnemyKind, at p: Vec3, orbit: Float, cooldown: Float) {
        self.kind = kind
        pos = p + Vec3(0, Player.half * kind.scale, 0)
        health = kind.health
        armor = kind == .bruiser
        self.orbit = orbit
        self.cooldown = cooldown
    }
    var half: Float { Player.half * kind.scale }
    var feet: Vec3 { pos - Vec3(0, half, 0) }
    var airborne: Bool { state == .juggled || state == .thrown }
    var canAct: Bool { state == .idle || state == .move }
    var threat: Float? { state == .attack && !struck ? kind.impact - time : nil }

    mutating func enter(_ s: State) {
        state = s
        time = 0
        motion += 1
        warned = false
        struck = false
    }
}

struct Bolt { var pos: Vec3, vel: Vec3, life: Float }

struct Particle {
    var pos: Vec3, vel: Vec3
    var color: Vec3
    var life: Float, span: Float
    var size: Float
    var grow: Float = 0
    var glow: Float = 0
    var drag: Float = 1
    var gravity: Float = 0
    enum Shape { case spark, puff, ring }
    var shape = Shape.spark
}

struct Encounter {
    var center: Vec3
    var waves: [[EnemyKind]]
    var wave = 0
    var engaged = false
    var title: String
}
