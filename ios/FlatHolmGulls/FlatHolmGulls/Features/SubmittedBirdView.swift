import SwiftUI

/// The record of the bird a sighting was just submitted for, shown in a sheet over the home screen.
struct SubmittedBirdView: View {
    let publicId: String

    @Environment(\.dismiss) private var dismiss
    @State private var loader: SubmittedBirdLoader

    init(publicId: String) {
        self.publicId = publicId
        _loader = State(initialValue: SubmittedBirdLoader(publicId: publicId))
    }

    var body: some View {
        NavigationStack {
            content
                .background(Theme.Colour.parchment.ignoresSafeArea())
                .navigationBarTitleDisplayMode(.inline)
                .toolbar {
                    ToolbarItem(placement: .confirmationAction) {
                        Button("Done") { dismiss() }
                    }
                }
        }
        .task { await loader.load() }
    }

    @ViewBuilder
    private var content: some View {
        switch loader.state {
        case .loading:
            ProgressView("Loading the record")
                .frame(maxWidth: .infinity, maxHeight: .infinity)
        case .loaded(let record):
            BirdRecordView(record: record)
        case .failed(let message):
            VStack(spacing: 16) {
                MessageBanner(tone: .error, message: message)
                Button("Try again") { Task { await loader.load() } }
                    .buttonStyle(SecondaryButtonStyle())
                Link("Open on the website", destination: AppConfig.webURL(path: "bird/\(publicId)"))
                    .font(Theme.Typography.sans(13.5, weight: .semibold, relativeTo: .footnote))
                    .foregroundStyle(Theme.Colour.teal)
            }
            .padding(16)
            .frame(maxHeight: .infinity, alignment: .top)
        }
    }
}
