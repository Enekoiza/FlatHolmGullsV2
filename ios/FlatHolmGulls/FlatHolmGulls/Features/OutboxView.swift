import SwiftData
import SwiftUI

/// Every sighting still on this device, with its status. Rejected ones can be edited or retried.
struct OutboxView: View {
    let onEdit: (UUID) -> Void

    @Environment(UploadService.self) private var uploads
    @Environment(NetworkMonitor.self) private var network
    @Environment(ReferenceStore.self) private var reference
    @Query(sort: \PendingSighting.createdAt) private var queue: [PendingSighting]

    var body: some View {
        Group {
            if queue.isEmpty {
                ContentUnavailableView(
                    "Nothing waiting",
                    systemImage: "tray",
                    description: Text("Sightings you record appear here until they have uploaded."))
            } else {
                List {
                    ForEach(queue) { sighting in
                        row(sighting)
                            .listRowBackground(Theme.Colour.cream)
                            .swipeActions(edge: .trailing) {
                                Button(role: .destructive) {
                                    uploads.discard(sighting)
                                } label: {
                                    Label("Delete", systemImage: "trash")
                                }
                            }
                    }
                }
                .scrollContentBackground(.hidden)
            }
        }
        .background(Theme.Colour.parchment.ignoresSafeArea())
        .navigationTitle("Waiting to upload")
        .navigationBarTitleDisplayMode(.inline)
        .toolbarBackground(Theme.Colour.navy, for: .navigationBar)
        .toolbarBackground(.visible, for: .navigationBar)
        .toolbarColorScheme(.dark, for: .navigationBar)
        .environment(\.locale, Locale(identifier: "en_GB"))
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

            Text("\(reference.label(forSpecies: sighting.species)) · \(sighting.sightingDate.formatted(Date.FormatStyle(date: .numeric, time: .omitted).locale(Locale(identifier: "en_GB"))))")
                .font(Theme.Typography.sans(13, relativeTo: .footnote))
                .foregroundStyle(Theme.Colour.slate)

            if let error = sighting.lastError {
                Text(error)
                    .font(Theme.Typography.sans(13, relativeTo: .footnote))
                    .foregroundStyle(sighting.state == .needsAttention ? Theme.Colour.errorBannerText : Theme.Colour.slate)
            }

            if sighting.state == .needsAttention {
                HStack(spacing: 10) {
                    Button("Edit") { onEdit(sighting.id) }
                        .buttonStyle(SecondaryButtonStyle())
                    Button("Try again") { uploads.retry(sighting) }
                        .buttonStyle(SecondaryButtonStyle())
                }
            }
        }
        .padding(.vertical, 4)
    }
}
