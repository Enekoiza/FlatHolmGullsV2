import SwiftData
import SwiftUI

@main
struct FlatHolmGullsApp: App {
    @UIApplicationDelegateAdaptor(AppDelegate.self) private var appDelegate

    private let container: ModelContainer
    @State private var network: NetworkMonitor
    @State private var reference: ReferenceStore
    @State private var uploads: UploadService
    @Environment(\.scenePhase) private var scenePhase

    init() {
        let container: ModelContainer
        do {
            container = try ModelContainer(for: PendingSighting.self)
        } catch {
            // The outbox is the app's whole purpose; without it there is nothing to fall back to.
            fatalError("Could not open the on-device outbox: \(error)")
        }
        self.container = container

        let network = NetworkMonitor()
        _network = State(initialValue: network)
        _reference = State(initialValue: ReferenceStore())
        _uploads = State(initialValue: UploadService(context: container.mainContext, network: network))
    }

    var body: some Scene {
        WindowGroup {
            RootView()
                .environment(network)
                .environment(reference)
                .environment(uploads)
                .tint(Theme.Colour.rust)
                .task {
                    await uploads.start()
                    await reference.refresh()
                }
                .onChange(of: scenePhase) { _, phase in
                    guard phase == .active else { return }
                    uploads.resumeNow()
                    Task { await reference.refresh() }
                }
        }
        .modelContainer(container)
    }
}
