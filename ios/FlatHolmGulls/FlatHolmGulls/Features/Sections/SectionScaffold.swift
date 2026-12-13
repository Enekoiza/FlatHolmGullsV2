import SwiftUI

/// The website's page header: small eyebrow, serif title and an optional description.
struct PageIntro: View {
    let eyebrow: String
    let title: String
    var description: String?

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            Text(eyebrow.uppercased())
                .font(Theme.Typography.sans(11.5, weight: .bold, relativeTo: .caption))
                .tracking(1.2)
                .foregroundStyle(Theme.Colour.eyebrow)
            Text(title)
                .font(Theme.Typography.serif(34, relativeTo: .largeTitle))
                .foregroundStyle(Theme.Colour.ink)
            if let description {
                Text(description)
                    .font(Theme.Typography.sans(15))
                    .foregroundStyle(Theme.Colour.slate)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
    }
}

extension View {
    /// Parchment background and navy navigation bar, shared by every screen outside the form.
    func fhScreen(_ title: String) -> some View {
        self
            .background(Theme.Colour.parchment.ignoresSafeArea())
            .navigationTitle(title)
            .navigationBarTitleDisplayMode(.inline)
            .toolbarBackground(Theme.Colour.navy, for: .navigationBar)
            .toolbarBackground(.visible, for: .navigationBar)
            .toolbarColorScheme(.dark, for: .navigationBar)
    }
}

extension Text {
    /// Renders the inline Markdown (bold text and links) in content generated from the website.
    init(markdown: String?) {
        let source = markdown ?? ""
        let options = AttributedString.MarkdownParsingOptions(interpretedSyntax: .inlineOnlyPreservingWhitespace)
        self.init((try? AttributedString(markdown: source, options: options)) ?? AttributedString(source))
    }
}

/// Loads something from the API and shows progress, the content, or the error with a retry.
struct RemoteContent<Value: Sendable, Content: View>: View {
    let load: () async throws -> Value
    @ViewBuilder let content: (Value) -> Content

    @State private var value: Value?
    @State private var errorMessage: String?
    @State private var attempt = 0

    var body: some View {
        Group {
            if let value {
                content(value)
            } else if let errorMessage {
                VStack(spacing: 12) {
                    MessageBanner(tone: .error, message: errorMessage)
                    Button("Try again") {
                        self.errorMessage = nil
                        attempt += 1
                    }
                    .buttonStyle(SecondaryButtonStyle())
                }
            } else {
                ProgressView("Loading…")
                    .frame(maxWidth: .infinity)
                    .padding(.vertical, 40)
            }
        }
        .task(id: attempt) {
            guard value == nil else { return }
            do {
                value = try await load()
            } catch is CancellationError {
            } catch let error as URLError where error.code == .cancelled {
            } catch {
                errorMessage = RemoteError.message(for: error)
            }
        }
    }
}

/// Turns a failed request into a message fit to show a person.
enum RemoteError {
    static func message(
        for error: Error,
        fallback: String = String(localized: "This could not be loaded. Please try again."),
        tooManyRequests: String = String(localized: "You've made several requests in a short time. Please wait a minute and try again.")
    ) -> String {
        if let error = error as? APIError { return error.message }
        if let error = error as? HTTPStatusError, error.statusCode == 429 { return tooManyRequests }
        if let error = error as? URLError, error.code == .notConnectedToInternet {
            return String(localized: "You're offline. Connect to the internet and try again.")
        }
        return fallback
    }

    /// The same mapping, worded for reporting a photo.
    static func reportMessage(for error: Error) -> String {
        message(
            for: error,
            fallback: String(localized: "The report could not be sent. Please try again."),
            tooManyRequests: String(localized: "You've sent several reports in a short time. Please wait a minute and try again."))
    }
}
