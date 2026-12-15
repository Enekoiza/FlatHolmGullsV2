import Foundation
import Observation
import PhotosUI
import SwiftData
import SwiftUI

struct DraftPhoto: Identifiable {
    let id = UUID()
    /// Already converted to a JPEG that fits the API's limits.
    let jpeg: Data
    let thumbnail: UIImage
}

/// State and rules for the sighting form. Creating a new sighting and editing a rejected one use
/// the same model.
@MainActor
@Observable
final class SightingFormModel {
    enum Field: Hashable {
        case ring, colour, date, location
    }

    var ringCode = ""
    var species = ""
    var date = Date()
    var colour = ""
    var observerName = ""
    var email = ""
    var rememberDetails = false
    var notifyOnFutureSightings = false
    var status = "Alive"
    var notes = ""
    var coordinate: GeoPoint?
    var photos: [DraftPhoto] = []

    var errors: [Field: String] = [:]
    var isProcessingPhotos = false
    var isLocating = false
    var locationMessage: String?
    var coordinateEntryError: String?

    private(set) var editingID: UUID?

    /// The date shown when editing began, and the day saved with it. An untouched date keeps its day.
    private var originalDate: Date?
    private var originalDay: String?

    var hasEmail: Bool {
        !email.trimmingCharacters(in: .whitespaces).isEmpty
    }

    var remainingPhotoSlots: Int {
        max(AppConfig.maxPhotos - photos.count, 0)
    }

    /// The latest day the picker offers: today, or the saved day when editing a sighting saved in a time zone that is already on a later day.
    var latestSelectableDate: Date { max(Date(), originalDate ?? .distantPast) }

    init(editing sighting: PendingSighting? = nil, defaultSpecies: String, defaultStatus: String = "Alive") {
        species = defaultSpecies
        status = defaultStatus

        if let sighting {
            editingID = sighting.id
            ringCode = sighting.colourRingCode
            species = sighting.species
            let savedDay = sighting.sightingDay ?? SubmissionFormatting.date(sighting.sightingDate)
            date = SubmissionFormatting.date(fromDay: savedDay) ?? sighting.sightingDate
            originalDate = date
            originalDay = savedDay
            colour = sighting.ringColour
            observerName = sighting.observerName ?? ""
            email = sighting.email ?? ""
            notifyOnFutureSightings = sighting.notifyOnFutureSightings
            status = sighting.status
            notes = sighting.notes ?? ""
            coordinate = GeoPoint(latitude: sighting.latitude, longitude: sighting.longitude)
            rememberDetails = RememberedDetails.load() != nil

            photos = OutboxFiles.loadPhotos(named: sighting.photoFileNames, for: sighting.id).compactMap { data in
                ImageProcessing.thumbnail(from: data).map { DraftPhoto(jpeg: data, thumbnail: $0) }
            }
        } else if let remembered = RememberedDetails.load() {
            observerName = remembered.name
            email = remembered.email
            rememberDetails = true
        }
    }

    // MARK: Photos

    func addPhotos(from items: [PhotosPickerItem]) async {
        isProcessingPhotos = true
        defer { isProcessingPhotos = false }

        for item in items.prefix(remainingPhotoSlots) {
            guard let data = try? await item.loadTransferable(type: Data.self) else { continue }
            let metadata = PhotoMetadata.read(from: data)
            await addPhoto(data: data, metadata: metadata)
        }
    }

    func addCameraPhoto(_ data: Data) async {
        isProcessingPhotos = true
        defer { isProcessingPhotos = false }
        date = Date()
        await addPhoto(data: data, metadata: PhotoMetadata())
    }

    private func addPhoto(data: Data, metadata: PhotoMetadata) async {
        guard remainingPhotoSlots > 0 else { return }

        let prepared = await Task.detached(priority: .userInitiated) { () -> (Data, UIImage)? in
            guard let jpeg = ImageProcessing.prepareJPEG(from: data),
                  let thumbnail = ImageProcessing.thumbnail(from: jpeg) else { return nil }
            return (jpeg, thumbnail)
        }.value

        guard let (jpeg, thumbnail) = prepared else {
            locationMessage = "One of the photos could not be read."
            return
        }
        photos.append(DraftPhoto(jpeg: jpeg, thumbnail: thumbnail))

        // Use the first photo's own date and position, unless the person has already chosen them.
        if let photoDate = metadata.date, photos.count == 1 {
            date = min(photoDate, Date())
        }
        if let point = metadata.coordinate, coordinate == nil {
            coordinate = point
            errors[.location] = nil
            locationMessage = "Location taken from the photo."
        }
    }

    func removePhoto(_ photo: DraftPhoto) {
        photos.removeAll { $0.id == photo.id }
    }

    // MARK: Location

    func useCurrentLocation() async {
        isLocating = true
        locationMessage = nil
        defer { isLocating = false }

        do {
            coordinate = try await LocationProvider().currentLocation()
            errors[.location] = nil
            coordinateEntryError = nil
            locationMessage = "Using your current location."
        } catch {
            locationMessage = error.localizedDescription
        }
    }

    func setPin(_ point: GeoPoint) {
        coordinate = point
        errors[.location] = nil
        locationMessage = nil
        coordinateEntryError = nil
    }

    /// Places the pin from coordinates typed by hand. Returns false, leaving the pin where it was,
    /// when the text is not a valid position. Blank text is ignored without an error message.
    @discardableResult
    func applyTypedCoordinates(_ text: String) -> Bool {
        guard !text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else { return false }
        guard let point = CoordinateParser.parse(text) else {
            coordinateEntryError = "Enter coordinates as decimal degrees or degrees, minutes, seconds (N/S/E/W)."
            return false
        }
        setPin(point)
        return true
    }

    // MARK: Validation

    @discardableResult
    func validate(coloursAreFixed: Bool) -> Bool {
        var found: [Field: String] = [:]

        let code = ringCode.trimmingCharacters(in: .whitespaces)
        if code.isEmpty {
            found[.ring] = "Please enter the colour ring code."
        } else if !RingCodeValidator.isValid(code) {
            found[.ring] = "The format of the colour ring code is not correct."
        }

        if colour.trimmingCharacters(in: .whitespaces).isEmpty {
            found[.colour] = coloursAreFixed ? "Please choose the ring colour." : "Please enter the ring colour."
        } else if colour.count > 20 {
            found[.colour] = "The ring colour must be 20 characters or fewer."
        }

        // The untouched saved day is exempt: it was valid where it was recorded.
        if date != originalDate && date > Date().addingTimeInterval(24 * 60 * 60) {
            found[.date] = "The date cannot be in the future."
        }

        if coordinate == nil {
            found[.location] = "Please drop a pin on the map or use your location."
        }

        errors = found
        return found.isEmpty
    }

    // MARK: Remembered details

    /// Like the website: switching the setting off forgets the details straight away, without saving a sighting.
    func rememberDetailsChanged(to isOn: Bool) {
        if !isOn { RememberedDetails.clear() }
    }

    // MARK: Saving

    /// Writes the sighting (new, or a corrected one passed as `existing`) to the outbox and puts
    /// it back in the queue. Nothing here touches the network.
    func save(in context: ModelContext, replacing existing: PendingSighting?) throws {
        guard let coordinate else { return }

        let id = existing?.id ?? UUID()
        let fileNames = try OutboxFiles.savePhotos(photos.map(\.jpeg), for: id)

        let trimmedEmail = email.trimmingCharacters(in: .whitespaces)
        let trimmedName = observerName.trimmingCharacters(in: .whitespaces)
        let trimmedNotes = notes.trimmingCharacters(in: .whitespacesAndNewlines)

        let sighting: PendingSighting
        if let existing {
            sighting = existing
        } else {
            sighting = PendingSighting(
                id: id,
                colourRingCode: "", ringColour: "", status: "", species: "",
                sightingDate: date, latitude: 0, longitude: 0,
                observerName: nil, email: nil, notes: nil,
                notifyOnFutureSightings: false, photoFileNames: [])
            context.insert(sighting)
        }

        sighting.colourRingCode = ringCode.trimmingCharacters(in: .whitespaces).uppercased()
        sighting.ringColour = colour.trimmingCharacters(in: .whitespaces)
        sighting.status = status
        sighting.species = species
        sighting.sightingDate = date
        sighting.sightingDay = (date == originalDate ? originalDay : nil) ?? SubmissionFormatting.date(date)
        sighting.latitude = coordinate.latitude
        sighting.longitude = coordinate.longitude
        sighting.observerName = trimmedName.isEmpty ? nil : trimmedName
        sighting.email = trimmedEmail.isEmpty ? nil : trimmedEmail
        sighting.notes = trimmedNotes.isEmpty ? nil : trimmedNotes
        // Like the website, the opt-in only counts when there is an address to write to.
        sighting.notifyOnFutureSightings = hasEmail && notifyOnFutureSightings
        sighting.photoFileNames = fileNames
        sighting.resetForRetry()

        try context.save()

        // When correcting a rejected sighting the fields show that sighting's own name and email, so they
        // only become the remembered details if nothing is remembered yet (for example, the setting was
        // switched on during this edit). Switching it off still forgets them straight away.
        if !rememberDetails {
            RememberedDetails.clear()
        } else if editingID == nil || RememberedDetails.load() == nil {
            RememberedDetails.save(.init(name: trimmedName, email: trimmedEmail))
        }
    }
}
