import Foundation
import SwiftData
import Testing
@testable import FlatHolmGulls

@MainActor
struct OutboxTests {
    private func makeContext() throws -> ModelContext {
        let configuration = ModelConfiguration(isStoredInMemoryOnly: true)
        return ModelContext(try ModelContainer(for: PendingSighting.self, configurations: configuration))
    }

    private func makeSighting() -> PendingSighting {
        PendingSighting(
            colourRingCode: "F:J64", ringColour: "Orange", status: "Alive", species: "HerringGull",
            sightingDate: .now, latitude: 51.38, longitude: -3.12,
            observerName: nil, email: nil, notes: nil, notifyOnFutureSightings: false, photoFileNames: [])
    }

    @Test func newSightingsStartPending() {
        let sighting = makeSighting()
        #expect(sighting.state == .pending)
        #expect(sighting.attempts == 0)
        #expect(sighting.lastError == nil)
    }

    @Test func resetForRetryClearsTheFailure() {
        let sighting = makeSighting()
        sighting.state = .needsAttention
        sighting.attempts = 4
        sighting.nextAttemptAt = .now.addingTimeInterval(600)
        sighting.lastError = "The specie is not correct"

        sighting.resetForRetry()

        #expect(sighting.state == .pending)
        #expect(sighting.attempts == 0)
        #expect(sighting.nextAttemptAt == nil)
        #expect(sighting.lastError == nil)
    }

    @Test func statePersistsAndCanBeQueried() throws {
        let context = try makeContext()
        let waiting = makeSighting()
        let rejected = makeSighting()
        rejected.state = .needsAttention
        context.insert(waiting)
        context.insert(rejected)
        try context.save()

        let pendingRaw = PendingSighting.State.pending.rawValue
        let pending = try context.fetch(FetchDescriptor<PendingSighting>(predicate: #Predicate { $0.stateRaw == pendingRaw }))

        #expect(pending.count == 1)
        #expect(pending.first?.id == waiting.id)
    }

    @Test func photosAreStoredAndRemovedWithTheSighting() throws {
        let id = UUID()
        defer { OutboxFiles.remove(for: id) }

        let names = try OutboxFiles.savePhotos([Data([1, 2, 3]), Data([4, 5])], for: id)

        #expect(names == ["photo-1.jpg", "photo-2.jpg"])
        #expect(OutboxFiles.loadPhotos(named: names, for: id) == [Data([1, 2, 3]), Data([4, 5])])

        OutboxFiles.remove(for: id)
        #expect(OutboxFiles.loadPhotos(named: names, for: id).isEmpty)
    }

    @Test func payloadPointsAtTheStoredPhotos() throws {
        let sighting = makeSighting()
        sighting.photoFileNames = ["photo-1.jpg"]

        let payload = sighting.payload()

        #expect(payload.id == sighting.id)
        #expect(payload.submissionKey == sighting.id)
        #expect(payload.photoFiles == [OutboxFiles.url(of: "photo-1.jpg", for: sighting.id)])
    }

    @Test func payloadKeepsTheSavedDay() {
        let sighting = makeSighting()
        // An instant that no time zone would format as the saved day.
        sighting.sightingDate = Date(timeIntervalSince1970: 1_700_000_000)
        sighting.sightingDay = "2026-01-10"

        #expect(sighting.payload().day == "2026-01-10")
        #expect(sighting.displayDay == "10/01/2026")
    }

    @Test func startFreezesTheDayOfQueuedSightings() async throws {
        let context = try makeContext()
        let sighting = makeSighting()
        sighting.sightingDay = nil
        // Not pending, so starting the service does not upload it.
        sighting.state = .needsAttention
        context.insert(sighting)
        let service = makeService(context)

        await service.start()

        #expect(sighting.sightingDay == SubmissionFormatting.date(sighting.sightingDate))
    }

    @Test func editingWithoutChangingTheDateKeepsTheDay() throws {
        let context = try makeContext()
        let sighting = makeSighting()
        sighting.sightingDate = Date(timeIntervalSince1970: 1_700_000_000)
        sighting.sightingDay = "2026-01-10"
        context.insert(sighting)
        defer { OutboxFiles.remove(for: sighting.id) }
        let model = SightingFormModel(editing: sighting, defaultSpecies: "HerringGull")

        #expect(SubmissionFormatting.date(model.date) == "2026-01-10")
        try model.save(in: context, replacing: sighting)

        #expect(sighting.sightingDay == "2026-01-10")
    }

    @Test func changingTheDateUpdatesTheDay() throws {
        let context = try makeContext()
        let sighting = makeSighting()
        sighting.sightingDay = "2026-01-10"
        context.insert(sighting)
        defer { OutboxFiles.remove(for: sighting.id) }
        let model = SightingFormModel(editing: sighting, defaultSpecies: "HerringGull")

        model.date = Date(timeIntervalSince1970: 1_700_000_000)
        try model.save(in: context, replacing: sighting)

        #expect(sighting.sightingDay == SubmissionFormatting.date(model.date))
        #expect(sighting.sightingDay != "2026-01-10")
    }

    @Test func editingAFutureSavedDayShowsAndKeepsThatDay() throws {
        let context = try makeContext()
        let sighting = makeSighting()
        let savedDay = SubmissionFormatting.date(Date().addingTimeInterval(36 * 60 * 60))
        sighting.sightingDay = savedDay
        context.insert(sighting)
        defer { OutboxFiles.remove(for: sighting.id) }
        let model = SightingFormModel(editing: sighting, defaultSpecies: "HerringGull")

        #expect(SubmissionFormatting.date(model.date) == savedDay)
        #expect(model.date > Date())
        #expect(model.latestSelectableDate == model.date)

        model.coordinate = GeoPoint(latitude: 51.38, longitude: -3.12)
        model.validate(coloursAreFixed: false)
        #expect(model.errors[.date] == nil)
        try model.save(in: context, replacing: sighting)

        #expect(sighting.sightingDay == savedDay)
    }

    @Test func pickingALaterFutureDayIsRejected() {
        let sighting = makeSighting()
        let model = SightingFormModel(editing: sighting, defaultSpecies: "HerringGull")

        model.date = Date().addingTimeInterval(72 * 60 * 60)

        #expect(!model.validate(coloursAreFixed: false))
        #expect(model.errors[.date] == "The date cannot be in the future.")
    }

    @Test func newSightingsCannotPickFutureDays() {
        let model = SightingFormModel(defaultSpecies: "HerringGull")

        #expect(abs(model.latestSelectableDate.timeIntervalSinceNow) < 1)
    }

    private func makeService(_ context: ModelContext) -> UploadService {
        UploadService(context: context, network: NetworkMonitor(), baseURL: URL(string: "http://127.0.0.1:1")!)
    }

    private func result(
        _ id: UUID, status: Int? = nil, body: String = "", error: URLError.Code? = nil
    ) -> UploadResult {
        UploadResult(id: id, statusCode: status, retryAfter: nil, body: Data(body.utf8), transportError: error)
    }

    @Test func confirmedSightingsStayInTheHistoryWithoutPhotos() throws {
        let context = try makeContext()
        let sighting = makeSighting()
        sighting.photoFileNames = try OutboxFiles.savePhotos([Data([1])], for: sighting.id)
        sighting.state = .uploading
        context.insert(sighting)
        let service = makeService(context)

        service.handle(result(sighting.id, status: 201, body: #"{"spotId":7,"publicId":"abc","photoNames":[]}"#))

        #expect(try context.fetch(FetchDescriptor<PendingSighting>()).count == 1)
        #expect(sighting.state == .submitted)
        #expect(sighting.spotId == 7)
        #expect(sighting.publicId == "abc")
        #expect(sighting.submittedAt != nil)
        #expect(sighting.photoFileNames.isEmpty)
        #expect(!FileManager.default.fileExists(atPath: OutboxFiles.directory(for: sighting.id).path))

        // A late or repeated reply must not put it back in the queue.
        service.handle(result(sighting.id, status: 500))
        #expect(sighting.state == .submitted)
    }

    @Test func anUnreadableSuccessReplyIsNotTreatedAsSubmitted() throws {
        let context = try makeContext()
        let sighting = makeSighting()
        sighting.state = .uploading
        context.insert(sighting)
        let service = makeService(context)

        service.handle(result(sighting.id, status: 200, body: "<html>Sign in to Wi-Fi</html>"))

        #expect(sighting.state == .pending)
        #expect(sighting.nextAttemptAt != nil)
        #expect(sighting.submittedAt == nil)
    }

    @Test func aReusedKeyRejectionRotatesTheSubmissionKey() throws {
        let context = try makeContext()
        let sighting = makeSighting()
        sighting.state = .uploading
        context.insert(sighting)
        let service = makeService(context)

        service.handle(result(sighting.id, status: 422, body: #"{"detail":"This sighting was already recorded with different details.","code":"idempotency_key_reused"}"#))

        #expect(sighting.state == .needsAttention)
        #expect(sighting.submissionKey != nil)
        #expect(sighting.submissionKey != sighting.id)
        #expect(sighting.payload().submissionKey == sighting.submissionKey)
    }

    private let removedBody = #"{"detail":"This sighting was removed by an administrator.","code":"submission_deleted"}"#

    /// A sighting the server has just reported as removed by an administrator.
    private func makeRemovedSighting(in context: ModelContext, service: UploadService) -> PendingSighting {
        let sighting = makeSighting()
        sighting.state = .uploading
        context.insert(sighting)
        service.handle(result(sighting.id, status: 422, body: removedBody))
        return sighting
    }

    @Test func aDeletedSubmissionRejectionIsFinalAndKeepsTheKey() throws {
        let context = try makeContext()
        let service = makeService(context)

        let sighting = makeRemovedSighting(in: context, service: service)

        #expect(sighting.state == .needsAttention)
        #expect(sighting.isRemovedByAdministrator)
        #expect(sighting.submissionKey == nil)
        #expect(sighting.payload().submissionKey == sighting.id)
        #expect(sighting.lastError == "This sighting was removed by an administrator.")
        #expect(!sighting.canBeEdited)
    }

    @Test func retryDoesNotRequeueARemovedSighting() throws {
        let context = try makeContext()
        let service = makeService(context)
        let sighting = makeRemovedSighting(in: context, service: service)

        service.retry(sighting)

        #expect(sighting.state == .needsAttention)
        #expect(sighting.lastError == "This sighting was removed by an administrator.")
    }

    @Test func aLateReplyDoesNotRequeueARemovedSighting() throws {
        let context = try makeContext()
        let service = makeService(context)
        let sighting = makeRemovedSighting(in: context, service: service)

        service.handle(result(sighting.id, status: 500))

        #expect(sighting.state == .needsAttention)
        #expect(sighting.nextAttemptAt == nil)
    }

    @Test func savingAnEditDoesNotRequeueARemovedSighting() throws {
        let context = try makeContext()
        let service = makeService(context)
        let sighting = makeRemovedSighting(in: context, service: service)

        sighting.resetForRetry()

        #expect(sighting.state == .needsAttention)
        #expect(sighting.lastError == "This sighting was removed by an administrator.")
    }

    @Test func ordinaryRejectionsCanStillBeEdited() throws {
        let context = try makeContext()
        let sighting = makeSighting()
        sighting.state = .uploading
        context.insert(sighting)
        let service = makeService(context)

        service.handle(result(sighting.id, status: 422, body: #"{"detail":"The specie is not correct"}"#))

        #expect(sighting.state == .needsAttention)
        #expect(!sighting.isRemovedByAdministrator)
        #expect(sighting.canBeEdited)
    }

    @Test func aRemovedSightingCanBeDeleted() throws {
        let context = try makeContext()
        let service = makeService(context)
        let sighting = makeRemovedSighting(in: context, service: service)

        service.discard(sighting)

        #expect(try context.fetch(FetchDescriptor<PendingSighting>()).isEmpty)
    }

    @Test func anUnreachableServerKeepsTheSightingAndWaitsBeforeRetrying() throws {
        let context = try makeContext()
        let sighting = makeSighting()
        sighting.state = .uploading
        context.insert(sighting)
        let service = makeService(context)

        service.handle(result(sighting.id, error: .cannotConnectToHost))

        #expect(sighting.state == .pending)
        #expect((sighting.nextAttemptAt ?? .distantPast) > .now)
        #expect(sighting.attempts == 0)

        service.resumeNow()
        #expect(sighting.nextAttemptAt == nil)
        service.discard(sighting)
    }
}
