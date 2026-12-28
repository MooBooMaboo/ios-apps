import XCTest
@testable import SliplineCore

final class TraversalTests: XCTestCase {
    private let frame: Float = 1 / 60

    /// Four minutes of the autopilot: nothing breaks, nothing ends up inside a building, and it keeps moving.
    func testLongRunStaysValidAndFast() {
        let w = World()
        var bot = Autopilot(), sum: Float = 0, swings = 0, tricks = 0, walls = 0
        let frames = 60 * 240
        for i in 0..<frames {
            w.update(frame, bot.input(w, frame))
            let p = w.player
            XCTAssertTrue(p.pos.isFinite && p.vel.isFinite, "frame \(i)")
            XCTAssertFalse(w.city.contains(p.pos), "inside a building at frame \(i), \(p.state)")
            XCTAssertTrue(w.hero.skeleton.pos.allSatisfy(\.isFinite), "pose at frame \(i)")
            sum += p.speed
            for e in w.events {
                switch e {
                case .attach: swings += 1
                case .trick: tricks += 1
                case .wallRun: walls += 1
                default: break
                }
            }
            w.events = []
        }
        XCTAssertGreaterThan(sum / Float(frames), 15)
        XCTAssertGreaterThan(swings, 20)
        XCTAssertGreaterThan(tricks, 20)
        XCTAssertGreaterThan(walls, 5)
        XCTAssertLessThan(walls, 200, "wall runs are flickering on and off")
    }

    /// A pose may never jump: hands and feet stay within what the body speed plus a fast limb can cover.
    func testMotionHasNoPops() {
        let w = World()
        var bot = Autopilot(), last: [Vec3]?, worst: Float = 0
        for _ in 0..<(60 * 240) {
            w.update(frame, bot.input(w, frame))
            w.events = []
            let hips = w.hero.skeleton[.hips]
            let limbs = [Bone.handL, .handR, .footL, .footR, .head].map { w.hero.skeleton[$0] - hips }
            if let l = last { for (a, b) in zip(l, limbs) { worst = max(worst, distance(a, b)) } }
            last = limbs
        }
        XCTAssertLessThan(worst, 0.7, "metres in one frame, relative to the hips")
    }

    func testSwingLiftsOffAndCarriesSpeed() {
        let w = World()
        var held = PadInput()
        held.move = Vec2(0, 1)
        held.swing = true
        var press = held
        press.swingPressed = true
        w.update(frame, press)
        var attached = false, top: Float = 0
        for _ in 0..<(60 * 12) {
            w.update(frame, held)
            attached = attached || w.player.state == .swing
            top = max(top, w.player.speed)
        }
        XCTAssertTrue(attached, "holding swing off a ledge must catch a line")
        XCTAssertGreaterThan(top, 25)
    }

    func testRunMeetsWallAndClimbs() {
        let w = World()
        // Face the nearest big wall from street level.
        let b = w.city.solids.first { $0.roof && $0.box.lo.y == 0 && $0.box.hi.y > 9 }!.box
        w.player.pos = Vec3(b.lo.x - 7, Player.half, b.center.z)
        w.player.enter(.ground)
        w.camera.yaw = .pi / 2
        var go = PadInput()
        go.move = Vec2(0, 1)
        var wall = false
        for _ in 0..<(60 * 3) {
            w.camera.yaw = .pi / 2
            w.update(frame, go)
            wall = wall || w.player.state == .wall
        }
        XCTAssertTrue(wall)
        XCTAssertGreaterThan(w.player.pos.y, 4)
    }

    func testZipLandsOnItsTarget() {
        let w = World()
        for _ in 0..<30 { w.update(frame, PadInput()) }
        var yaw: Float = 0
        while w.zipSpot == nil && yaw < 7 { // look around until something is in reach
            var look = PadInput()
            look.look.x = 0.05
            yaw += 0.05
            for _ in 0..<7 { w.update(frame, look); look.look = .zero }
        }
        guard let spot = w.zipSpot else { return XCTFail("no zip target from the opening perch") }
        var zip = PadInput()
        zip.zip = true
        w.update(frame, zip)
        XCTAssertEqual(w.player.state, .zip)
        for _ in 0..<120 { w.update(frame, PadInput()) }
        XCTAssertEqual(w.player.state, .perch)
        XCTAssertLessThan(distance(w.player.feet, spot), 0.6)
    }

    func testWaterThrowsYouBackOut() {
        let w = World()
        w.player.pos = Vec3(City.canalX(200), 6, City.pitch * 2)
        w.player.vel = .zero
        w.player.enter(.air)
        var splashed = false
        for _ in 0..<(60 * 4) {
            w.update(frame, PadInput())
            for e in w.events { if case .splash = e { splashed = true } }
            w.events = []
        }
        XCTAssertTrue(splashed)
        XCTAssertFalse(City.isWater(w.player.pos.x, w.player.pos.z))
    }

    func testPlantedFootKeepsUpWithTheGround() {
        for s in [Float(1.5), 3, 8.2, 13.5] {
            // Toe travel through mid-stance, turned over at the chosen rate, should cancel most of the body's speed.
            func toe(_ t: Float) -> Float {
                var k = Skeleton()
                let p = Gait.pose(speed: s, phase: t)
                k.solve(p, origin: p.shift, rotation: .identity)
                return k[.toeL].z
            }
            let foot = (toe(0.04) - toe(0.20)) / 0.16 * Gait.rate(s)
            XCTAssertEqual(foot / s, 1, accuracy: 0.25, "at \(s) m/s")
        }
    }

    /// Catching a line and letting it go bend the path; neither may jolt it.
    func testLinesLoadUpGently() {
        let w = World()
        var bot = Autopilot(), last = w.player.vel, was = w.player.state, catches: [Float] = []
        for _ in 0..<(60 * 240) {
            w.update(frame, bot.input(w, frame))
            w.events = []
            if w.player.state == .swing && was == .air { catches.append(distance(w.player.vel, last) / frame) }
            last = w.player.vel
            was = w.player.state
        }
        XCTAssertGreaterThan(catches.count, 20)
        XCTAssertLessThan(catches.sorted()[catches.count * 9 / 10], 60, "m/s² on the frame a line catches")
    }

    /// The same swing at 60 and 120 frames a second follows the same arc.
    func testSwingDoesNotDependOnFrameRate() {
        func fly(_ hz: Int) -> [Vec3] {
            let w = World()
            var pad = PadInput(), path: [Vec3] = []
            pad.move = Vec2(0, 1)
            pad.swing = true
            pad.swingPressed = true
            for i in 1...(hz * 3) {
                w.camera.yaw = .pi / 2
                w.update(1 / Float(hz), pad)
                pad.swingPressed = false
                if i % (hz / 4) == 0 { path.append(w.player.pos) }
            }
            return path
        }
        for (a, b) in zip(fly(60), fly(120)) { XCTAssertLessThan(distance(a, b), 1.5) }
    }

    /// On the run, a foot that is down stays put in the world.
    func testFeetDoNotSlide() {
        let w = World()
        for s in [Float(5), 8.2, 13.5] {
            var p = Player(), last: [Vec3] = [], slide: [Float] = []
            p.pos = Vec3(-38, Player.half, -400)
            p.enter(.ground)
            for _ in 0..<240 {
                p.vel = Vec3(0, 0, s)
                p.pos.z += s * frame
                p.gait += p.strideRate(s) * frame
                w.hero.update(player: p, world: w, dt: frame)
                let toes = [w.hero.skeleton[.toeL], w.hero.skeleton[.toeR]]
                for k in 0..<2 where !last.isEmpty { // touching down, this frame and the one before
                    let phase = (p.gait + (k == 0 ? 0 : 0.5)).truncatingRemainder(dividingBy: 1)
                    if phase - p.strideRate(s) * frame > 0.02 && phase < 0.195 && toes[k].y < 0.07 { slide.append(abs(toes[k].z - last[k].z) / frame) }
                }
                last = toes
            }
            XCTAssertGreaterThan(slide.count, 10)
            XCTAssertLessThan(slide.sorted()[slide.count * 9 / 10], 1, "m/s of slide at \(s) m/s")
        }
    }
}
