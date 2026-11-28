import SwiftUI

/// Small uppercase field label, like `LABEL` in the website's `RecordPage.tsx`.
struct FieldLabel: View {
    let text: String
    var required = false

    var body: some View {
        HStack(spacing: 3) {
            Text(text.uppercased())
                .font(Theme.Typography.sans(11.5, weight: .bold, relativeTo: .caption))
                .tracking(0.6)
                .foregroundStyle(Theme.Colour.slate2)
            if required {
                Text("*")
                    .font(Theme.Typography.sans(12, weight: .bold, relativeTo: .caption))
                    .foregroundStyle(Theme.Colour.rust)
            }
        }
        .accessibilityElement(children: .combine)
    }
}

struct FieldError: View {
    let message: String?

    var body: some View {
        if let message {
            Text(message)
                .font(Theme.Typography.sans(12.5, relativeTo: .footnote))
                .foregroundStyle(Theme.Colour.errorText)
                .fixedSize(horizontal: false, vertical: true)
        }
    }
}

extension View {
    /// Text-field chrome: white fill, 1pt warm border, 10pt corners.
    func fhInput(isInvalid: Bool = false) -> some View {
        self
            .font(Theme.Typography.sans(15))
            .foregroundStyle(Theme.Colour.ink)
            .padding(.horizontal, 12)
            .padding(.vertical, 11)
            .background(Color.white, in: RoundedRectangle(cornerRadius: 10))
            .overlay(
                RoundedRectangle(cornerRadius: 10)
                    .stroke(isInvalid ? Theme.Colour.errorText : Theme.Colour.line2, lineWidth: 1))
    }

    /// The cream card used for forms and panels.
    func fhCard(padding: CGFloat = 20) -> some View {
        self
            .padding(padding)
            .background(Theme.Colour.cream, in: RoundedRectangle(cornerRadius: 16))
            .overlay(RoundedRectangle(cornerRadius: 16).stroke(Theme.Colour.line, lineWidth: 1))
            .shadow(color: Color(hex: 0x14262F).opacity(0.07), radius: 11, y: 6)
    }
}

struct PrimaryButtonStyle: ButtonStyle {
    @Environment(\.isEnabled) private var isEnabled

    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(Theme.Typography.sans(15, weight: .semibold))
            .foregroundStyle(.white)
            .padding(.horizontal, 24)
            .padding(.vertical, 13)
            .frame(maxWidth: .infinity)
            .background(Theme.Colour.rust, in: RoundedRectangle(cornerRadius: 11))
            .shadow(color: Theme.Colour.rust.opacity(0.28), radius: 6, y: 4)
            .opacity(isEnabled ? (configuration.isPressed ? 0.85 : 1) : 0.5)
    }
}

struct SecondaryButtonStyle: ButtonStyle {
    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(Theme.Typography.sans(14, weight: .semibold))
            .foregroundStyle(Theme.Colour.tealDeep)
            .padding(.horizontal, 14)
            .padding(.vertical, 10)
            .background(Theme.Colour.cream3, in: RoundedRectangle(cornerRadius: 10))
            .overlay(RoundedRectangle(cornerRadius: 10).stroke(Theme.Colour.line2, lineWidth: 1))
            .opacity(configuration.isPressed ? 0.7 : 1)
    }
}
