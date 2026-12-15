import SwiftData
import SwiftUI

/// The history: every sighting recorded on this device, split by whether the API has confirmed it.
struct OutboxView: View {
    let onEdit: (UUID) -> Void

    @Environment(UploadService.self) private var uploads
    @Environment(NetworkMonitor.self) private var network
    @Environment(ReferenceStore.self) private var reference
    @Query(sort: \PendingSighting.createdAt, order: .reverse) private var sightings: [PendingSighting]

    @State private var viewingBird: ViewedBird?

    var body: some View {
        Group {
            if sightings.isEmpty {
                ContentUnavailableView(
                    "No sightings yet",
                    systemImage: "tray",
                    description: Text("Sightings you record appear here."))
            } else {
                List {
                    section("Not submitted", sightings.filter { $0.state != .submitted }, deleteLabel: "Delete")
                    section("Submitted", sightings.filter { $0.state == .submitted }, deleteLabel: "Remove from history")
                }
                .scrollContentBackground(.hidden)
            }
        }
        .background(Theme.Colour.parchment.ignoresSafeArea())
        .navigationTitle("Your sightings")
        .navigationBarTitleDisplayMode(.inline)
        .toolbarBackground(Theme.Colour.navy, for: .navigationBar)
        .toolbarBackground(.visible, for: .navigationBar)
        .toolbarColorScheme(.dark, for: .navigationBar)
        .environment(\.locale, Locale(identifier: "en_GB"))
        .sheet(item: $viewingBird) { SubmittedBirdView(publicId: $0.publicId) }
    }

    @ViewBuilder
    private func section(_ title: String, _ items: [PendingSighting], deleteLabel: String) -> some View {
        if !items.isEmpty {
            Section(title) {
                ForEach(items) { sighting in
                    row(sighting)
                        .listRowBackground(Theme.Colour.cream)
                        .swipeActions(edge: .trailing) {
                            Button(role: .destructive) {
                                uploads.discard(sighting)
                            } label: {
                                Label(deleteLabel, systemImage: "trash")
                            }
                        }
                }
            }
        }
    }

    private func row(_ sighting: PendingSighting) -> some View {
        VStack(alignment: .leading, spacing: 8) {
            HStack {
                Text(sighting.colourRingCode)
                    .font(Theme.Typography.mono(15, weight: .semibold))
                    .foregroundStyle(Theme.Colour.ink)
                Spacer()
                StatusChip(state: sighting.state, isOnline: network.isOnline)
            }

            Text("\(reference.label(forSpecies: sighting.species)) · \(sighting.displayDay)")
                .font(Theme.Typography.sans(13, relativeTo: .footnote))
                .foregroundStyle(Theme.Colour.slate)

            if let error = sighting.lastError {
                Text(error)
                    .font(Theme.Typography.sans(13, relativeTo: .footnote))
                    .foregroundStyle(sighting.state == .needsAttention ? Theme.Colour.errorBannerText : Theme.Colour.slate)
            }

            if sighting.state == .submitted {
                if let publicId = sighting.publicId, !publicId.isEmpty {
                    Button("View this bird") { viewingBird = ViewedBird(publicId: publicId) }
                        .font(Theme.Typography.sans(13.5, weight: .semibold, relativeTo: .footnote))
                        .foregroundStyle(Theme.Colour.teal)
                        .buttonStyle(.borderless)
                }
            } else {
                HStack(spacing: 10) {
                    if sighting.canBeEdited {
                        Button("Edit") { onEdit(sighting.id) }
                            .buttonStyle(SecondaryButtonStyle())
                    }
                    if sighting.isRemovedByAdministrator {
                        Button("Delete", role: .destructive) { uploads.discard(sighting) }
                            .buttonStyle(SecondaryButtonStyle())
                    }
                    if sighting.state != .needsAttention {
                        Button("Try again") { uploads.retry(sighting) }
                            .buttonStyle(SecondaryButtonStyle())
                            .disabled(!network.isOnline)
                            .opacity(network.isOnline ? 1 : 0.5)
                    }
                }
            }
        }
        .padding(.vertical, 4)
    }
}
