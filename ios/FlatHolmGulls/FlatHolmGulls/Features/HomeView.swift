import SwiftData
import SwiftUI

enum Route: Hashable {
    case newSighting
    case outbox
    case edit(UUID)
}

struct HomeView: View {
    @Environment(UploadService.self) private var uploads
    @Environment(NetworkMonitor.self) private var network
    @Environment(ReferenceStore.self) private var reference
    @Query(sort: \PendingSighting.createdAt) private var sightings: [PendingSighting]

    @State private var path: [Route] = []

    private var queue: [PendingSighting] {
        sightings.filter { $0.state != .submitted }
    }

    private var needsAttentionCount: Int {
        queue.filter { $0.state == .needsAttention }.count
    }

    var body: some View {
        NavigationStack(path: $path) {
            ScrollView {
                VStack(alignment: .leading, spacing: 16) {
                    intro
                    if !network.isOnline {
                        MessageBanner(
                            tone: .info,
                            message: "You're offline. Sightings are saved on this device and will upload when you're back online.")
                    }
                    if let submitted = uploads.lastSubmitted {
                        submittedBanner(submitted)
                    }

                    Button {
                        path.append(.newSighting)
                    } label: {
                        Text("Record a sighting")
                    }
                    .buttonStyle(PrimaryButtonStyle())

                    queueCard

                    supportContact

                    Link("Privacy", destination: AppConfig.webURL(path: "privacy"))
                        .font(Theme.Typography.sans(13, weight: .semibold, relativeTo: .footnote))
                        .foregroundStyle(Theme.Colour.teal)
                        .frame(maxWidth: .infinity)
                }
                .padding(16)
            }
            .background(Theme.Colour.parchment.ignoresSafeArea())
            .toolbar {
                ToolbarItem(placement: .principal) {
                    Text("Flat Holm Gulls")
                        .font(Theme.Typography.serif(19, relativeTo: .headline))
                        .foregroundStyle(.white)
                }
            }
            .navigationBarTitleDisplayMode(.inline)
            .toolbarBackground(Theme.Colour.navy, for: .navigationBar)
            .toolbarBackground(.visible, for: .navigationBar)
            .toolbarColorScheme(.dark, for: .navigationBar)
            .navigationDestination(for: Route.self) { route in
                switch route {
                case .newSighting:
                    SightingFormView(defaultSpecies: defaultSpecies)
                case .outbox:
                    OutboxView(onEdit: { path.append(.edit($0)) })
                case .edit(let id):
                    if let sighting = queue.first(where: { $0.id == id && !$0.isRemovedByAdministrator }) {
                        SightingFormView(editing: sighting, defaultSpecies: defaultSpecies)
                    }
                }
            }
        }
    }

    private var defaultSpecies: String {
        reference.species.first?.value ?? "HerringGull"
    }

    private var intro: some View {
        VStack(alignment: .leading, spacing: 8) {
            Text("PUBLIC LOGBOOK")
                .font(Theme.Typography.sans(11.5, weight: .bold, relativeTo: .caption))
                .tracking(1.2)
                .foregroundStyle(Theme.Colour.eyebrow)

            Text("Record a sighting")
                .font(Theme.Typography.serif(34, relativeTo: .largeTitle))
                .foregroundStyle(Theme.Colour.ink)

            Text("Spotted a ringed gull? Log the ring code and drop a pin on the map. Every re-sighting helps us trace where our Flat Holm birds travel across the Channel and beyond.")
                .font(Theme.Typography.sans(15))
                .foregroundStyle(Theme.Colour.slate)
        }
    }

    private var supportContact: some View {
        VStack(spacing: 4) {
            Text("Support: \(SupportContact.name)")
                .font(Theme.Typography.sans(13, relativeTo: .footnote))
                .foregroundStyle(Theme.Colour.slate)
            Link(SupportContact.email, destination: SupportContact.mailURL)
                .font(Theme.Typography.sans(13, weight: .semibold, relativeTo: .footnote))
                .foregroundStyle(Theme.Colour.teal)
        }
        .multilineTextAlignment(.center)
        .frame(maxWidth: .infinity)
    }

    private var queueCard: some View {
        Button {
            path.append(.outbox)
        } label: {
            HStack(spacing: 12) {
                VStack(alignment: .leading, spacing: 4) {
                    Text(queueTitle)
                        .font(Theme.Typography.sans(15, weight: .semibold))
                        .foregroundStyle(Theme.Colour.ink)
                    if queue.isEmpty {
                        Text(sightings.isEmpty ? "No sightings yet" : "\(sightings.count) submitted")
                            .font(Theme.Typography.sans(13, relativeTo: .footnote))
                            .foregroundStyle(Theme.Colour.slate)
                    } else if needsAttentionCount > 0 {
                        Text(needsAttentionCount == 1 ? "1 needs your attention" : "\(needsAttentionCount) need your attention")
                            .font(Theme.Typography.sans(13, relativeTo: .footnote))
                            .foregroundStyle(Theme.Colour.rust)
                    } else {
                        Text(network.isOnline ? "Uploading in the background." : "Will upload when you're online.")
                            .font(Theme.Typography.sans(13, relativeTo: .footnote))
                            .foregroundStyle(Theme.Colour.slate)
                    }
                }
                Spacer()
                Image(systemName: "chevron.right")
                    .foregroundStyle(Theme.Colour.slate)
            }
            .fhCard(padding: 16)
        }
        .buttonStyle(.plain)
    }

    private var queueTitle: String {
        switch queue.count {
        case 0: "Your sightings"
        case 1: "1 sighting waiting to upload"
        default: "\(queue.count) sightings waiting to upload"
        }
    }

    private func submittedBanner(_ submitted: UploadService.Submitted) -> some View {
        VStack(alignment: .leading, spacing: 8) {
            MessageBanner(tone: .success, message: "Thank you. Your sighting was uploaded.")
            HStack {
                Link("View this bird", destination: AppConfig.webURL(path: "bird/\(submitted.publicId)"))
                    .font(Theme.Typography.sans(13.5, weight: .semibold, relativeTo: .footnote))
                    .foregroundStyle(Theme.Colour.teal)
                Spacer()
                Button("Dismiss") { uploads.dismissSubmitted() }
                    .font(Theme.Typography.sans(13.5, relativeTo: .footnote))
                    .foregroundStyle(Theme.Colour.slate)
            }
        }
    }
}
