import Foundation
import Testing
@testable import FlatHolmGulls

/// Answers every request with a canned status and records what was asked.
private final class StubProtocol: URLProtocol, @unchecked Sendable {
    nonisolated(unsafe) static var status = 204
    nonisolated(unsafe) static var body = Data()
    nonisolated(unsafe) static var lastRequest: URLRequest?

    override class func canInit(with request: URLRequest) -> Bool { true }
    override class func canonicalRequest(for request: URLRequest) -> URLRequest { request }
    override func startLoading() {
        Self.lastRequest = request
        let response = HTTPURLResponse(
            url: request.url!, statusCode: Self.status, httpVersion: nil, headerFields: nil)!
        client?.urlProtocol(self, didReceive: response, cacheStoragePolicy: .notAllowed)
        client?.urlProtocol(self, didLoad: Self.body)
        client?.urlProtocolDidFinishLoading(self)
    }
    override func stopLoading() {}
}

@Suite(.serialized)
struct ReportPhotoTests {
    private func client() -> APIClient {
        let configuration = URLSessionConfiguration.ephemeral
        configuration.protocolClasses = [StubProtocol.self]
        return APIClient(baseURL: URL(string: "http://localhost:5297")!, session: URLSession(configuration: configuration))
    }

    @Test func reportingPostsToThePhotoReportEndpoint() async throws {
        StubProtocol.status = 204
        StubProtocol.body = Data()
        try await client().reportPhoto(id: 42)
        #expect(StubProtocol.lastRequest?.httpMethod == "POST")
        #expect(StubProtocol.lastRequest?.url?.path == "/photos/42/report")
    }

    @Test func reportingAPhotoThatIsGoneFails() async {
        StubProtocol.status = 404
        StubProtocol.body = Data(#"{"title":"Not found.","detail":"We couldn't find that photo.","status":404,"code":"photo_not_found"}"#.utf8)
        await #expect(throws: APIError(message: "We couldn't find that photo.")) { try await client().reportPhoto(id: 7) }
    }

    @Test func tooManyReportsComeBackAsAnUnexplained429() async {
        StubProtocol.status = 429
        StubProtocol.body = Data()
        await #expect(throws: HTTPStatusError(statusCode: 429)) { try await client().reportPhoto(id: 7) }
        do {
            try await client().reportPhoto(id: 7)
            Issue.record("Expected the report to fail")
        } catch {
            #expect(RemoteError.reportMessage(for: error) == "You've sent several reports in a short time. Please wait a minute and try again.")
        }
    }

    @Test func reportFailuresBecomeFriendlyMessages() {
        let generic = "The report could not be sent. Please try again."
        #expect(RemoteError.reportMessage(for: APIError(message: "We couldn't find that photo.")) == "We couldn't find that photo.")
        #expect(RemoteError.reportMessage(for: HTTPStatusError(statusCode: 429)) == "You've sent several reports in a short time. Please wait a minute and try again.")
        #expect(RemoteError.reportMessage(for: URLError(.notConnectedToInternet)) == "You're offline. Connect to the internet and try again.")
        #expect(RemoteError.reportMessage(for: HTTPStatusError(statusCode: 500)) == generic)
        #expect(RemoteError.reportMessage(for: URLError(.badServerResponse)) == generic)
        #expect(!RemoteError.reportMessage(for: URLError(.badServerResponse)).contains("NSURLErrorDomain"))
    }

    @Test func readingStillUsesGet() async throws {
        StubProtocol.status = 200
        StubProtocol.body = Data("[]".utf8)
        _ = try await client().ringColours()
        #expect(StubProtocol.lastRequest?.httpMethod == "GET")
    }
}
