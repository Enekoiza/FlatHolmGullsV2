import SwiftUI

/// Small pill showing where a queued sighting is.
struct StatusChip: View {
    let state: PendingSighting.State
    let isOnline: Bool

    var body: some View {
        Text(title.uppercased())
            .font(Theme.Typography.sans(10.5, weight: .bold, relativeTo: .caption2))
            .tracking(0.5)
            .foregroundStyle(.white)
            .padding(.horizontal, 8)
            .padding(.vertical, 3)
            .background(colour, in: Capsule())
    }

    private var title: String {
        switch state {
        case .pending: isOnline ? "Waiting" : "Waiting for connection"
        case .uploading: isOnline ? "Uploading" : "Waiting for connection"
        case .needsAttention: "Needs attention"
        case .submitted: "Submitted"
        }
    }

    private var colour: Color {
        switch state {
        case .pending: Theme.Colour.sand
        case .uploading: Theme.Colour.teal
        case .needsAttention: Theme.Colour.rust
        case .submitted: Theme.Colour.alive
        }
    }
}

struct MessageBanner: View {
    enum Tone { case info, success, error }

    let tone: Tone
    let message: String

    var body: some View {
        Text(message)
            .font(Theme.Typography.sans(13.5, relativeTo: .footnote))
            .foregroundStyle(foreground)
            .frame(maxWidth: .infinity, alignment: .leading)
            .padding(12)
            .background(fill, in: RoundedRectangle(cornerRadius: 10))
            .overlay(RoundedRectangle(cornerRadius: 10).stroke(border, lineWidth: 1))
    }

    private var foreground: Color {
        switch tone {
        case .info: Theme.Colour.slate
        case .success: Theme.Colour.alive
        case .error: Theme.Colour.errorBannerText
        }
    }

    private var fill: Color {
        switch tone {
        case .info: Theme.Colour.cream3
        case .success: Theme.Colour.alive.opacity(0.08)
        case .error: Theme.Colour.errorBannerFill
        }
    }

    private var border: Color {
        switch tone {
        case .info: Theme.Colour.line
        case .success: Theme.Colour.alive.opacity(0.3)
        case .error: Theme.Colour.errorBannerBorder
        }
    }
}

/// The two-way Alive / Dead control from the website's form.
struct ConditionPicker: View {
    @Binding var selection: String

    var body: some View {
        HStack(spacing: 4) {
            ForEach(["Alive", "Dead"], id: \.self) { option in
                let isActive = selection == option
                Button {
                    selection = option
                } label: {
                    Text(option)
                        .font(Theme.Typography.sans(13.5, weight: .semibold))
                        .padding(.horizontal, 20)
                        .padding(.vertical, 8)
                        .foregroundStyle(isActive ? Color.white : Theme.Colour.slate)
                        .background(
                            isActive ? (option == "Alive" ? Theme.Colour.alive : Theme.Colour.dead) : Color.clear,
                            in: RoundedRectangle(cornerRadius: 7))
                }
                .buttonStyle(.plain)
                .accessibilityAddTraits(isActive ? .isSelected : [])
            }
        }
        .padding(4)
        .background(Color.white, in: RoundedRectangle(cornerRadius: 10))
        .overlay(RoundedRectangle(cornerRadius: 10).stroke(Theme.Colour.line2, lineWidth: 1))
    }
}
