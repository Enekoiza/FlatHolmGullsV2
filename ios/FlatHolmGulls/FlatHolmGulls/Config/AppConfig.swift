import Foundation

/// Build-time and server-mirrored settings.
///
/// The two base URLs come from `Info.plist`, which in turn reads them from the Debug/Release
/// `.xcconfig` files, so Debug can point at a local or staging API and Release at production.
enum AppConfig {
    static let apiBaseURL: URL = url(forInfoKey: "API_BASE_URL", fallback: "http://localhost:5297")
    static let webBaseURL: URL = url(forInfoKey: "WEB_BASE_URL", fallback: "https://flatholmgulls.com")

    /// Mirrors `Upload:MaxFileCount` in the API's appsettings.
    static let maxPhotos = 5

    /// The API rejects photos over 5 MB (`Upload:MaxFileSizeBytes`); stay a little under it.
    static let maxPhotoBytes = 4_800_000

    /// The API allows 10 submissions per minute per IP. One every 6.5 seconds stays under that.
    static let minimumSpacingBetweenUploads: TimeInterval = 6.5

    /// Where the map opens when no location is known yet: Flat Holm.
    static let defaultMapCenter = GeoPoint(latitude: 51.3775, longitude: -3.1180)

    static func webURL(path: String) -> URL {
        webBaseURL.appending(path: path)
    }

    private static func url(forInfoKey key: String, fallback: String) -> URL {
        let raw = Bundle.main.object(forInfoDictionaryKey: key) as? String
        // An unresolved `$(API_BASE_URL)` means the .xcconfig was not assigned to the target.
        if let raw, !raw.isEmpty, !raw.contains("$("), let url = URL(string: raw) {
            return url
        }
        return URL(string: fallback)!
    }
}

struct GeoPoint: Equatable, Sendable, Codable {
    var latitude: Double
    var longitude: Double
}
