import UIKit

/// SwiftUI has no hook for background URL-session events, so a small app delegate passes them on.
/// iOS calls this when the app is relaunched in the background to report finished uploads.
final class AppDelegate: NSObject, UIApplicationDelegate {
    func application(
        _ application: UIApplication,
        handleEventsForBackgroundURLSession identifier: String,
        completionHandler: @escaping () -> Void
    ) {
        BackgroundUploader.shared.setSystemCompletionHandler(completionHandler)
    }
}
