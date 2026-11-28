import Foundation

/// Everything needed to send one sighting, as plain values (no SwiftData objects), so building
/// the request is easy to test and safe to hand between threads.
struct SightingPayload: Sendable {
    let id: UUID
    let submissionKey: UUID
    let colourRingCode: String
    let ringColour: String
    let status: String
    let species: String
    /// The calendar day the bird was seen, as `yyyy-MM-dd`.
    let day: String
    let latitude: Double
    let longitude: Double
    let observerName: String?
    let email: String?
    let notes: String?
    let notifyOnFutureSightings: Bool
    let photoFiles: [URL]
}

enum SubmissionRequestFactory {
    /// Writes the multipart body to `bodyFile` and returns the matching request.
    ///
    /// The sighting's submission key is sent as `Idempotency-Key`, so if an upload reaches the
    /// server but the reply is lost, the retry gets the original result back instead of a duplicate record.
    static func build(_ payload: SightingPayload, baseURL: URL, bodyFile: URL) throws -> URLRequest {
        var parts: [MultipartBodyBuilder.Part] = [
            .text("ColourRingCode", payload.colourRingCode),
            .text("RingColour", payload.ringColour),
            .text("Status", payload.status),
            .text("Species", payload.species),
            .text("Date", payload.day),
            .text("Latitude", SubmissionFormatting.coordinate(payload.latitude)),
            .text("Longitude", SubmissionFormatting.coordinate(payload.longitude)),
            .text("NotifyOnFutureSightings", payload.notifyOnFutureSightings ? "true" : "false"),
        ]

        if let name = payload.observerName, !name.isEmpty {
            parts.append(.text("ObserverName", name))
        }
        if let email = payload.email, !email.isEmpty {
            parts.append(.text("Email", email))
        }
        if let notes = payload.notes, !notes.isEmpty {
            parts.append(.text("Notes", notes))
        }

        for (index, url) in payload.photoFiles.enumerated() {
            parts.append(.file("Photos", url: url, filename: "photo-\(index + 1).jpg", mimeType: "image/jpeg"))
        }

        let builder = MultipartBodyBuilder()
        try builder.write(parts, to: bodyFile)

        var request = URLRequest(url: baseURL.appending(path: "sightings"))
        request.httpMethod = "POST"
        request.timeoutInterval = 120
        request.setValue(builder.contentType, forHTTPHeaderField: "Content-Type")
        request.setValue("application/json", forHTTPHeaderField: "Accept")
        request.setValue(payload.submissionKey.uuidString, forHTTPHeaderField: "Idempotency-Key")
        return request
    }
}

enum SubmissionFormatting {
    /// The calendar day the observer saw the bird, in their own time zone, as `yyyy-MM-dd`.
    static func date(_ date: Date, timeZone: TimeZone = .current) -> String {
        let formatter = DateFormatter()
        formatter.locale = Locale(identifier: "en_US_POSIX")
        formatter.calendar = Calendar(identifier: .gregorian)
        formatter.timeZone = timeZone
        formatter.dateFormat = "yyyy-MM-dd"
        return formatter.string(from: date)
    }

    /// Midday on a `yyyy-MM-dd` day in the given time zone, for showing it in a date picker.
    static func date(fromDay day: String, timeZone: TimeZone = .current) -> Date? {
        let formatter = DateFormatter()
        formatter.locale = Locale(identifier: "en_US_POSIX")
        formatter.calendar = Calendar(identifier: .gregorian)
        formatter.timeZone = timeZone
        formatter.dateFormat = "yyyy-MM-dd HH"
        return formatter.date(from: "\(day) 12")
    }

    /// Turns `yyyy-MM-dd` into `dd/MM/yyyy`.
    static func displayDay(_ day: String) -> String {
        day.split(separator: "-").reversed().joined(separator: "/")
    }

    /// Six decimal places with a `.` separator whatever the phone's region is (the API stores
    /// `decimal(9,6)` and parses with the invariant culture).
    static func coordinate(_ value: Double) -> String {
        String(format: "%.6f", locale: Locale(identifier: "en_US_POSIX"), value)
    }
}
