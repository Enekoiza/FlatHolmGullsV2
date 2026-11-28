import Foundation
import SwiftData

/// A sighting saved on this device, waiting to be uploaded. It is the app's outbox: the form
/// writes one of these and returns at once, and the upload service works through them whenever
/// there is a connection. A record is deleted as soon as the server accepts it.
@Model
final class PendingSighting {
    enum State: String {
        /// Waiting for a connection, a retry time, or its turn.
        case pending
        /// Handed to the background upload session.
        case uploading
        /// The server rejected it (for example, an unknown ring). The person must edit or delete it.
        case needsAttention
    }

    @Attribute(.unique) var id: UUID
    var createdAt: Date

    var colourRingCode: String
    var ringColour: String
    /// `Alive` or `Dead`, as the API names them.
    var status: String
    /// An API species value such as `HerringGull`.
    var species: String
    var sightingDate: Date
    var latitude: Double
    var longitude: Double
    var observerName: String?
    var email: String?
    var notes: String?
    var notifyOnFutureSightings: Bool

    /// File names inside this sighting's folder in the outbox directory.
    var photoFileNames: [String]

    var stateRaw: String
    var attempts: Int
    var nextAttemptAt: Date?
    var lastError: String?

    var state: State {
        get { State(rawValue: stateRaw) ?? .pending }
        set { stateRaw = newValue.rawValue }
    }

    init(
        id: UUID = UUID(),
        createdAt: Date = .now,
        colourRingCode: String,
        ringColour: String,
        status: String,
        species: String,
        sightingDate: Date,
        latitude: Double,
        longitude: Double,
        observerName: String?,
        email: String?,
        notes: String?,
        notifyOnFutureSightings: Bool,
        photoFileNames: [String]
    ) {
        self.id = id
        self.createdAt = createdAt
        self.colourRingCode = colourRingCode
        self.ringColour = ringColour
        self.status = status
        self.species = species
        self.sightingDate = sightingDate
        self.latitude = latitude
        self.longitude = longitude
        self.observerName = observerName
        self.email = email
        self.notes = notes
        self.notifyOnFutureSightings = notifyOnFutureSightings
        self.photoFileNames = photoFileNames
        self.stateRaw = State.pending.rawValue
        self.attempts = 0
        self.nextAttemptAt = nil
        self.lastError = nil
    }

    func payload() -> SightingPayload {
        SightingPayload(
            id: id,
            colourRingCode: colourRingCode,
            ringColour: ringColour,
            status: status,
            species: species,
            date: sightingDate,
            latitude: latitude,
            longitude: longitude,
            observerName: observerName,
            email: email,
            notes: notes,
            notifyOnFutureSightings: notifyOnFutureSightings,
            photoFiles: photoFileNames.map { OutboxFiles.url(of: $0, for: id) })
    }

    /// Puts a rejected or stuck sighting back in the queue.
    func resetForRetry() {
        state = .pending
        attempts = 0
        nextAttemptAt = nil
        lastError = nil
    }
}
