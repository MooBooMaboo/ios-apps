// swift-tools-version:5.9
// The app itself is Slipline.xcodeproj. This package only exposes the platform-free
// simulation in Slipline/Core so it can be unit-tested with `swift test` (macOS or Linux).
import PackageDescription

let package = Package(
    name: "SliplineCore",
    products: [.library(name: "SliplineCore", targets: ["SliplineCore"])],
    targets: [
        .target(name: "SliplineCore", path: "Slipline/Core", swiftSettings: [.unsafeFlags(["-O"])]),
        .testTarget(name: "SliplineCoreTests", dependencies: ["SliplineCore"], path: "Tests"),
    ]
)
