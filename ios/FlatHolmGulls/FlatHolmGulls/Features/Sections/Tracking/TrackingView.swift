import SwiftUI

/// Look up a ringed bird by colour or metal ring, like the website's `TrackingPage`.
struct TrackingView: View {
    private enum Mode: Hashable { case colour, metal }

    @State private var path: [BirdRecord] = []
    @State private var mode: Mode = .colour
    @State private var code = ""
    @State private var error: String?
    @State private var isSearching = false
    @State private var candidates: [BirdRecord] = []

    var body: some View {
        NavigationStack(path: $path) {
            ScrollView {
                VStack(alignment: .leading, spacing: 16) {
                    PageIntro(
                        eyebrow: "Ring tracker", title: "Tracking",
                        description: "Look up a ringed bird and its full sighting history. Search by either its colour ring code or its metal ring code — one or the other.")
                    form
                    if !candidates.isEmpty {
                        candidateList
                    }
                }
                .padding(16)
            }
            .scrollDismissesKeyboard(.interactively)
            .fhScreen("Tracking")
            .navigationDestination(for: BirdRecord.self) { BirdRecordView(record: $0) }
        }
    }

    private var form: some View {
        VStack(alignment: .leading, spacing: 12) {
            Picker("Search by", selection: $mode) {
                Text("Colour ring code").tag(Mode.colour)
                Text("Metal ring code").tag(Mode.metal)
            }
            .pickerStyle(.segmented)

            FieldLabel(text: mode == .colour ? "Colour ring code" : "Metal ring code")
            TextField(mode == .colour ? "e.g. F:J64, F:654 or 6JK" : "e.g. GBT·FH12345", text: $code)
                .textInputAutocapitalization(.characters)
                .autocorrectionDisabled()
                .submitLabel(.search)
                .onSubmit(search)
                .fhInput(isInvalid: error != nil)
            FieldError(message: error)

            Button(isSearching ? "Searching…" : "Track", action: search)
                .buttonStyle(PrimaryButtonStyle())
                .disabled(isSearching)
        }
        .fhCard()
        .onChange(of: mode) { reset(clearingCode: true) }
        .onChange(of: code) { reset(clearingCode: false) }
    }

    private var candidateList: some View {
        VStack(alignment: .leading, spacing: 10) {
            Text("Multiple gulls match that ring")
                .font(Theme.Typography.sans(15, weight: .bold))
                .foregroundStyle(Theme.Colour.slate2)
            Text("This colour ring code has been used for more than one bird. Pick the one you mean.")
                .font(Theme.Typography.sans(13, relativeTo: .footnote))
                .foregroundStyle(Theme.Colour.sand)
            ForEach(candidates) { record in
                NavigationLink(value: record) {
                    HStack(spacing: 10) {
                        RingSwatch(colour: record.bird.colourRingColour)
                        VStack(alignment: .leading, spacing: 3) {
                            Text(record.bird.displayRing)
                                .font(Theme.Typography.mono(14, weight: .semibold))
                                .foregroundStyle(Theme.Colour.ink)
                            Text("\(record.bird.species ?? "Unknown species") · Ringed \(record.bird.ringedDateDisplay ?? "—")")
                                .font(Theme.Typography.sans(12.5, relativeTo: .footnote))
                                .foregroundStyle(Theme.Colour.slate)
                        }
                        Spacer()
                        LifeChip(alive: record.bird.alive)
                    }
                    .padding(12)
                    .background(Color.white, in: RoundedRectangle(cornerRadius: 12))
                }
                .buttonStyle(.plain)
            }
        }
        .fhCard()
    }

    private func reset(clearingCode: Bool) {
        if clearingCode { code = "" }
        error = nil
        candidates = []
    }

    private func search() {
        let ring = code.trimmingCharacters(in: .whitespaces).uppercased()
        guard !ring.isEmpty else {
            error = mode == .colour ? "Enter a colour ring code." : "Enter a metal ring code."
            return
        }
        guard !isSearching else { return }
        isSearching = true
        error = nil
        candidates = []
        let query: BirdQuery = mode == .colour ? .colourRing(code: ring, colour: nil) : .metalRing(ring)

        Task {
            defer { isSearching = false }
            do {
                let birds = try await APIClient().lookupBird(query)
                if birds.isEmpty {
                    error = "No bird found for that ring."
                } else if birds.count == 1 {
                    path.append(birds[0])
                } else {
                    candidates = birds
                }
            } catch {
                self.error = RemoteError.message(for: error)
            }
        }
    }
}

struct RingSwatch: View {
    let colour: String?

    var body: some View {
        Circle()
            .fill(Color(hex: Self.hex(for: colour)))
            .frame(width: 14, height: 14)
            .overlay(Circle().stroke(.black.opacity(0.15), lineWidth: 1))
            .accessibilityHidden(true)
    }

    /// The website's curated swatch tones; unknown colours are grey.
    static func hex(for name: String?) -> UInt32 {
        switch name {
        case "White": 0xF4F2EC
        case "Yellow": 0xE8C020
        case "Orange": 0xE0771F
        case "Red": 0xCF3B2C
        case "Green": 0x2F8F4E
        case "Blue": 0x2F6F9F
        case "Black": 0x222222
        case "Lime Green": 0x7FBF3F
        default: 0x999999
        }
    }
}

struct LifeChip: View {
    let alive: Bool

    var body: some View {
        Text(alive ? "ALIVE" : "DEAD")
            .font(Theme.Typography.sans(10.5, weight: .bold, relativeTo: .caption2))
            .foregroundStyle(.white)
            .padding(.horizontal, 8)
            .padding(.vertical, 3)
            .background(alive ? Theme.Colour.alive : Theme.Colour.dead, in: Capsule())
    }
}
