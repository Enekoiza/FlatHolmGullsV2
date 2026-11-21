import Foundation
import ImageIO

/// The date and position a photo was taken, read from its EXIF data to pre-fill the form.
struct PhotoMetadata: Equatable, Sendable {
    var date: Date?
    var coordinate: GeoPoint?

    static func read(from data: Data) -> PhotoMetadata {
        guard let source = CGImageSourceCreateWithData(data as CFData, nil),
              let properties = CGImageSourceCopyPropertiesAtIndex(source, 0, nil) as? [String: Any] else {
            return PhotoMetadata()
        }
        return parse(properties: properties)
    }

    /// Separate from `read` so it can be tested without an image file.
    static func parse(properties: [String: Any]) -> PhotoMetadata {
        var metadata = PhotoMetadata()

        if let exif = properties[kCGImagePropertyExifDictionary as String] as? [String: Any],
           let text = exif[kCGImagePropertyExifDateTimeOriginal as String] as? String {
            metadata.date = exifDateFormatter.date(from: text)
        }

        if let gps = properties[kCGImagePropertyGPSDictionary as String] as? [String: Any],
           let latitude = gps[kCGImagePropertyGPSLatitude as String] as? Double,
           let longitude = gps[kCGImagePropertyGPSLongitude as String] as? Double {
            let latitudeRef = gps[kCGImagePropertyGPSLatitudeRef as String] as? String
            let longitudeRef = gps[kCGImagePropertyGPSLongitudeRef as String] as? String

            let signedLatitude = latitudeRef == "S" ? -latitude : latitude
            let signedLongitude = longitudeRef == "W" ? -longitude : longitude

            if (-90...90).contains(signedLatitude), (-180...180).contains(signedLongitude),
               !(signedLatitude == 0 && signedLongitude == 0) {
                metadata.coordinate = GeoPoint(latitude: signedLatitude, longitude: signedLongitude)
            }
        }

        return metadata
    }

    /// EXIF stores local time with no time zone, in the form `2026:01:10 14:32:05`.
    private static var exifDateFormatter: DateFormatter {
        let formatter = DateFormatter()
        formatter.locale = Locale(identifier: "en_US_POSIX")
        formatter.calendar = Calendar(identifier: .gregorian)
        formatter.timeZone = .current
        formatter.dateFormat = "yyyy:MM:dd HH:mm:ss"
        return formatter
    }
}
