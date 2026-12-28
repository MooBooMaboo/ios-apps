import Foundation

/// 40 bytes, matches FXVertex in Shaders.metal. World-space, camera-facing, rebuilt every frame.
struct FXVertex {
    var x, y, z: Float
    var u, v: Float
    var r, g, b, a: Float
    /// 0 solid, 1 soft disc, 2 ring, 3 streak, 4 shaft. Add 10 for additive.
    var kind: Float
}

/// Lines, streamers, sparks, telegraphs and markers.
struct FXBuilder {
    private(set) var vertices: [FXVertex] = []
    private var eye = Vec3.zero, right = Vec3.zero, up = Vec3.zero

    mutating func build(_ w: World) -> [FXVertex] {
        vertices.removeAll(keepingCapacity: true)
        eye = w.camera.eye
        right = unit(cross(w.camera.look, w.camera.up), Vec3(-1, 0, 0))
        up = cross(right, w.camera.look)
        let p = w.player, hero = w.hero.skeleton

        for r in w.hero.ribbons { streamer(r) }

        // The line itself: loose for an instant, then bar-tight.
        if p.state == .swing {
            line(from: hero.point(p.swingHand > 0 ? .handL : .handR, Vec3(0, -0.06, 0)), to: p.anchor,
                 slack: max(0, 0.16 - p.time) * 9, reach: saturate(p.time / 0.07), time: w.clock)
            sprite(p.anchor, 0.5, World.teal, 0.9, 11)
        }
        for l in p.lines {
            let hand = hero.point(l.left ? .handL : .handR, Vec3(0, -0.06, 0))
            let q = p.state == .zip || p.state == .attack ? saturate(p.time / 0.09) : 1
            line(from: hand, to: l.end, slack: 0.15, reach: q, time: w.clock)
        }

        for e in w.enemies {
            if e.state == .stunned && !e.dead { // still wrapped
                for k in 0..<3 {
                    let y = e.pos.y - 0.15 + Float(k) * 0.24 * e.kind.scale, r = 0.36 * e.kind.scale
                    var prev = Vec3(e.pos.x, y, e.pos.z) + heading(0) * r
                    for i in 1...10 {
                        let q = Vec3(e.pos.x, y + sinf(Float(i) * 0.63 + Float(k)) * 0.05, e.pos.z) + heading(Float(i) / 10 * 2 * .pi) * r
                        strip(prev, q, 0.02, World.teal, 1.4, 10)
                        prev = q
                    }
                }
            }
            telegraph(e, w)
        }
        for b in w.bolts {
            let d = unit(b.vel)
            strip(b.pos - d * 1.6, b.pos, 0.09, Vec3(0.85, 0.4, 1), 4, 13)
            sprite(b.pos, 0.35, Vec3(0.9, 0.6, 1), 3, 11)
        }
        for q in w.particles { particle(q) }

        if let e = w.encounter, !e.engaged { // beacon
            let base = e.center, side = unit(cross(worldUp, (eye - base).flat), Vec3(1, 0, 0)) * 2.2, h: Float = 170
            quad(base - side, base + side, base + side + Vec3(0, h, 0), base - side + Vec3(0, h, 0), World.amber, 0.6, 14)
        }
        if let z = w.zipSpot, p.state != .zip {
            let s = distance(eye, z) * 0.014
            sprite(z + Vec3(0, 0.15, 0), s, World.teal, 1.1, 12)
            sprite(z + Vec3(0, 0.15, 0), s * 0.35, Vec3(1, 1, 1), 1.0, 11)
        }
        return vertices
    }

    private mutating func telegraph(_ e: Enemy, _ w: World) {
        guard let left = e.threat, left < 1.1, !e.dead else { return }
        let hot = left < 0.42
        let head = e.pos + Vec3(0, e.half + 0.42 * e.kind.scale, 0)
        // Closes in on the moment to dodge.
        let c = hot ? World.danger : World.amber
        sprite(head, 0.2 + max(0, left) * 0.75, c, hot ? 2.6 : 1.2, 12)
        sprite(head, 0.13, c, hot ? 3 : 1.4, 11)
        if e.kind == .gunner {
            let m = e.pos + Vec3(0, 0.45, 0) + heading(e.facing) * 0.8
            strip(m, m + unit(e.aimPoint - m) * min(34, distance(m, e.aimPoint)), hot ? 0.035 : 0.014, c, hot ? 2.4 : 0.9, 10)
        } else if e.kind == .bruiser && e.time > 0.35 {
            let at = e.feet + heading(e.facing) * 1.6 + Vec3(0, 0.06, 0), r = e.kind.reach
            let x = Vec3(r, 0, 0), z = Vec3(0, 0, r)
            quad(at - x - z, at + x - z, at + x + z, at - x + z, c, hot ? 0.9 : 0.4, 12)
        }
    }

    private mutating func particle(_ q: Particle) {
        let t = q.life / q.span
        switch q.shape {
        case .spark:
            let l = q.vel * 0.028
            strip(q.pos - l, q.pos + l * 0.3, q.size * (0.4 + 0.6 * t), q.color, q.glow * t, 13)
        case .puff: sprite(q.pos, q.size, q.color, 0.45 * t, 1)
        case .ring: sprite(q.pos, q.size, q.color, q.glow * t * t, 12)
        }
    }

    private mutating func line(from a: Vec3, to b: Vec3, slack: Float, reach: Float, time: Float) {
        let n = 14, side = unit(cross(b - a, worldUp), Vec3(1, 0, 0))
        var prev = a
        for i in 1...n {
            let t = Float(i) / Float(n) * reach
            let wave = sinf(t * 19 - time * 60) * slack * sinf(t * .pi) * 0.5
            let q = lerp(a, b, t) + side * wave + Vec3(0, wave * 0.7, 0)
            strip(prev, q, 0.017, Vec3(0.75, 1, 0.96), 1.5, 10)
            strip(prev, q, 0.07, World.teal, 0.45, 13)
            prev = q
        }
    }

    private mutating func streamer(_ pts: [Vec3]) {
        guard pts.count > 2 else { return }
        let n = pts.count
        func width(_ i: Int) -> Float { 0.05 * (1 - 0.55 * Float(i) / Float(n - 1)) }
        for i in 0..<(n - 1) {
            let d = unit(pts[i + 1] - pts[i])
            // Flat to the camera with a fixed slant, so the cloth never vanishes edge-on.
            let s = unit(cross(d, eye - pts[i]), right)
            let lit = 0.55 + 0.45 * abs(dot(cross(d, s), unit(Vec3(0.5, 0.6, 0.4))))
            let c = i > n - 4 ? Vec3(0.96, 0.92, 0.84) : World.amber * 0.95
            quad(pts[i] - s * width(i), pts[i] + s * width(i), pts[i + 1] + s * width(i + 1), pts[i + 1] - s * width(i + 1), c * lit, 1, 0)
        }
    }

    private mutating func strip(_ a: Vec3, _ b: Vec3, _ w: Float, _ c: Vec3, _ i: Float, _ k: Float) {
        let m = (a + b) / 2
        // Hold a minimum on-screen width so distant lines do not shimmer away.
        let s = unit(cross(b - a, eye - m), right)
        let wa = max(w, distance(eye, a) * 0.0009), wb = max(w, distance(eye, b) * 0.0009)
        quad(a - s * wa, a + s * wa, b + s * wb, b - s * wb, c, i, k)
    }
    private mutating func sprite(_ p: Vec3, _ r: Float, _ c: Vec3, _ i: Float, _ k: Float) {
        quad(p - right * r - up * r, p + right * r - up * r, p + right * r + up * r, p - right * r + up * r, c, i, k)
    }
    private mutating func quad(_ a: Vec3, _ b: Vec3, _ c: Vec3, _ d: Vec3, _ col: Vec3, _ i: Float, _ k: Float) {
        // Additive kinds carry brightness in colour; the rest carry coverage in alpha.
        let glow = k >= 10
        let m = glow ? col * i : col, al = glow ? 1 : i
        func v(_ p: Vec3, _ u: Float, _ w: Float) -> FXVertex { FXVertex(x: p.x, y: p.y, z: p.z, u: u, v: w, r: m.x, g: m.y, b: m.z, a: al, kind: k) }
        let q = [v(a, 0, 0), v(b, 1, 0), v(c, 1, 1), v(d, 0, 1)]
        vertices += [q[0], q[1], q[2], q[0], q[2], q[3]]
    }
}
