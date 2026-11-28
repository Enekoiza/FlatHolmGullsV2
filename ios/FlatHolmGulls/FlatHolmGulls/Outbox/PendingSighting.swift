import Foundation
import SwiftData

/// A sighting saved on this device. It is both the app's outbox and its history: the form writes
/// one of these and returns at once, and the upload service works through them whenever there is
/// a connection. Once the server accepts it, the record stays as history and its photos are deleted.
@Model
final class PendingSighting {
    enum State: String {
        /// Waiting for a connection, a retry time, or its turn.
        case pending
        /// Handed to the background upload session.
        case uploading
        /// The server rejected it (for example, an unknown ring). The person must edit or delete it
        /// (or only delete it, if an administrator removed it).
        case needsAttention
        /// The server confirmed it. Kept only as history; never sent again.
        case submitted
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
    /// The calendar day (`yyyy-MM-dd`) fixed when the sighting was saved, so every upload sends the
    /// same one even if the phone changes time zone. Nil only on sightings queued by older versions.
    var sightingDay: String?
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

    /// Filled in from the server's reply.
    var submittedAt: Date?
    var publicId: String?
    var spotId: Int?

    /// Sent as the Idempotency-Key. Nil means the sighting's own id; replaced only after the
    /// server reports the key was already used for different details.
    var submissionKey: UUID?

    /// Set when the server reports an administrator removed this sighting. Removal is final: it can
    /// no longer be edited or sent again, only deleted. Nil on sightings saved by older versions.
    var removedByAdministrator: Bool?

    var state: State {
        get { State(rawValue: stateRaw) ?? .pending }
        set { stateRaw = newValue.rawValue }
    }

    var isRemovedByAdministrator: Bool {
        removedByAdministrator == true
    }

    var canBeEdited: Bool {
        state == .needsAttention && !isRemovedByAdministrator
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
        self.sightingDay = SubmissionFormatting.date(sightingDate)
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
            submissionKey: submissionKey ?? id,
            colourRingCode: colourRingCode,
            ringColour: ringColour,
            status: status,
            species: species,
            day: sightingDay ?? SubmissionFormatting.date(sightingDate),
            latitude: latitude,
            longitude: longitude,
            observerName: observerName,
            email: email,
            notes: notes,
            notifyOnFutureSightings: notifyOnFutureSightings,
            photoFiles: photoFileNames.map { OutboxFiles.url(of: $0, for: id) })
    }

    /// The sighting's day as shown to the person, `dd/MM/yyyy`.
    var displayDay: String {
        SubmissionFormatting.displayDay(sightingDay ?? SubmissionFormatting.date(sightingDate))
    }

    /// Fixes the day of a sighting queued before the day was stored.
    func freezeSightingDay() {
        if sightingDay == nil {
            sightingDay = SubmissionFormatting.date(sightingDate)
        }
    }

    /// Records the server's confirmation. The photos are dropped; the caller removes the files.
    func markSubmitted(_ response: SubmitSightingResponse, at date: Date = .now) {
        state = .submitted
        submittedAt = date
        publicId = response.publicId
        spotId = response.spotId
        photoFileNames = []
        nextAttemptAt = nil
        lastError = nil
    }

    /// Puts a rejected or stuck sighting back in the queue. A sighting an administrator removed
    /// stays where it is.
    func resetForRetry() {
        guard !isRemovedByAdministrator else { return }
        state = .pending
        attempts = 0
        nextAttemptAt = nil
        lastError = nil
    }
}
