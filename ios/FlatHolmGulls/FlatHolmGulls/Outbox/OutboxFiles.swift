import Foundation

/// Where a pending sighting's photos and its upload body live on disk.
///
/// Photos are copied into the app's own storage (not referenced from the Photos library), so a
/// sighting survives the user deleting the original picture. Files use
/// `completeUntilFirstUserAuthentication` protection: encrypted at rest, but still readable by
/// the background upload session while the phone is locked after its first unlock.
enum OutboxFiles {
    static var root: URL {
        let base = (try? FileManager.default.url(
            for: .applicationSupportDirectory, in: .userDomainMask, appropriateFor: nil, create: true))
            ?? FileManager.default.temporaryDirectory
        return base.appending(path: "Outbox", directoryHint: .isDirectory)
    }

    static func directory(for id: UUID) -> URL {
        root.appending(path: id.uuidString, directoryHint: .isDirectory)
    }

    static func url(of fileName: String, for id: UUID) -> URL {
        directory(for: id).appending(path: fileName)
    }

    /// The multipart body for the upload; deleted together with the sighting's folder.
    static func bodyFile(for id: UUID) -> URL {
        directory(for: id).appending(path: "upload-body.tmp")
    }

    /// Writes the photos for a sighting, replacing any it already had, and returns their names.
    static func savePhotos(_ photos: [Data], for id: UUID) throws -> [String] {
        let directory = directory(for: id)
        try? FileManager.default.removeItem(at: directory)
        try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)

        var names: [String] = []
        for (index, data) in photos.enumerated() {
            let name = "photo-\(index + 1).jpg"
            try data.write(to: directory.appending(path: name), options: [.atomic, .completeFileProtectionUntilFirstUserAuthentication])
            names.append(name)
        }
        return names
    }

    static func loadPhotos(named names: [String], for id: UUID) -> [Data] {
        names.compactMap { try? Data(contentsOf: url(of: $0, for: id)) }
    }

    static func remove(for id: UUID) {
        try? FileManager.default.removeItem(at: directory(for: id))
    }
}
