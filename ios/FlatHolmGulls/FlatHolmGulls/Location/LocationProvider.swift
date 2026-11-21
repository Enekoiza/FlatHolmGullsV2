import CoreLocation
import Foundation

/// A one-shot "where am I?" using the iOS 18 location APIs, which ask for permission themselves.
@MainActor
struct LocationProvider {
    enum LocationError: LocalizedError {
        case denied
        case unavailable
        case timedOut

        var errorDescription: String? {
            switch self {
            case .denied:
                "Location access is switched off. You can allow it in Settings, or drop a pin on the map instead."
            case .unavailable, .timedOut:
                "Your location could not be found. Try again, or drop a pin on the map instead."
            }
        }
    }

    func currentLocation(timeout: Duration = .seconds(20)) async throws -> GeoPoint {
        let session = CLServiceSession(authorization: .whenInUse)
        defer { session.invalidate() }

        return try await withThrowingTaskGroup(of: GeoPoint.self) { group in
            group.addTask {
                for try await update in CLLocationUpdate.liveUpdates() {
                    if update.authorizationDenied || update.authorizationDeniedGlobally {
                        throw LocationError.denied
                    }
                    if let location = update.location {
                        return GeoPoint(
                            latitude: location.coordinate.latitude,
                            longitude: location.coordinate.longitude)
                    }
                }
                throw LocationError.unavailable
            }
            group.addTask {
                try await Task.sleep(for: timeout)
                throw LocationError.timedOut
            }

            defer { group.cancelAll() }
            guard let first = try await group.next() else { throw LocationError.unavailable }
            return first
        }
    }
}
