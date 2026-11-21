import Foundation
import Network
import Observation

/// Tells the UI whether the phone has a route to the internet, and nudges the upload service the
/// moment one appears. It is only a hint: iOS can report "online" on a signal too weak to upload,
/// so the upload service still relies on real request results, retries and back-off.
@MainActor
@Observable
final class NetworkMonitor {
    private(set) var isOnline = true

    @ObservationIgnored var onBecameOnline: (() -> Void)?
    @ObservationIgnored private let monitor = NWPathMonitor()

    init() {
        monitor.pathUpdateHandler = { [weak self] path in
            let online = path.status == .satisfied
            Task { @MainActor in
                self?.update(online: online)
            }
        }
        monitor.start(queue: DispatchQueue(label: "FlatHolmGulls.network-monitor"))
    }

    private func update(online: Bool) {
        let cameBack = online && !isOnline
        isOnline = online
        if cameBack {
            onBecameOnline?()
        }
    }
}
