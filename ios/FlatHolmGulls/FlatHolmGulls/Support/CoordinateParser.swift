import Foundation

/// Reads coordinates typed by hand, as decimal degrees ("51.3783, -3.1206") or as degrees,
/// minutes and seconds with hemisphere letters (`40°38'49.0"N 8°45'26.0"W`). Mirrors the
/// website's `parseCoordinates`, and also accepts a space instead of the comma and the curly
/// quotes the iOS keyboard types.
enum CoordinateParser {
    private static let decimalPattern = #"^(-?\d+(?:\.\d+)?)\s*(?:,\s*|\s+)(-?\d+(?:\.\d+)?)$"#
    private static let dmsPattern =
        #"^(\d{1,3})°\s*(\d{1,2})'\s*(\d{1,2}(?:\.\d+)?)"?\s*([NSns])\s+(\d{1,3})°\s*(\d{1,2})'\s*(\d{1,2}(?:\.\d+)?)"?\s*([EWew])$"#

    static func parse(_ text: String) -> GeoPoint? {
        let cleaned = text
            .trimmingCharacters(in: .whitespacesAndNewlines)
            .replacingOccurrences(of: "’", with: "'")
            .replacingOccurrences(of: "′", with: "'")
            .replacingOccurrences(of: "”", with: "\"")
            .replacingOccurrences(of: "“", with: "\"")
            .replacingOccurrences(of: "″", with: "\"")

        if let groups = captures(decimalPattern, in: cleaned),
           let latitude = Double(groups[0]), let longitude = Double(groups[1]) {
            return point(latitude, longitude)
        }

        if let groups = captures(dmsPattern, in: cleaned) {
            return dmsPoint(groups)
        }
        return nil
    }

    private static func dmsPoint(_ g: [String]) -> GeoPoint? {
        guard let latDeg = Double(g[0]), let latMin = Double(g[1]), let latSec = Double(g[2]),
              let lonDeg = Double(g[4]), let lonMin = Double(g[5]), let lonSec = Double(g[6]),
              [latMin, latSec, lonMin, lonSec].allSatisfy({ $0 < 60 }) else { return nil }

        let latitude = latDeg + latMin / 60 + latSec / 3600
        let longitude = lonDeg + lonMin / 60 + lonSec / 3600
        let south = g[3].uppercased() == "S"
        let west = g[7].uppercased() == "W"
        return point(south ? -latitude : latitude, west ? -longitude : longitude)
    }

    private static func point(_ latitude: Double, _ longitude: Double) -> GeoPoint? {
        guard latitude.isFinite, longitude.isFinite,
              (-90...90).contains(latitude), (-180...180).contains(longitude) else { return nil }
        return GeoPoint(latitude: latitude, longitude: longitude)
    }

    private static func captures(_ pattern: String, in text: String) -> [String]? {
        guard let regex = try? NSRegularExpression(pattern: pattern) else { return nil }
        let range = NSRange(text.startIndex..., in: text)
        guard let match = regex.firstMatch(in: text, range: range) else { return nil }
        return (1..<match.numberOfRanges).compactMap { index in
            Range(match.range(at: index), in: text).map { String(text[$0]) }
        }
    }
}
