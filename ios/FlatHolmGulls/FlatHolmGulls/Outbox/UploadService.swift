import Foundation
import Observation
import SwiftData

/// Works through the outbox one sighting at a time.
///
/// One at a time (and with a small gap between uploads) keeps the app under the API's rate limit of
/// 10 submissions a minute per IP address, even when a long queue is flushed after a day without
/// signal. A 429 reply is treated as "wait", never as a failure.
@MainActor
@Observable
final class UploadService {
    struct Submitted: Equatable {
        let publicId: String
        let spotId: Int
    }

    /// The most recent sighting the server accepted, shown on the home screen until dismissed.
    private(set) var lastSubmitted: Submitted?

    @ObservationIgnored private let context: ModelContext
    @ObservationIgnored private let uploader: BackgroundUploader
    @ObservationIgnored private let network: NetworkMonitor
    @ObservationIgnored private let baseURL: URL
    @ObservationIgnored private var inFlightID: UUID?
    @ObservationIgnored private var lastStartedAt: Date?
    @ObservationIgnored private var scheduledFlush: Task<Void, Never>?

    init(
        context: ModelContext,
        network: NetworkMonitor,
        uploader: BackgroundUploader = .shared,
        baseURL: URL = AppConfig.apiBaseURL
    ) {
        self.context = context
        self.network = network
        self.uploader = uploader
        self.baseURL = baseURL

        uploader.setHandler { [weak self] result in
            Task { @MainActor in
                self?.handle(result)
            }
        }
        network.onBecameOnline = { [weak self] in
            self?.resumeNow()
        }
    }

    /// Call once at launch: recovers sightings that were mid-upload when the app last stopped,
    /// then starts working through the queue.
    func start() async {
        // Fixed as early as possible, before the phone has a chance to change time zone again.
        for state in [PendingSighting.State.pending, .uploading, .needsAttention] {
            fetch(state: state).forEach { $0.freezeSightingDay() }
        }

        let live = await uploader.activeUploadIDs()
        inFlightID = live.first

        // An upload for a sighting that was deleted while the app was closed must not hold up the queue.
        if let orphan = live.first(where: { fetchItem(id: $0) == nil }) {
            await uploader.cancel(id: orphan)
            if inFlightID == orphan { inFlightID = nil }
        }

        for item in fetch(state: .uploading) where !live.contains(item.id) {
            item.state = .pending
        }
        save()
        flush()
    }

    func dismissSubmitted() {
        lastSubmitted = nil
    }

    // MARK: Queue control

    /// Starts the next upload if there is one that is due, and schedules a wake-up if not.
    func flush() {
        guard inFlightID == nil else { return }

        let pending = fetch(state: .pending)
        guard !pending.isEmpty else { return }

        // Handed over even when offline: the background session waits for a connection itself,
        // and can then send it while the app is suspended.

        let now = Date()
        let spacingEndsAt = (lastStartedAt ?? .distantPast).addingTimeInterval(AppConfig.minimumSpacingBetweenUploads)

        if let due = pending.first(where: { ($0.nextAttemptAt ?? .distantPast) <= now }) {
            if spacingEndsAt > now {
                scheduleFlush(at: spacingEndsAt)
            } else {
                begin(due)
            }
        } else if let earliest = pending.compactMap(\.nextAttemptAt).min() {
            scheduleFlush(at: max(earliest, spacingEndsAt))
        }
    }

    /// Ends every retry delay: called when the connection returns or the app is opened.
    func resumeNow() {
        for item in fetch(state: .pending) {
            item.nextAttemptAt = nil
        }
        save()
        flush()
    }

    /// The "Try again" button. An upload already in progress is cancelled and started afresh;
    /// the unchanged submission key stops the server recording it twice.
    func retry(_ item: PendingSighting) {
        guard item.state != .submitted, !item.isRemovedByAdministrator else { return }
        let id = item.id

        guard inFlightID == id else {
            item.resetForRetry()
            save()
            flush()
            return
        }

        Task {
            await uploader.cancel(id: id)
            // The reply may have arrived while cancelling.
            guard let item = fetchItem(id: id), item.state != .submitted, !item.isRemovedByAdministrator else { return }
            if inFlightID == id { inFlightID = nil }
            item.resetForRetry()
            save()
            flush()
        }
    }

    func discard(_ item: PendingSighting) {
        let id = item.id
        let wasInFlight = inFlightID == id

        context.delete(item)
        save()
        OutboxFiles.remove(for: id)

        Task {
            await uploader.cancel(id: id)
        }
        if wasInFlight {
            inFlightID = nil
            flush()
        }
    }

    // MARK: Internals

    private func begin(_ item: PendingSighting) {
        item.freezeSightingDay()
        do {
            let request = try SubmissionRequestFactory.build(
                item.payload(), baseURL: baseURL, bodyFile: OutboxFiles.bodyFile(for: item.id))

            item.state = .uploading
            item.lastError = nil
            save()

            inFlightID = item.id
            lastStartedAt = Date()
            uploader.start(request: request, bodyFile: OutboxFiles.bodyFile(for: item.id), id: item.id)
        } catch {
            item.state = .needsAttention
            item.lastError = "A photo for this sighting could not be read. Edit it and add the photo again."
            save()
            flush()
        }
    }

    func handle(_ result: UploadResult) {
        if inFlightID == result.id {
            inFlightID = nil
        }
        defer { flush() }

        guard let item = fetchItem(id: result.id), item.state != .submitted, !item.isRemovedByAdministrator else { return }

        let decision = UploadResultClassifier.classify(
            statusCode: result.statusCode,
            retryAfterHeader: result.retryAfter,
            body: result.body,
            transportError: result.transportError,
            attempt: item.attempts)

        switch decision {
        case .succeeded:
            // Only the API's own confirmation counts. A success status with any other body (a
            // Wi-Fi sign-in page, say) must not mark the sighting as submitted.
            if let response = try? JSONDecoder().decode(SubmitSightingResponse.self, from: result.body) {
                lastSubmitted = Submitted(publicId: response.publicId, spotId: response.spotId)
                item.markSubmitted(response)
                OutboxFiles.remove(for: result.id)
            } else {
                item.state = .pending
                item.nextAttemptAt = Date().addingTimeInterval(UploadResultClassifier.backoff(attempt: item.attempts))
                item.attempts += 1
                item.lastError = "The server's reply could not be read. It will be tried again."
            }

        case .waitForNetwork:
            // The delay stops a tight loop when the phone is online but the API is unreachable.
            item.state = .pending
            item.nextAttemptAt = Date().addingTimeInterval(UploadResultClassifier.backoff(attempt: 0))
            item.lastError = "The server could not be reached. It will be tried again."

        case .retry(let delay, let message):
            item.state = .pending
            item.attempts += 1
            item.nextAttemptAt = Date().addingTimeInterval(delay)
            item.lastError = message

        case .needsAttention(let message):
            item.state = .needsAttention
            item.lastError = message

        case .alreadySentWithDifferentDetails(let message):
            item.state = .needsAttention
            item.lastError = message
            item.submissionKey = UUID()

        case .removedByAdministrator(let message):
            // Final: the key is kept, and nothing puts it back in the queue.
            item.state = .needsAttention
            item.lastError = message
            item.removedByAdministrator = true
        }

        save()
    }

    private func scheduleFlush(at date: Date) {
        scheduledFlush?.cancel()
        let delay = max(date.timeIntervalSinceNow, 0.5)
        scheduledFlush = Task { [weak self] in
            try? await Task.sleep(for: .seconds(delay))
            guard !Task.isCancelled else { return }
            self?.flush()
        }
    }

    private func fetch(state: PendingSighting.State) -> [PendingSighting] {
        let raw = state.rawValue
        let descriptor = FetchDescriptor<PendingSighting>(
            predicate: #Predicate { $0.stateRaw == raw },
            sortBy: [SortDescriptor(\.createdAt)])
        return (try? context.fetch(descriptor)) ?? []
    }

    private func fetchItem(id: UUID) -> PendingSighting? {
        let descriptor = FetchDescriptor<PendingSighting>(predicate: #Predicate { $0.id == id })
        return (try? context.fetch(descriptor))?.first
    }

    private func save() {
        try? context.save()
    }
}
