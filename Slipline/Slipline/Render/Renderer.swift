import MetalKit

/// Draws a `World`: shadow map, 4x MSAA HDR scene, bloom, tone-map.
final class Renderer {
    struct Uniforms {
        var viewProj = Mat4(), shadow = Mat4(), viewToWorld = Mat4()
        var eye = Vec4.zero, screen = Vec4.zero
    }
    private struct Skin { let vertices: MTLBuffer, indices: MTLBuffer, count: Int }
    private struct Frame { let uniforms: MTLBuffer, bones: MTLBuffer, fx: MTLBuffer }

    private static let inFlight = 3, maxCharacters = 16, maxFX = 18_000, shadowSize = 2048
    private static let sun = Vec3(0.5698, 0.4559, 0.6838)
    /// The scene is rendered at most this many pixels tall, then scaled to the screen.
    private static let maxSceneHeight = 1000

    let device: MTLDevice
    private let queue: MTLCommandQueue
    private let frames: [Frame]
    private let gate = DispatchSemaphore(value: Renderer.inFlight)
    private var frameIndex = 0

    private let city: CityMesh
    private let cityVertices: MTLBuffer, cityIndices: MTLBuffer
    private let heroSkin: Skin
    private let enemySkins: [Skin]
    private var fx = FXBuilder()
    private let fastest: Int
    private let load = GPULoad()

    private let staticPipe, staticShadowPipe, skinPipe, skinShadowPipe, skyPipe, fxPipe, blurPipe, finalPipe: MTLRenderPipelineState
    private let depthWrite, depthRead, depthSky: MTLDepthStencilState
    private let shadowMap: MTLTexture
    private var msaaColor, msaaDepth, scene, bloomA, bloomB: MTLTexture?

    init?(view: MTKView, city source: City) {
        guard let device = MTLCreateSystemDefaultDevice(), let queue = device.makeCommandQueue(), let lib = device.makeDefaultLibrary() else { return nil }
        self.device = device
        self.queue = queue
        view.device = device
        view.colorPixelFormat = .bgra8Unorm
        view.depthStencilPixelFormat = .invalid
        view.framebufferOnly = true
        // As fast as the screen goes; `pace` backs off if the phone cannot hold it.
        fastest = UIScreen.main.maximumFramesPerSecond
        view.preferredFramesPerSecond = fastest

        func upload<T>(_ a: [T]) -> MTLBuffer? {
            a.withUnsafeBytes { device.makeBuffer(bytes: $0.baseAddress!, length: $0.count, options: .storageModeShared) }
        }
        func skin(_ m: SkinMesh) -> Skin? {
            guard let v = upload(m.vertices), let i = upload(m.indices) else { return nil }
            return Skin(vertices: v, indices: i, count: m.indices.count)
        }
        city = CityMesh(source)
        guard let cv = upload(city.vertices), let ci = upload(city.indices), let hero = skin(.hero()) else { return nil }
        cityVertices = cv
        cityIndices = ci
        heroSkin = hero
        enemySkins = EnemyKind.allCases.compactMap { skin(.enemy($0)) }

        var frames: [Frame] = []
        for _ in 0..<Renderer.inFlight {
            guard let u = device.makeBuffer(length: MemoryLayout<Uniforms>.stride, options: .storageModeShared),
                  let b = device.makeBuffer(length: MemoryLayout<Mat4>.stride * Bone.count * Renderer.maxCharacters, options: .storageModeShared),
                  let f = device.makeBuffer(length: MemoryLayout<FXVertex>.stride * Renderer.maxFX, options: .storageModeShared) else { return nil }
            frames.append(Frame(uniforms: u, bones: b, fx: f))
        }
        self.frames = frames

        enum Target { case shadow, scene, post, screen }
        func pipe(_ v: String, _ f: String?, _ t: Target, blend: Bool = false) throws -> MTLRenderPipelineState {
            let d = MTLRenderPipelineDescriptor()
            d.vertexFunction = lib.makeFunction(name: v)
            d.fragmentFunction = f.flatMap { lib.makeFunction(name: $0) }
            switch t {
            case .shadow: d.depthAttachmentPixelFormat = .depth32Float
            case .scene:
                d.colorAttachments[0].pixelFormat = .rgba16Float
                d.depthAttachmentPixelFormat = .depth32Float
                d.rasterSampleCount = 4
            case .post: d.colorAttachments[0].pixelFormat = .rgba16Float
            case .screen: d.colorAttachments[0].pixelFormat = .bgra8Unorm
            }
            if blend, let c = d.colorAttachments[0] {
                c.isBlendingEnabled = true
                c.sourceRGBBlendFactor = .one
                c.sourceAlphaBlendFactor = .one
                c.destinationRGBBlendFactor = .oneMinusSourceAlpha
                c.destinationAlphaBlendFactor = .oneMinusSourceAlpha
            }
            return try device.makeRenderPipelineState(descriptor: d)
        }
        do {
            staticPipe = try pipe("staticVertex", "staticFragment", .scene)
            staticShadowPipe = try pipe("staticShadow", nil, .shadow)
            skinPipe = try pipe("skinVertex", "skinFragment", .scene)
            skinShadowPipe = try pipe("skinShadow", nil, .shadow)
            skyPipe = try pipe("skyVertex", "skyFragment", .scene)
            fxPipe = try pipe("fxVertex", "fxFragment", .scene, blend: true)
            blurPipe = try pipe("quadVertex", "blurFragment", .post)
            finalPipe = try pipe("quadVertex", "finalFragment", .screen)
        } catch {
            NSLog("Slipline: pipeline creation failed: \(error)")
            return nil
        }
        func depth(_ f: MTLCompareFunction, write: Bool) -> MTLDepthStencilState? {
            let d = MTLDepthStencilDescriptor()
            d.depthCompareFunction = f
            d.isDepthWriteEnabled = write
            return device.makeDepthStencilState(descriptor: d)
        }
        let sd = MTLTextureDescriptor.texture2DDescriptor(pixelFormat: .depth32Float, width: Renderer.shadowSize, height: Renderer.shadowSize, mipmapped: false)
        sd.usage = [.renderTarget, .shaderRead]
        sd.storageMode = .private
        guard let w = depth(.less, write: true), let r = depth(.less, write: false), let s = depth(.lessEqual, write: false),
              let sm = device.makeTexture(descriptor: sd) else { return nil }
        depthWrite = w
        depthRead = r
        depthSky = s
        shadowMap = sm
    }

    private func resize(_ width: Int, _ height: Int) {
        if let s = scene, s.width == width, s.height == height { return }
        func make(_ f: MTLPixelFormat, _ w: Int, _ h: Int, samples: Int = 1) -> MTLTexture? {
            let d = MTLTextureDescriptor.texture2DDescriptor(pixelFormat: f, width: max(1, w), height: max(1, h), mipmapped: false)
            d.usage = samples > 1 ? .renderTarget : [.renderTarget, .shaderRead]
            d.storageMode = .private
            if samples > 1 {
                d.textureType = .type2DMultisample
                d.sampleCount = samples
                #if !targetEnvironment(simulator)
                d.storageMode = .memoryless // lives only in tile memory
                #endif
            }
            return device.makeTexture(descriptor: d)
        }
        msaaColor = make(.rgba16Float, width, height, samples: 4)
        msaaDepth = make(.depth32Float, width, height, samples: 4)
        scene = make(.rgba16Float, width, height)
        bloomA = make(.rgba16Float, width / 4, height / 4)
        bloomB = make(.rgba16Float, width / 4, height / 4)
    }

    func draw(_ world: World, in view: MTKView) {
        let size = view.drawableSize
        guard size.width > 1, size.height > 1 else { return }
        let k = min(1, CGFloat(Renderer.maxSceneHeight) / size.height)
        resize(Int(size.width * k), Int(size.height * k))
        guard let msaaColor, let msaaDepth, let scene, let bloomA, let bloomB else { return }

        gate.wait()
        guard let cmd = queue.makeCommandBuffer() else { gate.signal(); return }
        cmd.addCompletedHandler { [gate, load] c in
            load.add(c.gpuEndTime - c.gpuStartTime)
            gate.signal()
        }
        pace(view)
        frameIndex = (frameIndex + 1) % Renderer.inFlight
        let f = frames[frameIndex]

        // MARK: Per-frame data
        let cam = world.camera, aspect = Float(size.width / size.height)
        let v = cam.view()
        var u = Uniforms()
        u.viewProj = Mat4.perspective(fovY: cam.fov, aspect: aspect, near: 0.12, far: 2600) * v
        u.viewToWorld = Mat4(c0: Vec4(v.c0.x, v.c1.x, v.c2.x, 0), c1: Vec4(v.c0.y, v.c1.y, v.c2.y, 0), c2: Vec4(v.c0.z, v.c1.z, v.c2.z, 0))
        u.shadow = shadowMatrix(world.player.pos)
        u.eye = Vec4(cam.eye, world.clock)
        let th = tanf(cam.fov / 2)
        u.screen = Vec4(th * aspect, th, saturate((world.player.speed - 18) / 30), 0)
        f.uniforms.contents().copyMemory(from: &u, byteCount: MemoryLayout<Uniforms>.stride)

        var cast: [(skin: Skin, matrices: [Mat4], tint: Vec4)] = [(heroSkin, world.hero.matrices, .zero)]
        for (e, a) in zip(world.enemies, world.enemyAnimators) where cast.count < Renderer.maxCharacters && e.kind.rawValue < enemySkins.count {
            cast.append((enemySkins[e.kind.rawValue], a.matrices, Vec4(e.flash * 0.6, e.fade, 0, 0)))
        }
        cast.removeAll { $0.matrices.count != Bone.count }
        let stride = MemoryLayout<Mat4>.stride * Bone.count
        for (i, c) in cast.enumerated() {
            c.matrices.withUnsafeBytes { f.bones.contents().advanced(by: i * stride).copyMemory(from: $0.baseAddress!, byteCount: stride) }
        }
        let sprites = fx.build(world)
        let fxCount = min(sprites.count, Renderer.maxFX) / 6 * 6
        if fxCount > 0 {
            sprites.withUnsafeBytes { f.fx.contents().copyMemory(from: $0.baseAddress!, byteCount: fxCount * MemoryLayout<FXVertex>.stride) }
        }

        func drawCity(_ e: MTLRenderCommandEncoder, _ m: Mat4) {
            e.setVertexBuffer(cityVertices, offset: 0, index: 0)
            for c in city.chunks where Renderer.visible(c, m) {
                e.drawIndexedPrimitives(type: .triangle, indexCount: c.count, indexType: .uint32, indexBuffer: cityIndices, indexBufferOffset: c.first * 4)
            }
        }
        func drawCast(_ e: MTLRenderCommandEncoder) {
            for (i, c) in cast.enumerated() {
                var tint = c.tint
                e.setVertexBuffer(c.skin.vertices, offset: 0, index: 0)
                e.setVertexBuffer(f.bones, offset: i * stride, index: 2)
                e.setFragmentBytes(&tint, length: MemoryLayout<Vec4>.stride, index: 3)
                e.drawIndexedPrimitives(type: .triangle, indexCount: c.skin.count, indexType: .uint32, indexBuffer: c.skin.indices, indexBufferOffset: 0)
            }
        }

        // MARK: Shadow
        let sp = MTLRenderPassDescriptor()
        sp.depthAttachment.texture = shadowMap
        sp.depthAttachment.loadAction = .clear
        sp.depthAttachment.storeAction = .store
        sp.depthAttachment.clearDepth = 1
        if let e = cmd.makeRenderCommandEncoder(descriptor: sp) {
            e.setFrontFacing(.counterClockwise)
            e.setCullMode(.back)
            e.setDepthBias(1.5, slopeScale: 3, clamp: 0.01)
            e.setDepthClipMode(.clamp)
            e.setDepthStencilState(depthWrite)
            e.setVertexBuffer(f.uniforms, offset: 0, index: 1)
            e.setRenderPipelineState(staticShadowPipe)
            drawCity(e, u.shadow)
            e.setRenderPipelineState(skinShadowPipe)
            drawCast(e)
            e.endEncoding()
        }

        // MARK: Scene
        let mp = MTLRenderPassDescriptor()
        mp.colorAttachments[0].texture = msaaColor
        mp.colorAttachments[0].resolveTexture = scene
        mp.colorAttachments[0].loadAction = .clear
        mp.colorAttachments[0].storeAction = .multisampleResolve
        mp.depthAttachment.texture = msaaDepth
        mp.depthAttachment.loadAction = .clear
        mp.depthAttachment.storeAction = .dontCare
        mp.depthAttachment.clearDepth = 1
        if let e = cmd.makeRenderCommandEncoder(descriptor: mp) {
            e.setFrontFacing(.counterClockwise)
            e.setCullMode(.back)
            e.setVertexBuffer(f.uniforms, offset: 0, index: 1)
            e.setFragmentBuffer(f.uniforms, offset: 0, index: 1)
            e.setFragmentTexture(shadowMap, index: 0)
            e.setDepthStencilState(depthWrite)
            e.setRenderPipelineState(skinPipe)
            drawCast(e)
            e.setRenderPipelineState(staticPipe)
            drawCity(e, u.viewProj)
            e.setCullMode(.none)
            e.setDepthStencilState(depthSky)
            e.setRenderPipelineState(skyPipe)
            e.drawPrimitives(type: .triangle, vertexStart: 0, vertexCount: 3)
            if fxCount > 0 {
                e.setDepthStencilState(depthRead)
                e.setRenderPipelineState(fxPipe)
                e.setVertexBuffer(f.fx, offset: 0, index: 0)
                e.drawPrimitives(type: .triangle, vertexStart: 0, vertexCount: fxCount)
            }
            e.endEncoding()
        }

        // MARK: Bloom and output
        func full(_ target: MTLTexture, _ pipe: MTLRenderPipelineState, _ setup: (MTLRenderCommandEncoder) -> Void) {
            let d = MTLRenderPassDescriptor()
            d.colorAttachments[0].texture = target
            d.colorAttachments[0].loadAction = .dontCare
            d.colorAttachments[0].storeAction = .store
            guard let e = cmd.makeRenderCommandEncoder(descriptor: d) else { return }
            e.setRenderPipelineState(pipe)
            setup(e)
            e.drawPrimitives(type: .triangle, vertexStart: 0, vertexCount: 3)
            e.endEncoding()
        }
        for (src, dst, s) in [(scene, bloomA, Vec4(4 / Float(scene.width), 0, 1.5, 0)), (bloomA, bloomB, Vec4(0, 4 / Float(scene.height), 0, 0))] {
            full(dst, blurPipe) { e in
                var step = s
                e.setFragmentBytes(&step, length: MemoryLayout<Vec4>.stride, index: 0)
                e.setFragmentTexture(src, index: 0)
            }
        }
        if let drawable = view.currentDrawable {
            full(drawable.texture, finalPipe) { e in
                e.setFragmentBuffer(f.uniforms, offset: 0, index: 1)
                e.setFragmentTexture(scene, index: 0)
                e.setFragmentTexture(bloomB, index: 1)
            }
            cmd.present(drawable)
        }
        cmd.commit()
    }

    /// An even 60 looks smoother than an uneven 120, so drop once the GPU is close to its budget or the phone is hot.
    private func pace(_ view: MTKView) {
        guard fastest > 60, view.preferredFramesPerSecond > 60 else { return }
        let hot = ProcessInfo.processInfo.thermalState.rawValue >= ProcessInfo.ThermalState.serious.rawValue
        if hot || ProcessInfo.processInfo.isLowPowerModeEnabled || load.average > 0.0068 { view.preferredFramesPerSecond = 60 }
    }

    /// Sun's-eye orthographic view around the hero, snapped to whole texels so shadows do not crawl.
    private func shadowMatrix(_ focus: Vec3) -> Mat4 {
        let half: Float = 80, range: Float = 260, s = Renderer.sun
        let x = unit(cross(worldUp, s)), y = cross(s, x), texel = 2 * half / Float(Renderer.shadowSize)
        let c = x * ((dot(x, focus) / texel).rounded() * texel) + y * ((dot(y, focus) / texel).rounded() * texel) + s * dot(s, focus)
        return Mat4.ortho(half: half, near: 0, far: 2 * range) * Mat4.view(eye: c + s * range, forward: -s, up: worldUp)
    }

    /// Conservative box-against-clip-volume test.
    private static func visible(_ c: CityMesh.Chunk, _ m: Mat4) -> Bool {
        var out = [0, 0, 0, 0, 0]
        for i in 0..<8 {
            let p = m * Vec4(i & 1 == 0 ? c.lo.x : c.hi.x, i & 2 == 0 ? c.lo.y : c.hi.y, i & 4 == 0 ? c.lo.z : c.hi.z, 1)
            if p.x < -p.w { out[0] += 1 }
            if p.x > p.w { out[1] += 1 }
            if p.y < -p.w { out[2] += 1 }
            if p.y > p.w { out[3] += 1 }
            if p.z > p.w { out[4] += 1 }
        }
        return !out.contains(8)
    }
}

/// Running average of GPU time per frame. Written from Metal's completion thread.
private final class GPULoad {
    private let lock = NSLock()
    private var value = 0.0, count = 0
    func add(_ t: CFTimeInterval) {
        lock.lock(); defer { lock.unlock() }
        count += 1
        if count > 30 { value += (t - value) * 0.02 } // the first frames include warm-up
    }
    var average: Double { lock.lock(); defer { lock.unlock() }; return value }
}
