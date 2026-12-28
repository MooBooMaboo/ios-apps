import Foundation

struct Box {
    var lo: Vec3, hi: Vec3
    var center: Vec3 { (lo + hi) / 2 }
    var size: Vec3 { hi - lo }
    init(_ lo: Vec3, _ hi: Vec3) { self.lo = lo; self.hi = hi }
    init(x: Float, z: Float, y: Float, w: Float, d: Float, h: Float) {
        lo = Vec3(x - w / 2, y, z - d / 2)
        hi = Vec3(x + w / 2, y + h, z + d / 2)
    }
}

/// How a solid is drawn. Collision only cares about its box.
enum Facade: UInt8 {
    case plain = 0, stucco, glass, brick, ribbed, metal, car
}

struct Solid {
    var box: Box
    var facade: Facade
    var tint: Vec3
    var seed: Float
    /// Big enough to swing from and to zip to.
    var anchorable: Bool
    /// Draw rooftop clutter and a parapet.
    var roof: Bool
}

struct RayHit {
    var t: Float
    var point: Vec3
    var normal: Vec3
    var solid: Int
}

/// Cinder Bay: a terraced harbour city, cut by a canal and ringed by water. Everything solid is an
/// axis-aligned box, which keeps swinging at 60 m/s cheap and tunnelling-free.
final class City {
    static let pitch: Float = 76, lot: Float = 54, blocks = 13
    static let half: Float = pitch * Float(blocks) / 2
    static let waterY: Float = -3

    private(set) var solids: [Solid] = []
    /// Non-colliding dressing: street lamps and trees, positions only.
    private(set) var lamps: [Vec3] = []
    private(set) var trees: [(p: Vec3, s: Float)] = []
    /// Open ground where a fight can be staged.
    private(set) var arenas: [Vec3] = []

    private let cell: Float = 38
    private let gridN: Int
    private var grid: [[Int32]] = []
    private var stamp: [UInt32] = []
    private var stampID: UInt32 = 0

    /// Centre line of the canal at a given z. It replaces one whole column of blocks.
    static func canalX(_ z: Float) -> Float { -pitch * 2 }
    static let canalHalf: Float = pitch / 2 - 6

    static func isWater(_ x: Float, _ z: Float) -> Bool {
        abs(x) > half + 14 || abs(z) > half + 14 || abs(x - canalX(z)) < canalHalf
    }
    func floor(_ x: Float, _ z: Float) -> Float { City.isWater(x, z) ? City.waterY : 0 }

    init(seed: UInt64 = 7) {
        gridN = Int(2 * (City.half + 40) / cell) + 1
        grid = Array(repeating: [], count: gridN * gridN)
        var r = RNG(seed)
        for i in 0..<City.blocks {
            for j in 0..<City.blocks {
                let x = (Float(i) - Float(City.blocks - 1) / 2) * City.pitch
                let z = (Float(j) - Float(City.blocks - 1) / 2) * City.pitch
                if City.isWater(x, z) {
                    if j % 3 == 1 { bridge(x, z, &r) }
                    continue
                }
                build(x, z, i, j, &r)
            }
        }
        stamp = Array(repeating: 0, count: solids.count)
        for (i, s) in solids.enumerated() {
            visitCells(s.box.lo, s.box.hi) { grid[$0].append(Int32(i)) }
        }
    }

    // MARK: Generation

    private static let warm: [Vec3] = [
        Vec3(0.80, 0.52, 0.38), Vec3(0.86, 0.72, 0.56), Vec3(0.70, 0.36, 0.30), Vec3(0.88, 0.82, 0.74),
        Vec3(0.62, 0.50, 0.48), Vec3(0.78, 0.60, 0.42),
    ]
    private static let cool: [Vec3] = [
        Vec3(0.30, 0.48, 0.54), Vec3(0.24, 0.36, 0.46), Vec3(0.42, 0.56, 0.58), Vec3(0.34, 0.34, 0.46),
    ]

    private func add(_ b: Box, _ f: Facade, _ tint: Vec3, _ r: inout RNG, anchor: Bool = true, roof: Bool = false) {
        solids.append(Solid(box: b, facade: f, tint: tint, seed: r.unit(), anchorable: anchor, roof: roof))
    }

    private func build(_ x: Float, _ z: Float, _ i: Int, _ j: Int, _ r: inout RNG) {
        // Two high-rise cores with mid-rise terraces falling away to the water.
        let a = length(Vec2(x - 150, z + 110)) / 210, b = length(Vec2(x + 250, z - 190)) / 170
        let core = max(expf(-a * a), 0.85 * expf(-b * b))
        let tall = 26 + core * 105
        let l = City.lot
        let kind = r.unit()
        if (i == 7 && j == 7) || (i == 9 && j == 3) || (i == 2 && j == 9) || (i == 10 && j == 10) || kind < 0.05 {
            plaza(x, z, &r)
        } else if kind < 0.42 {
            tower(x, z, l, tall * r.range(0.8, 1.35), &r)
        } else if kind < 0.72 {
            quad(x, z, l, tall, &r)
        } else if kind < 0.86 {
            slabs(x, z, l, tall * r.range(0.8, 1.15), &r)
        } else if kind < 0.94 {
            terrace(x, z, l, tall * 0.8, &r)
        } else {
            site(x, z, l, tall, &r)
        }
        street(x, z, &r)
    }

    private func palette(_ r: inout RNG) -> (Facade, Vec3) {
        if r.chance(0.36) { return (.glass, City.cool[r.int(City.cool.count)]) }
        let f: [Facade] = [.stucco, .brick, .ribbed]
        return (f[r.int(3)], City.warm[r.int(City.warm.count)] * r.range(0.85, 1.05))
    }

    private func tower(_ x: Float, _ z: Float, _ l: Float, _ h: Float, _ r: inout RNG) {
        let (f, c) = palette(&r)
        let base = r.range(9, 15)
        add(Box(x: x, z: z, y: 0, w: l, d: l, h: base), .stucco, City.warm[r.int(6)] * 0.9, &r, roof: true)
        var w = l * r.range(0.62, 0.8), d = l * r.range(0.62, 0.8), y = base
        var ox = x + r.range(-4, 4), oz = z + r.range(-4, 4)
        let stages = h > 70 ? 3 : 2
        for s in 0..<stages {
            let sh = (h - base) * (s == 0 ? 0.52 : s == 1 ? 0.33 : 0.2)
            add(Box(x: ox, z: oz, y: y, w: w, d: d, h: sh), f, c, &r, roof: true)
            y += sh
            ox += r.range(-1, 1) * w * 0.08
            oz += r.range(-1, 1) * d * 0.08
            w *= r.range(0.66, 0.82)
            d *= r.range(0.66, 0.82)
        }
        if h > 80 { add(Box(x: ox, z: oz, y: y, w: 1.6, d: 1.6, h: r.range(14, 26)), .metal, Vec3(0.75, 0.3, 0.22), &r) }
    }

    private func quad(_ x: Float, _ z: Float, _ l: Float, _ h: Float, _ r: inout RNG) {
        let alley: Float = 7, w = (l - alley) / 2
        for sx in [Float(-1), 1] {
            for sz in [Float(-1), 1] {
                let (f, c) = palette(&r)
                let hh = max(14, min(h * r.range(0.45, 0.9), 78))
                add(Box(x: x + sx * (w + alley) / 2, z: z + sz * (w + alley) / 2, y: 0, w: w, d: w, h: hh), f, c, &r, roof: true)
            }
        }
        if r.chance(0.55) {
            add(Box(x: x, z: z + (w + alley) / 2, y: r.range(9, 12), w: alley + 1, d: 5, h: 3.2), .glass, City.cool[0], &r)
        }
    }

    private func slabs(_ x: Float, _ z: Float, _ l: Float, _ h: Float, _ r: inout RNG) {
        let (f, c) = palette(&r)
        let w = l * 0.3, along = r.chance(0.5)
        let h1 = h, h2 = h * r.range(0.72, 0.95)
        for (s, hh) in [(Float(-1), h1), (Float(1), h2)] {
            let o = s * (l - w) / 2
            add(along ? Box(x: x + o, z: z, y: 0, w: w, d: l, h: hh) : Box(x: x, z: z + o, y: 0, w: l, d: w, h: hh), f, c, &r, roof: true)
        }
        let y = h2 * r.range(0.45, 0.7), gap = l - 2 * w + 1
        add(along ? Box(x: x, z: z, y: y, w: gap, d: 9, h: 5) : Box(x: x, z: z, y: y, w: 9, d: gap, h: 5), .glass, City.cool[2], &r)
    }

    private func terrace(_ x: Float, _ z: Float, _ l: Float, _ h: Float, _ r: inout RNG) {
        let c = City.warm[r.int(6)]
        var w = l, y: Float = 0
        let steps = 4 + r.int(2), sh = max(6, h / Float(steps))
        for s in 0..<steps {
            add(Box(x: x, z: z, y: y, w: w, d: w, h: sh), s % 2 == 0 ? .ribbed : .stucco, c, &r, roof: true)
            y += sh
            w *= 0.8
        }
    }

    /// Unfinished frame with a crane, good high anchors above the rooftops.
    private func site(_ x: Float, _ z: Float, _ l: Float, _ h: Float, _ r: inout RNG) {
        let w = l * 0.62
        add(Box(x: x - 6, z: z - 6, y: 0, w: w, d: w, h: h * 0.7), .ribbed, Vec3(0.66, 0.62, 0.58), &r, roof: true)
        let cx = x + l * 0.36, cz = z + l * 0.36, ch = h * 0.7 + 30, steel = Vec3(0.95, 0.62, 0.16)
        add(Box(x: cx, z: cz, y: 0, w: 2.2, d: 2.2, h: ch), .metal, steel, &r)
        if r.chance(0.5) {
            add(Box(x: cx - 16, z: cz, y: ch, w: 52, d: 1.8, h: 1.8), .metal, steel, &r)
        } else {
            add(Box(x: cx, z: cz - 16, y: ch, w: 1.8, d: 52, h: 1.8), .metal, steel, &r)
        }
    }

    private func plaza(_ x: Float, _ z: Float, _ r: inout RNG) {
        arenas.append(Vec3(x, 0, z))
        let l = City.lot / 2 - 4
        for (sx, sz) in [(Float(-1), Float(-1)), (1, -1), (-1, 1), (1, 1)] {
            // Light masts: tall enough to carry a swing across the open square.
            add(Box(x: x + sx * l, z: z + sz * l, y: 0, w: 1.4, d: 1.4, h: 44), .metal, Vec3(0.30, 0.36, 0.42), &r)
            for _ in 0..<2 {
                trees.append((Vec3(x + sx * r.range(12, l - 3), 0, z + sz * r.range(12, l - 3)), r.range(0.8, 1.3)))
            }
        }
    }

    private func bridge(_ x: Float, _ z: Float, _ r: inout RNG) {
        add(Box(x: x, z: z, y: -0.9, w: City.pitch, d: 14, h: 0.9), .stucco, Vec3(0.7, 0.62, 0.55), &r, anchor: false)
        for s in [Float(-1), 1] {
            add(Box(x: x + s * 18, z: z, y: 34, w: 2, d: 18, h: 2.4), .metal, Vec3(0.74, 0.34, 0.24), &r)
            for t in [Float(-1), 1] {
                add(Box(x: x + s * 18, z: z + t * 8, y: -4, w: 2, d: 2, h: 38), .metal, Vec3(0.74, 0.34, 0.24), &r)
            }
        }
    }

    private func street(_ x: Float, _ z: Float, _ r: inout RNG) {
        let e = City.lot / 2 + 2.2
        for s in [Float(-0.6), 0, 0.6] {
            lamps.append(Vec3(x + s * City.lot, 0, z + e))
            lamps.append(Vec3(x + e, 0, z + s * City.lot))
        }
        let colors = [Vec3(0.78, 0.76, 0.72), Vec3(0.22, 0.26, 0.32), Vec3(0.70, 0.26, 0.18), Vec3(0.18, 0.42, 0.46), Vec3(0.85, 0.62, 0.22)]
        for _ in 0..<3 where r.chance(0.7) {
            let p = r.range(-22, 22), c = colors[r.int(5)]
            if r.chance(0.5) {
                add(Box(x: x + p, z: z + e + 2.4, y: 0, w: 4.4, d: 1.9, h: 1.35), .car, c, &r, anchor: false)
            } else {
                add(Box(x: x + e + 2.4, z: z + p, y: 0, w: 1.9, d: 4.4, h: 1.35), .car, c, &r, anchor: false)
            }
        }
    }

    // MARK: Queries

    private func cellIndex(_ v: Float) -> Int { min(max(Int((v + City.half + 40) / cell), 0), gridN - 1) }
    private func visitCells(_ lo: Vec3, _ hi: Vec3, _ f: (Int) -> Void) {
        for i in cellIndex(lo.x)...cellIndex(hi.x) {
            for j in cellIndex(lo.z)...cellIndex(hi.z) { f(i * gridN + j) }
        }
    }
    /// Calls `f` once per solid whose cell overlaps the region.
    func near(_ lo: Vec3, _ hi: Vec3, _ f: (Int, Box) -> Void) {
        stampID &+= 1
        let id = stampID
        visitCells(lo, hi) { c in
            for s in grid[c] where stamp[Int(s)] != id {
                stamp[Int(s)] = id
                f(Int(s), solids[Int(s)].box)
            }
        }
    }

    func raycast(_ o: Vec3, _ dir: Vec3, _ maxT: Float, anchorsOnly: Bool = false) -> RayHit? {
        var best: RayHit?
        var limit = maxT
        // Walk the ray cell-sized step by step; boxes sit in every cell they touch.
        stampID &+= 1
        let id = stampID
        func test(_ s: Int) {
            if anchorsOnly && !solids[s].anchorable { return }
            let b = solids[s].box
            var t0: Float = 0, t1 = limit, axis = -1
            for k in 0..<3 {
                if abs(dir[k]) < 1e-7 {
                    if o[k] < b.lo[k] || o[k] > b.hi[k] { return }
                    continue
                }
                let inv = 1 / dir[k]
                let a = (b.lo[k] - o[k]) * inv, c = (b.hi[k] - o[k]) * inv
                let near = min(a, c), far = max(a, c)
                if near > t0 { t0 = near; axis = k }
                t1 = min(t1, far)
                if t0 > t1 { return }
            }
            guard axis >= 0 else { return }
            var n = Vec3.zero
            n[axis] = dir[axis] > 0 ? -1 : 1
            limit = t0
            best = RayHit(t: t0, point: o + dir * t0, normal: n, solid: s)
        }
        let flat = length(dir.flat)
        let steps = max(1, Int((maxT * flat / (cell * 0.5)).rounded(.up)))
        var last = -1
        for k in 0...steps {
            let t = maxT * Float(k) / Float(steps)
            if t > limit + cell { break }
            let p = o + dir * t
            // Include neighbours a corner-cutting ray could clip.
            let i = cellIndex(p.x), j = cellIndex(p.z), c = i * gridN + j
            if c == last { continue }
            if last >= 0 {
                let li = last / gridN, lj = last % gridN
                if li != i && lj != j {
                    for s in grid[li * gridN + j] where stamp[Int(s)] != id { stamp[Int(s)] = id; test(Int(s)) }
                    for s in grid[i * gridN + lj] where stamp[Int(s)] != id { stamp[Int(s)] = id; test(Int(s)) }
                }
            }
            last = c
            for s in grid[c] where stamp[Int(s)] != id { stamp[Int(s)] = id; test(Int(s)) }
        }
        return best
    }

    /// Height of whatever is directly below `p`.
    func support(below p: Vec3, radius: Float = 0) -> Float {
        var y = floor(p.x, p.z)
        let e = Vec3(radius, 0, radius)
        near(p - e, p + e) { _, b in
            if p.x > b.lo.x - radius && p.x < b.hi.x + radius && p.z > b.lo.z - radius && p.z < b.hi.z + radius
                && b.hi.y <= p.y + 0.3 { y = max(y, b.hi.y) }
        }
        return y
    }

    /// Pushes an upright box-shaped body out of the city. Returns contact normals.
    struct Contact { var ground = false, water = false, wall: Vec3?, ceiling = false, solid = -1 }
    func resolve(_ p: inout Vec3, radius r: Float, half h: Float) -> Contact {
        var c = Contact()
        let e = Vec3(r, h, r)
        for _ in 0..<3 {
            var deepest: Float = 0, push = Vec3.zero, who = -1
            near(p - e, p + e) { i, b in
                let lo = b.lo - e, hi = b.hi + e
                guard p.x > lo.x, p.x < hi.x, p.y > lo.y, p.y < hi.y, p.z > lo.z, p.z < hi.z else { return }
                // Least-penetration axis.
                let d: [(Float, Vec3)] = [
                    (hi.y - p.y, Vec3(0, 1, 0)), (p.x - lo.x, Vec3(-1, 0, 0)), (hi.x - p.x, Vec3(1, 0, 0)),
                    (p.z - lo.z, Vec3(0, 0, -1)), (hi.z - p.z, Vec3(0, 0, 1)), (p.y - lo.y, Vec3(0, -1, 0)),
                ]
                let m = d.min { $0.0 < $1.0 }!
                if m.0 > deepest { deepest = m.0; push = m.1 * m.0; who = i }
            }
            if who < 0 { break }
            p += push
            if push.y > 0 { c.ground = true } else if push.y < 0 { c.ceiling = true } else { c.wall = unit(push); c.solid = who }
        }
        let f = floor(p.x, p.z)
        if p.y - h < f {
            p.y = f + h
            if f == City.waterY { c.water = true } else { c.ground = true }
        }
        return c
    }

    func contains(_ p: Vec3) -> Bool {
        var inside = false
        near(p, p) { _, b in
            if p.x > b.lo.x && p.x < b.hi.x && p.y > b.lo.y && p.y < b.hi.y && p.z > b.lo.z && p.z < b.hi.z { inside = true }
        }
        return inside
    }
}
