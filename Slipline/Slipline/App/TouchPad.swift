import UIKit

/// On-screen controls: a floating stick on the left, action buttons on the right, camera drag everywhere else.
/// Dragging a held button also turns the camera, so one thumb can swing and look.
final class TouchPad: UIView {
    enum Action: CaseIterable { case swing, zip, trick, pull, dive
        var title: String { ["SWING", "ZIP", "TRICK", "PULL", "DIVE"][Action.allCases.firstIndex(of: self)!] }
        var symbol: String {
            ["arrow.up.right", "scope", "arrow.triangle.2.circlepath", "arrow.forward.to.line", "arrow.down.to.line"][Action.allCases.firstIndex(of: self)!]
        }
        var radius: CGFloat { self == .swing ? 50 : 31 }
        /// Offset of the centre from the bottom-right safe corner.
        var place: CGPoint {
            switch self {
            case .swing: return CGPoint(x: -76, y: -76)
            case .dive: return CGPoint(x: -168, y: -46)
            case .pull: return CGPoint(x: -163, y: -121)
            case .trick: return CGPoint(x: -109, y: -172)
            case .zip: return CGPoint(x: -34, y: -174)
            }
        }
    }
    private enum Role { case stick, camera, button(Action) }

    private var roles: [ObjectIdentifier: Role] = [:]
    private var buttons: [Action: ButtonView] = [:]
    private let base = UIView(), knob = UIView()
    private var origin = CGPoint.zero
    private var state = PadInput()
    private static let reach: CGFloat = 56

    var zipReady = false {
        didSet { if zipReady != oldValue { buttons[.zip]?.lit = zipReady } }
    }

    override init(frame: CGRect) {
        super.init(frame: frame)
        isMultipleTouchEnabled = true
        backgroundColor = .clear
        for a in Action.allCases {
            let b = ButtonView(a)
            buttons[a] = b
            addSubview(b)
        }
        buttons[.zip]?.lit = false
        for (v, r, a) in [(base, CGFloat(58), CGFloat(0.12)), (knob, 26, 0.55)] {
            v.bounds = CGRect(x: 0, y: 0, width: r * 2, height: r * 2)
            v.layer.cornerRadius = r
            v.backgroundColor = UIColor(white: 1, alpha: a)
            v.isUserInteractionEnabled = false
            addSubview(v)
        }
        base.layer.borderColor = UIColor(white: 1, alpha: 0.3).cgColor
        base.layer.borderWidth = 1.5
    }
    required init?(coder: NSCoder) { fatalError("not used from a storyboard") }

    override func layoutSubviews() {
        super.layoutSubviews()
        let r = bounds.inset(by: safeAreaInsets)
        for (a, b) in buttons { b.center = CGPoint(x: r.maxX + a.place.x, y: r.maxY + a.place.y) }
        if !roles.values.contains(where: { if case .stick = $0 { return true } else { return false } }) { restStick() }
    }
    private func restStick() {
        let r = bounds.inset(by: safeAreaInsets)
        base.center = CGPoint(x: r.minX + 92, y: r.maxY - 92)
        knob.center = base.center
        base.alpha = 0.6
    }

    func reset() {
        roles.removeAll()
        state = PadInput()
        buttons.values.forEach { $0.down = false }
        restStick()
    }

    /// Current input; presses and look deltas are cleared once read.
    func consume() -> PadInput {
        let s = state
        state.look = .zero
        state.swingPressed = false
        state.zip = false
        state.trick = false
        state.tether = false
        state.dodge = false
        return s
    }

    override func touchesBegan(_ touches: Set<UITouch>, with event: UIEvent?) {
        for t in touches {
            let p = t.location(in: self), id = ObjectIdentifier(t)
            let near = buttons.map { ($0.key, hypot($0.value.center.x - p.x, $0.value.center.y - p.y) - $0.key.radius) }.min { $0.1 < $1.1 }
            if let (a, d) = near, d < 12 {
                roles[id] = .button(a)
                buttons[a]?.down = true
                switch a {
                case .swing: state.swing = true; state.swingPressed = true
                case .zip: state.zip = true
                case .trick: state.trick = true
                case .pull: state.tether = true
                case .dive: state.dodge = true
                }
            } else if p.x < bounds.midX * 0.9 && !roles.values.contains(where: { if case .stick = $0 { return true } else { return false } }) {
                roles[id] = .stick
                origin = p
                base.center = p
                knob.center = p
                base.alpha = 1
            } else {
                roles[id] = .camera
            }
        }
    }

    override func touchesMoved(_ touches: Set<UITouch>, with event: UIEvent?) {
        for t in touches {
            guard let role = roles[ObjectIdentifier(t)] else { continue }
            let p = t.location(in: self), q = t.previousLocation(in: self)
            if case .stick = role {
                var d = CGPoint(x: p.x - origin.x, y: p.y - origin.y)
                let l = hypot(d.x, d.y)
                if l > TouchPad.reach {
                    // The base trails the thumb, so reversing direction is instant.
                    let k = (l - TouchPad.reach) / l
                    origin.x += d.x * k
                    origin.y += d.y * k
                    d = CGPoint(x: d.x * (1 - k), y: d.y * (1 - k))
                    base.center = origin
                }
                knob.center = CGPoint(x: origin.x + d.x, y: origin.y + d.y)
                state.move = l < 6 ? .zero : Vec2(Float(d.x / TouchPad.reach), Float(-d.y / TouchPad.reach))
            } else {
                state.look += Vec2(Float(p.x - q.x) * 0.0068, Float(p.y - q.y) * 0.0052)
            }
        }
    }

    override func touchesEnded(_ touches: Set<UITouch>, with event: UIEvent?) {
        for t in touches {
            switch roles.removeValue(forKey: ObjectIdentifier(t)) {
            case .stick:
                state.move = .zero
                restStick()
            case .button(let a):
                buttons[a]?.down = false
                if a == .swing { state.swing = false }
            default: break
            }
        }
    }
    override func touchesCancelled(_ touches: Set<UITouch>, with event: UIEvent?) { touchesEnded(touches, with: event) }

    private final class ButtonView: UIView {
        var down = false { didSet { refresh() } }
        var lit = true { didSet { refresh() } }

        init(_ a: Action) {
            let r = a.radius
            super.init(frame: CGRect(x: 0, y: 0, width: r * 2, height: r * 2))
            isUserInteractionEnabled = false
            layer.cornerRadius = r
            layer.borderWidth = 1.5
            let icon = UIImageView(image: UIImage(systemName: a.symbol, withConfiguration: UIImage.SymbolConfiguration(pointSize: r * 0.56, weight: .bold)))
            icon.tintColor = .white
            icon.contentMode = .center
            icon.frame = CGRect(x: 0, y: r * 0.32, width: r * 2, height: r * 0.8)
            let label = UILabel(frame: CGRect(x: 0, y: r * 1.18, width: r * 2, height: r * 0.4))
            label.text = a.title
            label.font = .systemFont(ofSize: a == .swing ? 12 : 9, weight: .heavy)
            label.textColor = .white
            label.textAlignment = .center
            addSubview(icon)
            addSubview(label)
            refresh()
        }
        required init?(coder: NSCoder) { fatalError("not used from a storyboard") }

        private func refresh() {
            let amber = UIColor(red: 1, green: 0.62, blue: 0.16, alpha: 1)
            backgroundColor = down ? amber.withAlphaComponent(0.8) : UIColor(red: 0.05, green: 0.09, blue: 0.13, alpha: 0.42)
            layer.borderColor = (down ? amber : UIColor(white: 1, alpha: 0.45)).cgColor
            alpha = lit ? 1 : 0.4
            transform = down ? CGAffineTransform(scaleX: 0.93, y: 0.93) : .identity
        }
    }
}
