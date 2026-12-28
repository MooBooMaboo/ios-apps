import Foundation

/// Drawable city: one vertex buffer split into chunks for frustum culling.
struct CityMesh {
    /// Material ids understood by the static shader, on top of the `Facade` cases.
    enum Material { static let ground: UInt32 = 10, water: UInt32 = 11, leaf: UInt32 = 12, lamp: UInt32 = 13, neon: UInt32 = 14, glassRoof: UInt32 = 15 }
    struct Chunk { var lo: Vec3, hi: Vec3, first: Int, count: Int }

    private(set) var vertices: [StaticVertex] = []
    private(set) var indices: [UInt32] = []
    private(set) var chunks: [Chunk] = []

    init(_ city: City) {
        var rng = RNG(21)
        let span = City.pitch * 2
        func key(_ p: Vec3) -> Int { Int((p.x + 700) / span) * 100 + Int((p.z + 700) / span) }
        var solids: [Int: [Solid]] = [:], lamps: [Int: [Vec3]] = [:], trees: [Int: [(p: Vec3, s: Float)]] = [:], tiles: [Int: [Vec3]] = [:]
        for s in city.solids { solids[key(s.box.center), default: []].append(s) }
        for l in city.lamps { lamps[key(l), default: []].append(l) }
        for t in city.trees { trees[key(t.p), default: []].append(t) }
        for i in 0..<City.blocks {
            for j in 0..<City.blocks {
                let p = Vec3((Float(i) - Float(City.blocks - 1) / 2) * City.pitch, 0, (Float(j) - Float(City.blocks - 1) / 2) * City.pitch)
                tiles[key(p), default: []].append(p)
            }
        }
        for k in Set(solids.keys).union(tiles.keys).sorted() {
            let start = indices.count, v0 = vertices.count
            for p in tiles[k] ?? [] { ground(p) }
            for s in solids[k] ?? [] { solid(s, &rng) }
            for l in lamps[k] ?? [] { lamp(l) }
            for t in trees[k] ?? [] { tree(t.p, t.s, &rng) }
            var lo = Vec3(repeating: .infinity), hi = -lo
            for v in vertices[v0...] {
                let p = Vec3(v.x, v.y, v.z)
                lo = Vec3(min(lo.x, p.x), min(lo.y, p.y), min(lo.z, p.z))
                hi = Vec3(max(hi.x, p.x), max(hi.y, p.y), max(hi.z, p.z))
            }
            chunks.append(Chunk(lo: lo, hi: hi, first: start, count: indices.count - start))
        }
        // The bay, out to the horizon.
        let start = indices.count, s: Float = 4000
        quad(Vec3(-s, City.waterY, s), Vec3(2 * s, 0, 0), Vec3(0, 0, -2 * s), Vec3(0.10, 0.30, 0.36), Material.water, 0)
        chunks.append(Chunk(lo: Vec3(-s, City.waterY, -s), hi: Vec3(s, City.waterY, s), first: start, count: indices.count - start))
    }

    /// Quad from a corner and two edges; faces cross(a, b). u and v are in metres along the edges.
    private mutating func quad(_ o: Vec3, _ a: Vec3, _ b: Vec3, _ c: Vec3, _ mat: UInt32, _ seed: Float) {
        let n = packNormal(unit(cross(a, b))), col = packColor(c, mat), f = UInt32(vertices.count)
        let la = length(a), lb = length(b)
        for (p, u, v) in [(o, Float(0), Float(0)), (o + a, la, 0), (o + a + b, la, lb), (o + b, 0, lb)] {
            vertices.append(StaticVertex(x: p.x, y: p.y, z: p.z, normal: n, color: col, u: u, v: v, seed: seed))
        }
        indices += [f, f + 1, f + 2, f, f + 2, f + 3]
    }

    private mutating func box(_ b: Box, _ c: Vec3, _ mat: UInt32, _ seed: Float = 0, bottom: Bool = false, top: UInt32? = nil, topColor: Vec3? = nil) {
        let s = b.size, x = Vec3(s.x, 0, 0), y = Vec3(0, s.y, 0), z = Vec3(0, 0, s.z)
        quad(Vec3(b.lo.x, b.lo.y, b.hi.z), x, y, c, mat, seed)
        quad(Vec3(b.hi.x, b.lo.y, b.lo.z), -x, y, c, mat, seed)
        quad(b.hi - y, -z, y, c, mat, seed)
        quad(b.lo, z, y, c, mat, seed)
        quad(Vec3(b.lo.x, b.hi.y, b.hi.z), x, -z, topColor ?? c, top ?? mat, seed)
        if bottom { quad(b.lo, x, z, c, mat, seed) }
    }

    private mutating func ground(_ p: Vec3) {
        let h = City.pitch / 2
        let concrete = Vec3(0.62, 0.55, 0.50)
        if City.isWater(p.x, p.z) {
            // Quay walls and walkways either side of the canal.
            for s in [Float(-1), 1] {
                let x = p.x + s * City.canalHalf
                let o = Vec3(x, City.waterY - 1, p.z - s * h)
                quad(o, Vec3(0, 0, s * City.pitch), Vec3(0, -City.waterY + 1, 0), concrete * 0.8, 0, 0)
                quad(Vec3(s > 0 ? x : p.x - h, 0, p.z + h), Vec3(h - City.canalHalf, 0, 0), Vec3(0, 0, -City.pitch), concrete, Material.ground, 1)
            }
            return
        }
        quad(Vec3(p.x - h, 0, p.z + h), Vec3(City.pitch, 0, 0), Vec3(0, 0, -City.pitch), concrete, Material.ground, 0)
        // Outer promenade and sea wall.
        let e = City.half, w: Float = 14
        for s in [Float(-1), 1] {
            if abs(p.x + s * h - s * e) < 1 {
                quad(Vec3(s > 0 ? e : -e - w, 0, p.z + h), Vec3(w, 0, 0), Vec3(0, 0, -City.pitch), concrete, Material.ground, 1)
                quad(Vec3(s * (e + w), City.waterY - 1, p.z + s * h), Vec3(0, 0, -s * City.pitch), Vec3(0, 4, 0), concrete * 0.8, 0, 0)
            }
            if abs(p.z + s * h - s * e) < 1 {
                quad(Vec3(p.x - h, 0, s > 0 ? e + w : -e), Vec3(City.pitch, 0, 0), Vec3(0, 0, -w), concrete, Material.ground, 1)
                quad(Vec3(p.x - s * h, City.waterY - 1, s * (e + w)), Vec3(s * City.pitch, 0, 0), Vec3(0, 4, 0), concrete * 0.8, 0, 0)
            }
        }
    }

    private mutating func solid(_ s: Solid, _ r: inout RNG) {
        if s.facade == .car { car(s); return }
        let b = s.box, mat = UInt32(s.facade.rawValue)
        let roofTint = lerp(s.tint, Vec3(0.46, 0.42, 0.42), 0.6)
        box(b, s.tint, mat, s.seed, bottom: b.lo.y > 0.5 && !s.roof, top: 0, topColor: roofTint)
        guard s.roof else { return }
        let w = b.size.x, d = b.size.z, y = b.hi.y, trim = s.tint * 0.82
        // Overhanging cornice reads as a clean ledge line from the air.
        let t: Float = 0.35, h: Float = 0.5
        for e in [Box(Vec3(b.lo.x - t, y - h, b.lo.z - t), Vec3(b.hi.x + t, y + 0.02, b.lo.z)),
                  Box(Vec3(b.lo.x - t, y - h, b.hi.z), Vec3(b.hi.x + t, y + 0.02, b.hi.z + t)),
                  Box(Vec3(b.lo.x - t, y - h, b.lo.z), Vec3(b.lo.x, y + 0.02, b.hi.z)),
                  Box(Vec3(b.hi.x, y - h, b.lo.z), Vec3(b.hi.x + t, y + 0.02, b.hi.z))] { box(e, trim, 0, bottom: true) }
        // Clutter hugs the centre so ledges stay clear to land on.
        guard min(w, d) > 9 else { return }
        for _ in 0..<(2 + r.int(3)) {
            let x = b.center.x + r.range(-0.3, 0.3) * w, z = b.center.z + r.range(-0.3, 0.3) * d
            switch r.int(5) {
            case 0: // water tank on legs
                let c = Vec3(0.62, 0.36, 0.26)
                cylinder(Vec3(x, y + 1.4, z), 1.5, 2.6, c)
                cone(Vec3(x, y + 4.0, z), 1.7, 1.1, c * 0.8)
                for q in [Vec3(-0.9, 0, -0.9), Vec3(0.9, 0, -0.9), Vec3(-0.9, 0, 0.9), Vec3(0.9, 0, 0.9)] {
                    box(Box(x: x + q.x, z: z + q.z, y: y, w: 0.16, d: 0.16, h: 1.4), Vec3(0.3, 0.3, 0.33), 0)
                }
            case 1: // rooftop greenhouse
                box(Box(x: x, z: z, y: y, w: 5, d: 3.4, h: 2.2), Vec3(0.45, 0.72, 0.62), Material.glassRoof)
            case 2: // wind turbine
                box(Box(x: x, z: z, y: y, w: 0.18, d: 0.18, h: 5), Vec3(0.85, 0.84, 0.8), 0)
                for a in 0..<3 {
                    let q = heading(Float(a) * 2.094) * 0.8
                    box(Box(x: x + q.x, z: z + q.z, y: y + 2.6, w: 0.3, d: 0.3, h: 2.3), Vec3(0.92, 0.9, 0.86), 0, bottom: true)
                }
            default: // plant room
                box(Box(x: x, z: z, y: y, w: r.range(1.5, 3.4), d: r.range(1.5, 3.4), h: r.range(1, 2)), Vec3(0.62, 0.6, 0.58), 0)
            }
        }
        // Vertical light blades on some mid-rises.
        if b.lo.y < 1 && y > 18 && r.chance(0.35) {
            let c = r.chance(0.5) ? Vec3(1, 0.55, 0.2) : Vec3(0.25, 0.9, 0.85), len = r.range(6, 11)
            box(Box(x: b.hi.x + 0.5, z: b.center.z + r.range(-0.3, 0.3) * d, y: y - len - 3, w: 1, d: 0.25, h: len), c, Material.neon, r.unit(), bottom: true)
        }
    }

    private mutating func car(_ s: Solid) {
        let b = s.box, c = b.center, long = b.size.x > b.size.z
        func part(_ along: Float, _ y: Float, _ l: Float, _ w: Float, _ h: Float, _ col: Vec3, _ m: UInt32) {
            box(long ? Box(x: c.x + along, z: c.z, y: y, w: l, d: w, h: h) : Box(x: c.x, z: c.z + along, y: y, w: w, d: l, h: h), col, m)
        }
        part(0, 0.28, 4.4, 1.85, 0.55, s.tint, 6)
        part(-0.2, 0.83, 2.3, 1.6, 0.52, Vec3(0.12, 0.15, 0.2), 6)
        part(0, 0, 3.9, 1.7, 0.3, Vec3(0.08, 0.08, 0.09), 0)
        part(2.18, 0.5, 0.08, 1.5, 0.12, Vec3(1, 0.9, 0.7), Material.lamp)
        part(-2.18, 0.5, 0.08, 1.5, 0.12, Vec3(1, 0.2, 0.12), Material.lamp)
    }

    private mutating func lamp(_ p: Vec3) {
        box(Box(x: p.x, z: p.z, y: 0, w: 0.14, d: 0.14, h: 5.2), Vec3(0.2, 0.24, 0.28), 0)
        box(Box(x: p.x, z: p.z, y: 5.2, w: 0.7, d: 0.7, h: 0.18), Vec3(1, 0.8, 0.5), Material.lamp, bottom: true)
    }

    private mutating func tree(_ p: Vec3, _ s: Float, _ r: inout RNG) {
        box(Box(x: p.x, z: p.z, y: 0, w: 0.28 * s, d: 0.28 * s, h: 2.6 * s), Vec3(0.34, 0.24, 0.2), 0)
        for _ in 0..<4 {
            let c = p + Vec3(r.range(-0.9, 0.9), r.range(2.8, 4.4), r.range(-0.9, 0.9)) * s
            sphere(c, r.range(0.9, 1.5) * s, lerp(Vec3(0.75, 0.42, 0.16), Vec3(0.32, 0.46, 0.26), r.unit()))
        }
    }

    private mutating func smooth(_ p: Vec3, _ n: Vec3, _ c: UInt32) {
        vertices.append(StaticVertex(x: p.x, y: p.y, z: p.z, normal: packNormal(n), color: c, u: 0, v: 0, seed: 0))
    }
    private mutating func sphere(_ c: Vec3, _ r: Float, _ col: Vec3) {
        let f = UInt32(vertices.count), a = 8, b = 5, pc = packColor(col, Material.leaf)
        for j in 0...b {
            for i in 0...a {
                let t = Float(j) / Float(b) * .pi, q = Float(i) / Float(a) * 2 * .pi
                let n = Vec3(sinf(t) * sinf(q), cosf(t), sinf(t) * cosf(q))
                smooth(c + n * r, n, pc)
            }
        }
        for j in 0..<b {
            for i in 0..<a {
                let k = f + UInt32(j * (a + 1) + i), l = k + UInt32(a + 1)
                indices += [k, l, k + 1, k + 1, l, l + 1]
            }
        }
    }
    private mutating func cylinder(_ p: Vec3, _ r: Float, _ h: Float, _ c: Vec3) {
        let f = UInt32(vertices.count), n = 12, pc = packColor(c, 0)
        for i in 0...n {
            let d = heading(Float(i) / Float(n) * 2 * .pi)
            smooth(p + d * r, d, pc)
            smooth(p + d * r + Vec3(0, h, 0), d, pc)
        }
        for i in 0..<UInt32(n) { indices += [f + i * 2, f + i * 2 + 2, f + i * 2 + 1, f + i * 2 + 1, f + i * 2 + 2, f + i * 2 + 3] }
    }
    private mutating func cone(_ p: Vec3, _ r: Float, _ h: Float, _ c: Vec3) {
        let f = UInt32(vertices.count), n = 12, pc = packColor(c, 0)
        for i in 0...n {
            let d = heading(Float(i) / Float(n) * 2 * .pi), m = unit(d * h + worldUp * r)
            smooth(p + d * r, m, pc)
            smooth(p + Vec3(0, h, 0), m, pc)
        }
        for i in 0..<UInt32(n) { indices += [f + i * 2, f + i * 2 + 2, f + i * 2 + 1] }
    }
}
