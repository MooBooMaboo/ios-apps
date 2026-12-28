import MetalKit
import SwiftUI

@main
struct SliplineApp: App {
    var body: some Scene {
        WindowGroup { GameScreen() }
    }
}

private struct Host<V: UIView>: UIViewRepresentable {
    let make: () -> V
    func makeUIView(context: Context) -> V { make() }
    func updateUIView(_ view: V, context: Context) {}
}

struct GameScreen: View {
    @StateObject private var game = GameSession()

    var body: some View {
        ZStack {
            Host { () -> MTKView in
                let v = MTKView()
                game.attach(v)
                return v
            }
            .ignoresSafeArea()

            if game.phase == .playing {
                Host { game.pad }.ignoresSafeArea()
                HUD(game: game)
            } else {
                Card(game: game)
            }
        }
        .background(Color.black)
        .statusBarHidden()
        .persistentSystemOverlays(.hidden)
        .onAppear { UIApplication.shared.isIdleTimerDisabled = true }
    }
}

private let amber = Color(red: 1, green: 0.62, blue: 0.16)

private struct HUD: View {
    @ObservedObject var game: GameSession

    var body: some View {
        VStack(spacing: 8) {
            HStack(alignment: .top) {
                VStack(alignment: .leading, spacing: 0) {
                    Text("\(game.score)").font(.system(size: 26, weight: .black, design: .rounded))
                    Text("FLOW").font(.system(size: 10, weight: .heavy)).foregroundStyle(amber)
                }
                Spacer()
                HStack(alignment: .firstTextBaseline, spacing: 4) {
                    Text("\(game.speed)").font(.system(size: 22, weight: .black, design: .rounded))
                    Text("km/h").font(.system(size: 10, weight: .heavy)).foregroundStyle(amber)
                }
                Button(action: game.pause) {
                    Image(systemName: "pause.fill").font(.system(size: 17, weight: .bold)).frame(width: 44, height: 36)
                }
                .accessibilityLabel("Pause")
            }
            .monospacedDigit()
            if let t = game.toast {
                Text(t.uppercased()).font(.system(size: 20, weight: .black).italic()).foregroundStyle(amber)
                    .transition(.scale(scale: 1.3).combined(with: .opacity))
                    .id(t)
            }
            Spacer()
            if let h = game.hint {
                Text(h).font(.system(size: 14, weight: .semibold))
                    .padding(.horizontal, 14).padding(.vertical, 7)
                    .background(.black.opacity(0.45), in: Capsule())
            }
        }
        .padding(.vertical, 12)
        .foregroundStyle(.white)
        .shadow(color: .black.opacity(0.45), radius: 3, y: 1)
        .animation(.spring(response: 0.25, dampingFraction: 0.7), value: game.toast)
    }
}

private struct Card: View {
    @ObservedObject var game: GameSession

    var body: some View {
        ZStack(alignment: .bottomLeading) {
            LinearGradient(colors: [.black.opacity(0.75), .clear], startPoint: .bottomLeading, endPoint: .center).ignoresSafeArea()
            VStack(alignment: .leading, spacing: 6) {
                Text("SLIPLINE").font(.system(size: 64, weight: .black).italic()).kerning(-2)
                Text(game.phase == .title ? "Cinder Bay, golden hour. Stay off the ground." : "Paused")
                    .font(.system(size: 17, weight: .semibold)).foregroundStyle(amber)
                Button(action: game.play) {
                    Text(game.phase == .title ? "Play" : "Resume").font(.system(size: 19, weight: .heavy))
                        .frame(width: 170, height: 50).background(amber, in: Capsule()).foregroundStyle(.black)
                }
                .padding(.top, 10)
            }
            .padding(24)
            .foregroundStyle(.white)
        }
    }
}
