import MetalKit
import SwiftUI
import GameController

/// Owns the world, merges input sources and feeds the HUD.
final class GameSession: NSObject, ObservableObject, MTKViewDelegate {
    enum Phase { case title, playing, paused }

    @Published private(set) var phase = Phase.title
    @Published private(set) var score = 0
    @Published private(set) var speed = 0
    @Published private(set) var toast: String?
    @Published private(set) var hint: String?

    let world = World()
    let pad = TouchPad()
    private var renderer: Renderer?
    private var pilot = Autopilot()
    private let haptics = Haptics()
    private var lastFrame: CFTimeInterval = 0
    private var drift = 0.0
    private var toastUntil: CFTimeInterval = 0
    private var hudTimer: CFTimeInterval = 0
    private var hintStep = 0
    private var held: Set<String> = []

    /// `-autoplay` lets the demo run without the title card, for screenshots.
    static let autoplay = ProcessInfo.processInfo.arguments.contains("-autoplay")

    override init() {
        super.init()
        if GameSession.autoplay { phase = .playing }
        NotificationCenter.default.addObserver(self, selector: #selector(suspend), name: UIApplication.willResignActiveNotification, object: nil)
    }

    func attach(_ view: MTKView) {
        renderer = Renderer(view: view, city: world.city)
        view.delegate = self
    }

    func play() {
        pad.reset()
        if phase == .title {
            world.player.score = 0
            hintStep = 0
        }
        phase = .playing
    }
    func pause() { if phase == .playing { phase = .paused; pad.reset() } }
    @objc private func suspend() { if !GameSession.autoplay { pause() } }

    func mtkView(_ view: MTKView, drawableSizeWillChange size: CGSize) {}

    func draw(in view: MTKView) {
        let now = CACurrentMediaTime()
        let dt = Float(frameTime(now, 1 / Double(max(view.preferredFramesPerSecond, 30))))
        let demo = phase == .title || GameSession.autoplay
        if phase != .paused {
            var input = demo ? pilot.input(world, dt) : pad.consume()
            if !demo { merge(controller: &input, dt) }
            world.update(dt, input)
            for e in world.events { react(e, now, live: !demo) }
            world.events.removeAll(keepingCapacity: true)
            pad.zipReady = world.zipSpot != nil
        }
        renderer?.draw(world, in: view)

        if toast != nil && now > toastUntil { toast = nil }
        if now > hudTimer { // the HUD does not need 60 updates a second
            hudTimer = now + 0.1
            let s = Int(world.player.speed * 3.6)
            if s != speed { speed = s }
            if world.player.score != score { score = world.player.score }
        }
    }

    /// Frames reach the screen on an even beat even when the callback fires a little early or late, so time moves in
    /// whole refreshes and any leftover is paid back gradually. Without this, motion shivers at high speed.
    private func frameTime(_ now: CFTimeInterval, _ beat: Double) -> Double {
        defer { lastFrame = now }
        guard lastFrame > 0 else { return beat }
        let raw = now - lastFrame
        if raw > 1 / 15 { drift = 0; return 1 / 15 }
        let even = max(1, (raw / beat).rounded()) * beat
        drift += raw - even
        let pay = min(max(drift * 0.08, -beat * 0.1), beat * 0.1)
        drift -= pay
        return even + pay
    }

    private func react(_ e: GameEvent, _ now: CFTimeInterval, live: Bool) {
        switch e {
        case .trick(let name): show(name, now)
        case .release(perfect: true): if live { show("Clean release", now) }
        case .stumble: show("Botched landing", now)
        default: break
        }
        guard live else { return }
        haptics.play(e)
        advanceHints(e)
    }
    private func show(_ s: String, _ now: CFTimeInterval) {
        toast = s
        toastUntil = now + 1.3
    }

    // One line at a time, moving on when the player does the thing.
    private static let hints = [
        "Push the stick, then tap SWING to leap off the ledge",
        "Hold SWING in the air to throw a line",
        "Let go as you rise for a clean release",
        "Tap TRICK in the air. Land it before you touch down",
        "Aim at a rooftop marker and tap ZIP",
    ]
    private func advanceHints(_ e: GameEvent) {
        let done: Bool
        switch (hintStep, e) {
        case (0, .release), (0, .jump), (0, .attach), (1, .attach), (2, .release(perfect: true)), (3, .trick), (4, .zip): done = true
        default: done = false
        }
        if done { hintStep += 1 }
        let next = hintStep < GameSession.hints.count ? GameSession.hints[hintStep] : nil
        if next != hint { hint = next }
    }

    /// Right trigger swings, like the console convention for this genre; everything else is on the face buttons.
    private func merge(controller input: inout PadInput, _ dt: Float) {
        guard let g = GCController.current?.extendedGamepad else { return }
        func stick(_ s: GCControllerDirectionPad) -> Vec2 {
            let v = Vec2(s.xAxis.value, s.yAxis.value), l = length(v)
            return l < 0.14 ? .zero : v * ((min(l, 1) - 0.14) / 0.86 / l)
        }
        func pressed(_ b: GCControllerButtonInput, _ name: String) -> Bool {
            if b.isPressed { return held.insert(name).inserted }
            held.remove(name)
            return false
        }
        let m = stick(g.leftThumbstick), l = stick(g.rightThumbstick)
        if length(m) > 0 { input.move = m }
        input.look += Vec2(l.x * abs(l.x), -l.y * abs(l.y) * 0.7) * 3.4 * dt
        let r2 = pressed(g.rightTrigger, "r2"), a = pressed(g.buttonA, "a")
        input.swingPressed = input.swingPressed || r2 || a
        input.swing = input.swing || g.rightTrigger.isPressed || g.buttonA.isPressed
        if pressed(g.leftTrigger, "l2") { input.zip = true }
        if pressed(g.buttonX, "x") { input.tether = true }
        if pressed(g.buttonB, "b") { input.dodge = true }
        if pressed(g.buttonY, "y") { input.trick = true }
        if pressed(g.buttonMenu, "menu") { pause() }
    }
}

final class Haptics {
    private let light = UIImpactFeedbackGenerator(style: .light), firm = UIImpactFeedbackGenerator(style: .medium), hard = UIImpactFeedbackGenerator(style: .heavy)

    func play(_ e: GameEvent) {
        switch e {
        case .attach, .zip, .tether: light.impactOccurred()
        case .release(perfect: true), .trick, .wallRun: firm.impactOccurred(intensity: 0.7)
        case .landed(let v): if v > 8 { (v > 24 ? hard : firm).impactOccurred(intensity: CGFloat(min(1, v / 40))) }
        case .stumble, .splash, .hurt: hard.impactOccurred()
        case .hit(let heavy): (heavy ? hard : firm).impactOccurred()
        default: break
        }
    }
}
