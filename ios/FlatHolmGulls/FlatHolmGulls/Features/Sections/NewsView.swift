import SwiftUI
import WebKit

/// The latest news. The list is native; an article's body is the HTML written on the website
/// (photos and embedded maps included), so it is rendered by a web view.
struct NewsView: View {
    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 16) {
                    PageIntro(
                        eyebrow: "News", title: "Latest news",
                        description: "Updates and announcements from the Flat Holm Ringing Group.")
                    RemoteContent(load: { try await APIClient().news() }) { items in
                        if items.isEmpty {
                            Text("No news yet.").foregroundStyle(Theme.Colour.slate)
                        }
                        LazyVStack(spacing: 12) {
                            ForEach(items) { item in
                                NavigationLink(value: item) { row(item) }
                                    .buttonStyle(.plain)
                            }
                        }
                    }
                }
                .padding(16)
            }
            .fhScreen("News")
            .navigationDestination(for: NewsItem.self) { item in
                HTMLView(html: NewsHTML.document(for: item), baseURL: AppConfig.apiBaseURL)
                    .ignoresSafeArea(edges: .bottom)
                    .fhScreen("News")
            }
        }
    }

    private func row(_ item: NewsItem) -> some View {
        HStack(spacing: 12) {
            VStack(alignment: .leading, spacing: 6) {
                Text(item.title)
                    .font(Theme.Typography.serif(20, relativeTo: .title3))
                    .foregroundStyle(Theme.Colour.ink)
                    .multilineTextAlignment(.leading)
                Text("Aurora Gonzalo Tarodo - \(item.createdDisplay)")
                    .font(Theme.Typography.sans(12.5, relativeTo: .footnote))
                    .foregroundStyle(Theme.Colour.sand)
            }
            Spacer()
            Image(systemName: "chevron.right").foregroundStyle(Theme.Colour.slate)
        }
        .fhCard(padding: 16)
    }
}

enum NewsHTML {
    static func document(for item: NewsItem) -> String {
        let title = item.title
            .replacingOccurrences(of: "&", with: "&amp;")
            .replacingOccurrences(of: "<", with: "&lt;")
        return """
        <!doctype html><html lang="en"><head><meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <style>
        body { font: -apple-system-body; color: #28383e; background: #fbf7ee; margin: 0; padding: 18px; }
        h1, h3, h4 { font-family: Spectral, Georgia, serif; color: #16282f; }
        a { color: #2f7d8f; }
        figure { margin: 14px 0; }
        img, iframe { display: block; max-width: 100%; border-radius: 10px; }
        img { height: auto; }
        iframe { width: 100%; border: 1px solid #d6c9ae; }
        figcaption, .byline { text-align: center; font-size: 85%; font-style: italic; color: #8a7a5c; }
        </style></head><body>
        <h1>\(title)</h1>
        \(item.body)
        <p class="byline">Aurora Gonzalo Tarodo - \(item.createdDisplay)</p>
        </body></html>
        """
    }
}

/// Shows an HTML string. Links the reader taps open in the browser.
private struct HTMLView: UIViewRepresentable {
    let html: String
    let baseURL: URL

    func makeCoordinator() -> Coordinator { Coordinator() }

    func makeUIView(context: Context) -> WKWebView {
        let view = WKWebView()
        view.navigationDelegate = context.coordinator
        view.isOpaque = false
        view.backgroundColor = .clear
        view.loadHTMLString(html, baseURL: baseURL)
        return view
    }

    func updateUIView(_ view: WKWebView, context: Context) {}

    final class Coordinator: NSObject, WKNavigationDelegate {
        func webView(
            _ webView: WKWebView, decidePolicyFor action: WKNavigationAction,
            decisionHandler: @escaping @MainActor (WKNavigationActionPolicy) -> Void
        ) {
            guard action.navigationType == .linkActivated, let url = action.request.url else {
                decisionHandler(.allow)
                return
            }
            if ["http", "https", "mailto"].contains(url.scheme?.lowercased()) {
                UIApplication.shared.open(url)
            }
            decisionHandler(.cancel)
        }
    }
}
