import MapKit
import SwiftUI

/// One bird's record: details, map and sighting history, like the website's `BirdRecordPage`.
struct BirdRecordView: View {
    let record: BirdRecord

    @State private var selectedID: String?
    @State private var camera: MapCameraPosition = .automatic
    @State private var viewing: PhotoSet?
    @State private var document: SharedDocument?
    @State private var downloading: String?
    @State private var downloadError: String?

    private var bird: BirdDetails { record.bird }
    private var entries: [BirdHistoryEntry] { BirdHistoryEntry.entries(for: record) }

    private var furthest: Int {
        Int((entries.compactMap(\.distance).max() ?? 0).rounded())
    }

    var body: some View {
        ScrollViewReader { proxy in
            ScrollView {
                VStack(alignment: .leading, spacing: 16) {
                    summary
                    map.id("map")
                    Text("Sighting history (\(entries.count))".uppercased())
                        .font(Theme.Typography.sans(13, weight: .bold, relativeTo: .footnote))
                        .foregroundStyle(Theme.Colour.slate2)
                    LazyVStack(spacing: 10) {
                        ForEach(entries) { entry in
                            row(entry) {
                                selectedID = entry.id
                                if let coordinate = entry.coordinate {
                                    camera = .region(MKCoordinateRegion(
                                        center: coordinate, latitudinalMeters: 60_000, longitudinalMeters: 60_000))
                                    withAnimation { proxy.scrollTo("map", anchor: .top) }
                                }
                            }
                        }
                    }
                }
                .padding(16)
            }
        }
        .fhScreen("Individual record")
        .onAppear {
            if let region = BirdHistoryEntry.region(containing: entries.compactMap(\.coordinate)) {
                camera = .region(region)
            }
        }
        .sheet(item: $viewing) { PhotoViewer(photos: $0.photos) }
        .sheet(item: $document) { ShareSheet(url: $0.url) }
    }

    private var summary: some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack {
                Text(bird.displayRing)
                    .font(Theme.Typography.serif(30, relativeTo: .title))
                    .foregroundStyle(Theme.Colour.ink)
                Spacer()
                LifeChip(alive: bird.alive)
            }
            Text([bird.species ?? "Unknown species", bird.placeName.map { "Ringed at \($0)" }]
                .compactMap(\.self).joined(separator: " · "))
                .font(Theme.Typography.sans(14.5))
                .foregroundStyle(Theme.Colour.slate)
            LazyVGrid(columns: [GridItem(.adaptive(minimum: 140), alignment: .leading)], alignment: .leading, spacing: 12) {
                stat("Age when ringed", bird.age ?? "—")
                stat("Ringed", bird.ringedDateDisplay ?? "—")
                stat("Re-sightings", "\(record.sightings.count)")
                stat("Furthest from Flat Holm", "\(furthest.formatted()) km")
            }
            HStack(spacing: 10) {
                downloadButton("pdf", title: "PDF")
                downloadButton("xlsx", title: "Excel")
            }
            FieldError(message: downloadError)
        }
        .fhCard()
    }

    private var map: some View {
        Map(position: $camera, selection: $selectedID) {
            ForEach(entries) { entry in
                if let coordinate = entry.coordinate {
                    Marker(entry.dateDisplay, coordinate: coordinate)
                        .tint(entry.id == selectedID ? Theme.Colour.rust : Theme.Colour.teal)
                        .tag(entry.id)
                }
            }
        }
        .frame(height: 320)
        .clipShape(RoundedRectangle(cornerRadius: 14))
    }

    private func stat(_ label: String, _ value: String) -> some View {
        VStack(alignment: .leading, spacing: 3) {
            Text(label.uppercased())
                .font(Theme.Typography.sans(10.5, weight: .semibold, relativeTo: .caption2))
                .foregroundStyle(Theme.Colour.sand)
            Text(value)
                .font(Theme.Typography.mono(16))
                .foregroundStyle(Theme.Colour.ink)
        }
    }

    private func downloadButton(_ format: String, title: String) -> some View {
        Button(downloading == format ? "Preparing…" : "Download \(title)") {
            downloading = format
            downloadError = nil
            Task {
                defer { downloading = nil }
                do {
                    document = SharedDocument(url: try await APIClient().birdDocument(for: bird, format: format))
                } catch {
                    downloadError = RemoteError.message(for: error)
                }
            }
        }
        .buttonStyle(SecondaryButtonStyle())
        .disabled(downloading != nil)
    }

    private func row(_ entry: BirdHistoryEntry, select: @escaping () -> Void) -> some View {
        VStack(alignment: .leading, spacing: 6) {
            Button(action: select) {
                VStack(alignment: .leading, spacing: 5) {
                    HStack {
                        Text(entry.dateDisplay)
                            .font(Theme.Typography.mono(13.5, weight: .semibold))
                        Spacer()
                        Text(entry.isOriginal ? "ORIGINAL CAPTURE" : "RESIGHTING")
                            .font(Theme.Typography.sans(10.5, weight: .semibold, relativeTo: .caption2))
                            .foregroundStyle(Theme.Colour.tealDeep)
                    }
                    if let place = entry.place, !place.isEmpty {
                        Text(place).font(Theme.Typography.sans(14.5))
                    }
                    if let coordinate = entry.coordinate, let distance = entry.distance {
                        Text(String(format: "%.4f, %.4f · %d km from colony",
                                    coordinate.latitude, coordinate.longitude, Int(distance.rounded())))
                            .font(Theme.Typography.mono(12, relativeTo: .caption))
                            .foregroundStyle(Theme.Colour.slate)
                    } else {
                        Text("No coordinates")
                            .font(Theme.Typography.mono(12, relativeTo: .caption))
                            .foregroundStyle(Theme.Colour.slate)
                    }
                }
                .foregroundStyle(Theme.Colour.ink)
                .frame(maxWidth: .infinity, alignment: .leading)
                .contentShape(Rectangle())
            }
            .buttonStyle(.plain)

            if !entry.photos.isEmpty {
                Button(entry.photos.count > 1 ? "View photos (\(entry.photos.count))" : "View photo") {
                    viewing = PhotoSet(id: entry.id, photos: entry.photos)
                }
                .buttonStyle(SecondaryButtonStyle())
            }
        }
        .padding(13)
        .background(Theme.Colour.cream, in: RoundedRectangle(cornerRadius: 12))
        .overlay(RoundedRectangle(cornerRadius: 12)
            .stroke(entry.id == selectedID ? Theme.Colour.rust : Theme.Colour.line, lineWidth: 1))
    }
}

/// A row of a bird's history: its re-sightings, newest first, then the original capture.
struct BirdHistoryEntry: Identifiable {
    let id: String
    let isOriginal: Bool
    let dateDisplay: String
    let latitude: Double?
    let longitude: Double?
    let place: String?
    let photos: [BirdPhoto]

    var coordinate: CLLocationCoordinate2D? {
        guard let latitude, let longitude else { return nil }
        return CLLocationCoordinate2D(latitude: latitude, longitude: longitude)
    }

    var distance: Double? {
        guard let latitude, let longitude else { return nil }
        return Colony.distanceInKilometres(latitude: latitude, longitude: longitude)
    }

    /// Fits every point, but never closer than about 20 km, so the coastline stays recognisable.
    static func region(containing points: [CLLocationCoordinate2D]) -> MKCoordinateRegion? {
        let latitudes = points.map(\.latitude)
        let longitudes = points.map(\.longitude)
        guard let south = latitudes.min(), let north = latitudes.max(),
              let west = longitudes.min(), let east = longitudes.max() else { return nil }
        return MKCoordinateRegion(
            center: CLLocationCoordinate2D(latitude: (south + north) / 2, longitude: (west + east) / 2),
            span: MKCoordinateSpan(
                latitudeDelta: max((north - south) * 1.3, 0.2), longitudeDelta: max((east - west) * 1.3, 0.3)))
    }

    static func entries(for record: BirdRecord) -> [BirdHistoryEntry] {
        let resightings = record.sightings
            .sorted { $0.sightedDateUtc > $1.sightedDateUtc }
            .map { sighting in
                BirdHistoryEntry(
                    id: "spot-\(sighting.spotId)", isOriginal: false, dateDisplay: sighting.sightedDateDisplay,
                    latitude: sighting.latitude, longitude: sighting.longitude, place: sighting.placeName,
                    photos: record.photos.filter { $0.spotId == sighting.spotId })
            }
        let bird = record.bird
        return resightings + [BirdHistoryEntry(
            id: "original", isOriginal: true, dateDisplay: bird.ringedDateDisplay ?? "—",
            latitude: bird.latitude, longitude: bird.longitude, place: bird.placeName, photos: [])]
    }
}

private struct PhotoSet: Identifiable {
    let id: String
    let photos: [BirdPhoto]
}

private struct PhotoViewer: View {
    let photos: [BirdPhoto]
    var client = APIClient()
    @Environment(\.dismiss) private var dismiss
    @State private var currentID: Int?
    @State private var confirmingReport = false
    @State private var reportOutcome: ReportOutcome?

    var body: some View {
        NavigationStack {
            TabView(selection: $currentID) {
                ForEach(photos) { photo in
                    AsyncImage(url: URL(string: photo.url, relativeTo: AppConfig.apiBaseURL)) { phase in
                        if let image = phase.image {
                            image.resizable().scaledToFit()
                        } else if phase.error != nil {
                            ContentUnavailableView("Photo not available", systemImage: "photo")
                        } else {
                            ProgressView()
                        }
                    }
                    .tag(Optional(photo.id))
                }
            }
            .tabViewStyle(.page)
            .background(Color.black.ignoresSafeArea())
            .onAppear { currentID = currentID ?? photos.first?.id }
            .toolbar {
                ToolbarItem(placement: .cancellationAction) {
                    Button("Report photo", systemImage: "flag") { confirmingReport = true }
                }
                ToolbarItem(placement: .confirmationAction) {
                    Button("Done") { dismiss() }
                }
            }
            .confirmationDialog("Report this photo?", isPresented: $confirmingReport, titleVisibility: .visible) {
                Button("Report as inappropriate", role: .destructive) { report() }
            } message: {
                Text("An administrator will review it and remove it if it breaks the rules.")
            }
            .alert(item: $reportOutcome) { outcome in
                Alert(title: Text(outcome.title), message: Text(outcome.message), dismissButton: .default(Text("OK")))
            }
        }
    }

    private func report() {
        guard let id = currentID ?? photos.first?.id else { return }
        Task {
            do {
                try await client.reportPhoto(id: id)
                reportOutcome = .sent
            } catch {
                reportOutcome = .failed(ReportError.message(for: error))
            }
        }
    }
}

/// Turns a failed photo report into a message fit to show a person.
enum ReportError {
    static func message(for error: Error) -> String {
        if let error = error as? APIError { return error.message }
        if let error = error as? HTTPStatusError, error.statusCode == 429 {
            return String(localized: "You've sent several reports in a short time. Please wait a minute and try again.")
        }
        if let error = error as? URLError, error.code == .notConnectedToInternet {
            return String(localized: "You're offline. Connect to the internet and try again.")
        }
        return String(localized: "The report could not be sent. Please try again.")
    }
}

private enum ReportOutcome: Identifiable {
    case sent
    case failed(String)

    var id: String {
        switch self {
        case .sent: "sent"
        case .failed: "failed"
        }
    }
    var title: String {
        switch self {
        case .sent: String(localized: "Report sent")
        case .failed: String(localized: "Could not send the report")
        }
    }
    var message: String {
        switch self {
        case .sent: String(localized: "Thank you. An administrator will review the photo.")
        case .failed(let reason): reason
        }
    }
}

private struct SharedDocument: Identifiable {
    let url: URL
    var id: URL { url }
}

private struct ShareSheet: UIViewControllerRepresentable {
    let url: URL

    func makeUIViewController(context: Context) -> UIActivityViewController {
        UIActivityViewController(activityItems: [url], applicationActivities: nil)
    }

    func updateUIViewController(_ controller: UIActivityViewController, context: Context) {}
}
