import SwiftUI

/// Design tokens copied from the website's `@theme` block (`frontend/src/index.css`).
/// Keep the names and hex values identical so the app and the site stay visually in step.
enum Theme {
    enum Colour {
        static let parchment = Color(hex: 0xE9DFCA)
        static let cream = Color(hex: 0xFBF7EE)
        static let cream2 = Color(hex: 0xF6F0E4)
        static let cream3 = Color(hex: 0xFFFDF8)

        static let navy = Color(hex: 0x0D2430)
        static let navy2 = Color(hex: 0x0F2C38)
        static let navy3 = Color(hex: 0x12333D)
        static let navyEdge = Color(hex: 0x0B232C)

        static let ink = Color(hex: 0x16282F)
        static let ink2 = Color(hex: 0x28383E)
        static let slate = Color(hex: 0x54636A)
        static let slate2 = Color(hex: 0x5B6B6E)

        static let rust = Color(hex: 0xD8452A)
        static let teal = Color(hex: 0x2F7D8F)
        static let tealDeep = Color(hex: 0x1A5566)
        static let mist = Color(hex: 0x7FA2A4)
        static let sand = Color(hex: 0x8A7A5C)

        static let line = Color(hex: 0xDDD0B6)
        static let line2 = Color(hex: 0xD6C9AE)
        static let line3 = Color(hex: 0xECE1C8)

        static let eyebrow = Color(hex: 0x7A6A4C)

        // One-off colours the website uses for the alive/dead toggle and error messages.
        static let alive = Color(hex: 0x1C6B4A)
        static let dead = Color(hex: 0xB8371F)
        static let errorText = Color(hex: 0xC0392B)
        static let errorBannerText = Color(hex: 0x9C3A24)
        static let errorBannerFill = Color(hex: 0xFBEAE5)
        static let errorBannerBorder = Color(hex: 0xE0B4A8)
    }

    /// Public Sans, Spectral and IBM Plex Mono, as on the website. If the font files are not
    /// bundled, `Font.custom` quietly falls back to the system font, so the app still works.
    enum Typography {
        static func sans(_ size: CGFloat, weight: Font.Weight = .regular, relativeTo style: Font.TextStyle = .body) -> Font {
            .custom("Public Sans", size: size, relativeTo: style).weight(weight)
        }

        static func serif(_ size: CGFloat, weight: Font.Weight = .semibold, relativeTo style: Font.TextStyle = .title) -> Font {
            .custom("Spectral", size: size, relativeTo: style).weight(weight)
        }

        static func mono(_ size: CGFloat, weight: Font.Weight = .regular, relativeTo style: Font.TextStyle = .body) -> Font {
            .custom("IBM Plex Mono", size: size, relativeTo: style).weight(weight)
        }
    }
}

extension Color {
    init(hex: UInt32) {
        self.init(
            .sRGB,
            red: Double((hex >> 16) & 0xFF) / 255,
            green: Double((hex >> 8) & 0xFF) / 255,
            blue: Double(hex & 0xFF) / 255,
            opacity: 1)
    }
}
