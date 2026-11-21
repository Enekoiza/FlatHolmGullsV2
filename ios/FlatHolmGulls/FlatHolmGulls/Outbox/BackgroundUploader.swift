import Foundation

/// The outcome of one upload task, as plain values.
struct UploadResult: Sendable {
    let id: UUID
    let statusCode: Int?
    let retryAfter: String?
    let body: Data
    let transportError: URLError.Code?
}

/// Owns the app's single background `URLSession`.
///
/// A background session keeps uploading after the app is suspended or even terminated, and waits
/// for a connection by itself. iOS relaunches the app in the background to deliver the result,
/// which is why this is a process-wide singleton: it must exist, with its handler attached, before
/// the SwiftUI scene is created.
final class BackgroundUploader: NSObject, URLSessionDataDelegate, @unchecked Sendable {
    static let shared = BackgroundUploader()

    private let lock = NSLock()
    private var buffers: [Int: Data] = [:]
    private var handler: (@Sendable (UploadResult) -> Void)?
    private var undelivered: [UploadResult] = []
    private var systemCompletionHandler: (() -> Void)?

    private lazy var session: URLSession = {
        let identifier = (Bundle.main.bundleIdentifier ?? "FlatHolmGulls") + ".uploads"
        let configuration = URLSessionConfiguration.background(withIdentifier: identifier)
        configuration.sessionSendsLaunchEvents = true
        configuration.isDiscretionary = false
        configuration.waitsForConnectivity = true
        configuration.allowsCellularAccess = true
        return URLSession(configuration: configuration, delegate: self, delegateQueue: nil)
    }()

    /// Attaches the receiver of upload results. Results that finished before this was called
    /// (the app was relaunched just to deliver them) are handed over straight away.
    func setHandler(_ newHandler: @escaping @Sendable (UploadResult) -> Void) {
        lock.lock()
        handler = newHandler
        let waiting = undelivered
        undelivered = []
        lock.unlock()

        waiting.forEach(newHandler)
    }

    /// Called by the app delegate when iOS relaunches the app for this session's events.
    func setSystemCompletionHandler(_ completion: @escaping () -> Void) {
        lock.lock()
        systemCompletionHandler = completion
        lock.unlock()
        _ = session // make sure the session exists so its events are delivered
    }

    func start(request: URLRequest, bodyFile: URL, id: UUID) {
        let task = session.uploadTask(with: request, fromFile: bodyFile)
        task.taskDescription = id.uuidString
        task.resume()
    }

    func activeUploadIDs() async -> Set<UUID> {
        let tasks = await session.allTasks
        return Set(tasks.compactMap { task in
            guard task.state == .running || task.state == .suspended else { return nil }
            return task.taskDescription.flatMap(UUID.init(uuidString:))
        })
    }

    func cancel(id: UUID) async {
        let tasks = await session.allTasks
        tasks.filter { $0.taskDescription == id.uuidString }.forEach { $0.cancel() }
    }

    // MARK: URLSessionDataDelegate

    func urlSession(_ session: URLSession, dataTask: URLSessionDataTask, didReceive data: Data) {
        lock.lock()
        buffers[dataTask.taskIdentifier, default: Data()].append(data)
        lock.unlock()
    }

    func urlSession(_ session: URLSession, task: URLSessionTask, didCompleteWithError error: Error?) {
        lock.lock()
        let body = buffers.removeValue(forKey: task.taskIdentifier) ?? Data()
        lock.unlock()

        // A cancelled task was cancelled on purpose (the person deleted the sighting).
        if let urlError = error as? URLError, urlError.code == .cancelled {
            return
        }
        guard let id = task.taskDescription.flatMap(UUID.init(uuidString:)) else { return }

        let http = task.response as? HTTPURLResponse
        let result = UploadResult(
            id: id,
            statusCode: http?.statusCode,
            retryAfter: http?.value(forHTTPHeaderField: "Retry-After"),
            body: body,
            transportError: (error as? URLError)?.code)

        lock.lock()
        let currentHandler = handler
        if currentHandler == nil {
            undelivered.append(result)
        }
        lock.unlock()

        currentHandler?(result)
    }

    func urlSessionDidFinishEvents(forBackgroundURLSession session: URLSession) {
        lock.lock()
        let completion = systemCompletionHandler
        systemCompletionHandler = nil
        lock.unlock()

        if let completion {
            DispatchQueue.main.async(execute: completion)
        }
    }
}
