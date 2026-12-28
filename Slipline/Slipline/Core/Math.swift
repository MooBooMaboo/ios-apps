import Foundation

// Conventions: right-handed, +Y up. A character's local forward is +Z, its LEFT is +X.
// Heading (yaw) h points along (sin h, 0, cos h).

typealias Vec2 = SIMD2<Float>
typealias Vec3 = SIMD3<Float>
typealias Vec4 = SIMD4<Float>

@inline(__always) func dot(_ a: Vec3, _ b: Vec3) -> Float { a.x * b.x + a.y * b.y + a.z * b.z }
@inline(__always) func cross(_ a: Vec3, _ b: Vec3) -> Vec3 {
    Vec3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x)
}
@inline(__always) func length(_ a: Vec3) -> Float { dot(a, a).squareRoot() }
@inline(__always) func length(_ a: Vec2) -> Float { (a.x * a.x + a.y * a.y).squareRoot() }
@inline(__always) func distance(_ a: Vec3, _ b: Vec3) -> Float { length(a - b) }
/// Normalises, or returns `fallback` for a near-zero vector.
@inline(__always) func unit(_ a: Vec3, _ fallback: Vec3 = Vec3(0, 0, 1)) -> Vec3 {
    let l = length(a)
    return l > 1e-6 ? a / l : fallback
}
@inline(__always) func lerp(_ a: Float, _ b: Float, _ t: Float) -> Float { a + (b - a) * t }
@inline(__always) func lerp(_ a: Vec3, _ b: Vec3, _ t: Float) -> Vec3 { a + (b - a) * t }
@inline(__always) func clamp(_ x: Float, _ lo: Float, _ hi: Float) -> Float { min(max(x, lo), hi) }
@inline(__always) func saturate(_ x: Float) -> Float { min(max(x, 0), 1) }
func smoothstep(_ a: Float, _ b: Float, _ x: Float) -> Float {
    let t = saturate((x - a) / (b - a))
    return t * t * (3 - 2 * t)
}
/// Frame-rate independent approach factor: `x += (target - x) * damp(rate, dt)`.
@inline(__always) func damp(_ rate: Float, _ dt: Float) -> Float { 1 - expf(-rate * dt) }
func moveToward(_ x: Float, _ target: Float, _ step: Float) -> Float {
    abs(target - x) <= step ? target : x + (target > x ? step : -step)
}
func wrapAngle(_ a: Float) -> Float {
    var r = a.truncatingRemainder(dividingBy: 2 * .pi)
    if r > .pi { r -= 2 * .pi }
    if r < -.pi { r += 2 * .pi }
    return r
}
func heading(_ yaw: Float) -> Vec3 { Vec3(sinf(yaw), 0, cosf(yaw)) }
func yaw(of v: Vec3) -> Float { atan2f(v.x, v.z) }

let degrees: Float = .pi / 180
let worldUp = Vec3(0, 1, 0)

extension SIMD3 where Scalar == Float {
    var flat: Vec3 { Vec3(x, 0, z) }
    var isFinite: Bool { x.isFinite && y.isFinite && z.isFinite }
    func limited(to m: Float) -> Vec3 {
        let l = length(self)
        return l > m ? self * (m / l) : self
    }
}

struct Quat: Equatable {
    var v: Vec4 // x, y, z, w
    static let identity = Quat(v: Vec4(0, 0, 0, 1))

    init(v: Vec4) { self.v = v }
    init(_ angle: Float, _ axis: Vec3) {
        let s = sinf(angle / 2)
        v = Vec4(axis.x * s, axis.y * s, axis.z * s, cosf(angle / 2))
    }
    /// Rotation whose columns are the given orthonormal axes.
    init(x a: Vec3, y b: Vec3, z c: Vec3) {
        let t = a.x + b.y + c.z
        if t > 0 {
            let s = (t + 1).squareRoot() * 2
            v = Vec4((b.z - c.y) / s, (c.x - a.z) / s, (a.y - b.x) / s, s / 4)
        } else if a.x > b.y && a.x > c.z {
            let s = (1 + a.x - b.y - c.z).squareRoot() * 2
            v = Vec4(s / 4, (b.x + a.y) / s, (c.x + a.z) / s, (b.z - c.y) / s)
        } else if b.y > c.z {
            let s = (1 + b.y - a.x - c.z).squareRoot() * 2
            v = Vec4((b.x + a.y) / s, s / 4, (c.y + b.z) / s, (c.x - a.z) / s)
        } else {
            let s = (1 + c.z - a.x - b.y).squareRoot() * 2
            v = Vec4((c.x + a.z) / s, (c.y + b.z) / s, s / 4, (a.y - b.x) / s)
        }
        self = normalized
    }
    /// Faces `forward`, keeping `up` as close as possible.
    init(forward: Vec3, up: Vec3) {
        let f = unit(forward)
        var x = cross(up, f)
        if length(x) < 1e-4 { x = cross(abs(f.y) > 0.9 ? Vec3(0, 0, 1) : worldUp, f) }
        x = unit(x, Vec3(1, 0, 0))
        self.init(x: x, y: cross(f, x), z: f)
    }
    /// Faces the plane perpendicular to `up`, as close to `forward` as possible.
    init(up: Vec3, forward: Vec3) {
        let u = unit(up, worldUp)
        var x = cross(u, forward)
        if length(x) < 1e-4 { x = cross(u, abs(u.y) > 0.9 ? Vec3(0, 0, 1) : worldUp) }
        x = unit(x, Vec3(1, 0, 0))
        self.init(x: x, y: u, z: cross(x, u))
    }

    var normalized: Quat {
        let l = (v * v).sum().squareRoot()
        return l > 1e-8 ? Quat(v: v / l) : .identity
    }
    var inverse: Quat { Quat(v: Vec4(-v.x, -v.y, -v.z, v.w)) }

    static func * (a: Quat, b: Quat) -> Quat {
        let p = a.v, q = b.v
        return Quat(v: Vec4(
            p.w * q.x + p.x * q.w + p.y * q.z - p.z * q.y,
            p.w * q.y - p.x * q.z + p.y * q.w + p.z * q.x,
            p.w * q.z + p.x * q.y - p.y * q.x + p.z * q.w,
            p.w * q.w - p.x * q.x - p.y * q.y - p.z * q.z))
    }
    func act(_ p: Vec3) -> Vec3 {
        let u = Vec3(v.x, v.y, v.z)
        let t = cross(u, p) * 2
        return p + t * v.w + cross(u, t)
    }
    /// Rotation vector (axis * angle) of the shortest equivalent rotation.
    var log: Vec3 {
        let q = v.w < 0 ? -v : v
        let s = (q.x * q.x + q.y * q.y + q.z * q.z).squareRoot()
        guard s > 1e-6 else { return .zero }
        return Vec3(q.x, q.y, q.z) * (2 * atan2f(s, q.w) / s)
    }
    static func exp(_ r: Vec3) -> Quat {
        let a = length(r)
        return a > 1e-6 ? Quat(a, r / a) : .identity
    }
}

func nlerp(_ a: Quat, _ b: Quat, _ t: Float) -> Quat {
    let d = (a.v * b.v).sum()
    return Quat(v: a.v + ((d < 0 ? -b.v : b.v) - a.v) * t).normalized
}
func rx(_ a: Float) -> Quat { Quat(a, Vec3(1, 0, 0)) }
func ry(_ a: Float) -> Quat { Quat(a, Vec3(0, 1, 0)) }
func rz(_ a: Float) -> Quat { Quat(a, Vec3(0, 0, 1)) }

/// Column-major 4x4, layout-compatible with Metal's float4x4.
struct Mat4 {
    var c0 = Vec4(1, 0, 0, 0), c1 = Vec4(0, 1, 0, 0), c2 = Vec4(0, 0, 1, 0), c3 = Vec4(0, 0, 0, 1)

    static func * (a: Mat4, b: Mat4) -> Mat4 { Mat4(c0: a * b.c0, c1: a * b.c1, c2: a * b.c2, c3: a * b.c3) }
    static func * (a: Mat4, b: Vec4) -> Vec4 {
        a.c0 * b.x + a.c1 * b.y + a.c2 * b.z + a.c3 * b.w
    }
    /// Rigid transform with uniform scale.
    static func trs(_ t: Vec3, _ q: Quat, _ s: Float = 1) -> Mat4 {
        let x = q.act(Vec3(s, 0, 0)), y = q.act(Vec3(0, s, 0)), z = q.act(Vec3(0, 0, s))
        return Mat4(c0: Vec4(x, 0), c1: Vec4(y, 0), c2: Vec4(z, 0), c3: Vec4(t, 1))
    }
    /// Looks from `eye` along `forward`. View space looks down -Z.
    static func view(eye: Vec3, forward: Vec3, up: Vec3) -> Mat4 {
        let z = -unit(forward), x = unit(cross(up, z), Vec3(1, 0, 0)), y = cross(z, x)
        return Mat4(c0: Vec4(x.x, y.x, z.x, 0), c1: Vec4(x.y, y.y, z.y, 0), c2: Vec4(x.z, y.z, z.z, 0),
                    c3: Vec4(-dot(x, eye), -dot(y, eye), -dot(z, eye), 1))
    }
    /// Perspective with Metal's 0...1 clip depth.
    static func perspective(fovY: Float, aspect: Float, near: Float, far: Float) -> Mat4 {
        let y = 1 / tanf(fovY / 2)
        return Mat4(c0: Vec4(y / aspect, 0, 0, 0), c1: Vec4(0, y, 0, 0),
                    c2: Vec4(0, 0, far / (near - far), -1), c3: Vec4(0, 0, near * far / (near - far), 0))
    }
    static func ortho(half: Float, near: Float, far: Float) -> Mat4 {
        Mat4(c0: Vec4(1 / half, 0, 0, 0), c1: Vec4(0, 1 / half, 0, 0),
             c2: Vec4(0, 0, 1 / (near - far), 0), c3: Vec4(0, 0, near / (near - far), 1))
    }
}

/// Deterministic generator so the city and the tests are reproducible.
struct RNG {
    var s: UInt64
    init(_ seed: UInt64) { s = seed &* 0x9E37_79B9_7F4A_7C15 ^ 0xD1B5_4A32_D192_ED03 }
    mutating func bits() -> UInt64 {
        s = s &+ 0x9E37_79B9_7F4A_7C15
        var z = s
        z = (z ^ (z >> 30)) &* 0xBF58_476D_1CE4_E5B9
        z = (z ^ (z >> 27)) &* 0x94D0_49BB_1331_11EB
        return z ^ (z >> 31)
    }
    mutating func unit() -> Float { Float(bits() >> 40) / Float(1 << 24) }
    mutating func range(_ a: Float, _ b: Float) -> Float { a + (b - a) * unit() }
    mutating func int(_ n: Int) -> Int { Int(bits() % UInt64(n)) }
    mutating func chance(_ p: Float) -> Bool { unit() < p }
    mutating func direction() -> Vec3 {
        Vec3(range(-1, 1), range(-1, 1), range(-1, 1)).limited(to: 1)
    }
}
