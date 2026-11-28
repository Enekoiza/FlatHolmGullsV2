import Foundation
import Observation

/// The dropdown values for the sighting form: statuses and species from `GET /reference`, ring
/// colours from `GET /ring-colours`.
///
/// They are cached on disk, so the form works offline in the field. The built-in defaults cover a
/// first launch with no signal. No species or status is hard-coded anywhere else in the app.
@MainActor
@Observable
final class ReferenceStore {
    private struct Cache: Codable {
        var statuses: [ReferenceOption]
        var species: [ReferenceOption]
        var colours: [String]
    }

    private(set) var statuses: [ReferenceOption] = [
        ReferenceOption(value: "Alive", label: "Alive"),
        ReferenceOption(value: "Dead", label: "Dead"),
    ]
    private(set) var species: [ReferenceOption] = [
        ReferenceOption(value: "LesserBlackBackedGull", label: "Lesser Black-backed Gull"),
        ReferenceOption(value: "HerringGull", label: "Herring Gull"),
    ]
    /// Enabled ring colours in display order. Empty until fetched once; the form then falls back
    /// to a free-text field, because the API accepts any colour name.
    private(set) var colours: [String] = []

    @ObservationIgnored private let client: APIClient
    @ObservationIgnored private let cacheURL: URL

    init(client: APIClient = APIClient()) {
        self.client = client
        let base = (try? FileManager.default.url(
            for: .applicationSupportDirectory, in: .userDomainMask, appropriateFor: nil, create: true))
            ?? FileManager.default.temporaryDirectory
        self.cacheURL = base.appending(path: "reference-cache.json")
        loadCache()
    }

    func label(forSpecies value: String) -> String {
        species.first { $0.value == value }?.label ?? value
    }

    /// Fetches fresh values. Failing quietly is intended: the cached values stay in use.
    func refresh() async {
        do {
            async let reference = client.referenceData()
            async let ringColours = client.ringColours()
            let (referenceData, colourList) = try await (reference, ringColours)

            if !referenceData.statuses.isEmpty { statuses = referenceData.statuses }
            if !referenceData.species.isEmpty { species = referenceData.species }
            colours = colourList
                .filter(\.enabled)
                .sorted { $0.sortOrder < $1.sortOrder }
                .map(\.name)
            saveCache()
        } catch {
            // Offline or a server hiccup: keep what we have.
        }
    }

    private func loadCache() {
        guard let data = try? Data(contentsOf: cacheURL),
              let cache = try? JSONDecoder().decode(Cache.self, from: data) else { return }
        if !cache.statuses.isEmpty { statuses = cache.statuses }
        if !cache.species.isEmpty { species = cache.species }
        colours = cache.colours
    }

    private func saveCache() {
        let cache = Cache(statuses: statuses, species: species, colours: colours)
        if let data = try? JSONEncoder().encode(cache) {
            try? data.write(to: cacheURL, options: .atomic)
        }
    }
}
