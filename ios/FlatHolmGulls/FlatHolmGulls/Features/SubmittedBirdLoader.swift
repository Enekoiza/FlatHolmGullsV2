import Observation

/// Loads the record of the bird a sighting was just submitted for, so it can be shown in the app.
@MainActor
@Observable
final class SubmittedBirdLoader {
    typealias Lookup = @MainActor (BirdQuery) async throws -> [BirdRecord]

    enum State: Equatable {
        case loading
        case loaded(BirdRecord)
        case failed(String)
    }

    private(set) var state: State = .loading

    private let publicId: String
    private let lookup: Lookup

    init(publicId: String, lookup: @escaping Lookup = { try await APIClient().lookupBird($0) }) {
        self.publicId = publicId
        self.lookup = lookup
    }

    func load() async {
        state = .loading
        do {
            let records = try await lookup(.publicId(publicId))
            if let record = records.first {
                state = .loaded(record)
            } else {
                state = .failed("This bird's record is not available yet. Please try again in a moment.")
            }
        } catch {
            state = .failed(RemoteError.message(for: error, fallback: "The record could not be loaded. Check your connection and try again."))
        }
    }
}
