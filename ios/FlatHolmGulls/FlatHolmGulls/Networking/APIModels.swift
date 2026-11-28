import Foundation

struct ReferenceOption: Codable, Hashable, Sendable {
    let value: String
    let label: String
}

/// `GET /reference`.
struct ReferenceDataResponse: Codable, Sendable {
    let statuses: [ReferenceOption]
    let species: [ReferenceOption]
}

/// One entry of `GET /ring-colours`.
struct RingColour: Codable, Hashable, Sendable {
    let name: String
    let enabled: Bool
    let sortOrder: Int
}

/// `201 Created` body of `POST /sightings`.
struct SubmitSightingResponse: Codable, Sendable {
    let spotId: Int
    let publicId: String
    let photoNames: [String]
}

/// RFC 7807 body the API returns for 400 and 422 responses.
struct ProblemDetails: Decodable, Sendable {
    let title: String?
    let detail: String?
    let errors: [String: [String]]?
    let code: String?

    /// A single message fit to show a person.
    var message: String {
        if let errors, !errors.isEmpty {
            let lines = errors.keys.sorted().flatMap { key in
                (errors[key] ?? []).map { $0 }
            }
            if !lines.isEmpty {
                return lines.joined(separator: "\n")
            }
        }
        return detail ?? title ?? "The server could not accept this sighting."
    }
}
