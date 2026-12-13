import SwiftUI

/// The website's Privacy notice. Its text ships with the app, so it can be read offline; it is
/// generated from the website by `ios/Tools/generate-privacy.py`.
struct PrivacyView: View {
    @Environment(\.dismiss) private var dismiss
    private let content = PrivacyContent.load()

    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 14) {
                    PageIntro(
                        eyebrow: "Your data",
                        title: "Privacy notice",
                        description: content.map { "Last updated \($0.updated)" })
                    ForEach(Array((content?.blocks ?? []).enumerated()), id: \.offset) { _, block in
                        view(for: block)
                    }
                }
                .padding(16)
            }
            .fhScreen("Privacy")
            .toolbar {
                ToolbarItem(placement: .confirmationAction) {
                    Button("Done") { dismiss() }
                        .tint(.white)
                }
            }
        }
    }

    @ViewBuilder
    private func view(for block: PrivacyBlock) -> some View {
        switch block.kind {
        case .h2:
            Text(block.text ?? "")
                .font(Theme.Typography.serif(22, relativeTo: .title2))
                .foregroundStyle(Theme.Colour.ink)
                .accessibilityAddTraits(.isHeader)
                .padding(.top, 10)
        case .p:
            body(block.text)
        case .list:
            VStack(alignment: .leading, spacing: 10) {
                ForEach(block.items ?? [], id: \.self) { item in
                    HStack(alignment: .firstTextBaseline, spacing: 8) {
                        Image(systemName: "circle.fill")
                            .font(.system(size: 5))
                            .foregroundStyle(Theme.Colour.teal)
                            .accessibilityHidden(true)
                        body(item)
                    }
                }
            }
        }
    }

    private func body(_ markdown: String?) -> some View {
        Text(markdown: markdown)
            .font(Theme.Typography.sans(15))
            .foregroundStyle(Theme.Colour.slate)
            .lineSpacing(4)
            .tint(Theme.Colour.teal)
    }
}

private extension Text {
    /// Renders the bold text and links in the generated content.
    init(markdown: String?) {
        let source = markdown ?? ""
        let options = AttributedString.MarkdownParsingOptions(interpretedSyntax: .inlineOnlyPreservingWhitespace)
        self.init((try? AttributedString(markdown: source, options: options)) ?? AttributedString(source))
    }
}

struct PrivacyBlock: Decodable {
    enum Kind: String, Decodable { case h2, p, list }

    let kind: Kind
    let text: String?
    let items: [String]?
}

struct PrivacyContent: Decodable {
    let updated: String
    let blocks: [PrivacyBlock]

    static func load() -> PrivacyContent? {
        guard let url = Bundle.main.url(forResource: "privacy-content", withExtension: "json"),
              let data = try? Data(contentsOf: url) else { return nil }
        return try? JSONDecoder().decode(PrivacyContent.self, from: data)
    }
}

/// The "Privacy" link: opens the notice in a sheet, with no connection needed.
struct PrivacyLink: View {
    @State private var showing = false

    var body: some View {
        Button("Privacy") { showing = true }
            .font(Theme.Typography.sans(13, weight: .semibold, relativeTo: .footnote))
            .foregroundStyle(Theme.Colour.teal)
            .sheet(isPresented: $showing) { PrivacyView() }
    }
}
