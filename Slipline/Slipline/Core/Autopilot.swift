import Foundation

/// Plays the game by itself: drives the title-screen demo and the traversal tests.
struct Autopilot {
    private var clock: Float = 0, course: Float = 0.6, turnIn: Float = 0, hold = false, restIn: Float = 9, wait: Float = 0, stuck: Float = 0
    private var rng = RNG(5)

    mutating func input(_ w: World, _ dt: Float) -> PadInput {
        clock += dt
        var i = PadInput()
        let p = w.player
        // Follow the streets, turning back before the bay.
        turnIn -= dt
        if turnIn <= 0 {
            turnIn = rng.range(5, 9)
            course += (rng.chance(0.5) ? 1 : -1) * .pi / 2
        }
        if abs(p.pos.x) > 330 || abs(p.pos.z) > 330 { course = yaw(of: -p.pos.flat) }
        let rel = wrapAngle(course - w.camera.yaw)
        i.move = Vec2(-sinf(rel), cosf(rel))

        if wait > 0 { // sit on the perch for a beat
            wait -= dt
            i.move = .zero
            if wait <= 0 { i.swingPressed = true; i.swing = true }
            return i
        }
        restIn -= dt
        let was = hold
        switch p.state {
        case .perch:
            wait = 1.3
            hold = false
            i.move = .zero
        case .ground: hold = p.sprint > 0.5 && p.time > 0.7
        case .land: hold = false
        case .swing: hold = p.swingPhase < 0.80
        case .wall: hold = p.time > 1.1
        case .air:
            hold = p.reattach <= 0 && p.vel.y < 2 && p.trick < 0 && !(p.airJumps == 0 && p.pos.y > 70 && p.vel.y > -34)
            if p.trick < 0 && p.vel.y > 7 && p.time > 0.12 { i.trick = true }
            if restIn < 0, w.zipSpot != nil, p.trick < 0 { i.zip = true; restIn = rng.range(9, 14) }
            if p.airJumps < 2 && p.vel.y < -8 && p.vel.y > -20 && p.pos.y < 22 && p.time > 0.5 { i.tether = true }
        default: hold = false
        }
        stuck = p.speed < 1.5 ? stuck + dt : 0
        if stuck > 2 { stuck = 0; course += 2.1; i.swingPressed = true }
        i.swing = hold
        i.swingPressed = i.swingPressed || (hold && !was)
        return i
    }
}
