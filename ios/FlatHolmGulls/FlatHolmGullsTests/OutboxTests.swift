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
        #expect(payload.photoFiles == [OutboxFiles.url(of: "photo-1.jpg", for: sighting.id)])
    }
}
