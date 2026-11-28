import Foundation

/// One entry of `GET /news`. The body is HTML, sanitised by the server before storage.
struct NewsItem: Decodable, Identifiable, Hashable, Sendable {
    let id: Int
    let title: String
    let body: String
    let createdDisplay: String
}

/// `GET /statistics`.
struct StatisticsResult: Decodable, Sendable {
    struct Year: Decodable, Identifiable, Sendable {
        let year: Int
        let sightings: Int
        var id: Int { year }
    }

    struct Country: Decodable, Identifiable, Sendable {
        let country: String
        let visitors: Int
        var id: String { country }
        var name: String { country.isEmpty ? "Unknown" : country }
    }

    struct OldestBird: Decodable, Identifiable, Sendable {
        let ring: String
        let colourRingCode: String
        let colourRingColour: String?
        let ringedYear: Int
        let yearsSinceRinging: Int
        var id: String { ring }
    }

    let sightingsByYear: [Year]
    let visitorCountries: [Country]
    let oldestLivingBirds: [OldestBird]
}

/// `GET /birds/lookup`.
struct BirdLookupResponse: Decodable, Sendable {
    let birds: [BirdRecord]
}

struct BirdRecord: Decodable, Identifiable, Hashable, Sendable {
    let bird: BirdDetails
    let sightings: [BirdSighting]
    let photos: [BirdPhoto]
    var id: String { bird.publicId }
}

struct BirdDetails: Decodable, Hashable, Sendable {
    let publicId: String
    let species: String?
    let alive: Bool
    let age: String?
    let colourRingCode: String?
    let colourRingColour: String?
    let latitude: Double?
    let longitude: Double?
    let placeName: String?
    let ringedDateDisplay: String?

    /// "{colour} {code}", as on the website, or the public id for a bird without a colour ring.
    var displayRing: String {
        guard let colourRingCode, !colourRingCode.isEmpty else { return publicId }
        return [colourRingColour, colourRingCode].compactMap(\.self).filter { !$0.isEmpty }.joined(separator: " ")
    }
}

struct BirdSighting: Decodable, Hashable, Sendable {
    let spotId: Int
    let sightedDateUtc: String
    let sightedDateDisplay: String
    let latitude: Double?
    let longitude: Double?
    let placeName: String?
}

struct BirdPhoto: Decodable, Identifiable, Hashable, Sendable {
    let id: Int
    let url: String
    let spotId: Int?
}

/// Which bird to ask `GET /birds/lookup` for.
enum BirdQuery: Hashable, Sendable {
    case publicId(String)
    case colourRing(code: String, colour: String?)
    case metalRing(String)

    var items: [URLQueryItem] {
        switch self {
        case .publicId(let id):
            [URLQueryItem(name: "publicId", value: id)]
        case .colourRing(let code, let colour):
            [URLQueryItem(name: "colourRingCode", value: code)]
                + (colour.map { [URLQueryItem(name: "colourRingColour", value: $0)] } ?? [])
        case .metalRing(let code):
            [URLQueryItem(name: "metalRing", value: code)]
        }
    }
}

/// Great-circle distance from the colony, using the same centre point as the website.
enum Colony {
    static let latitude = 51.3783
    static let longitude = -3.1206

    static func distanceInKilometres(latitude lat: Double, longitude lon: Double) -> Double {
        let radians = Double.pi / 180
        let dLat = (lat - latitude) * radians
        let dLon = (lon - longitude) * radians
        let a = pow(sin(dLat / 2), 2) + cos(latitude * radians) * cos(lat * radians) * pow(sin(dLon / 2), 2)
        return 2 * 6371 * asin(sqrt(a))
    }
}
