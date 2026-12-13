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
        StubProtocol.body = Data()
        await #expect(throws: URLError.self) { try await client().reportPhoto(id: 7) }
    }

    @Test func tooManyReportsShowTheServersExplanation() async {
        StubProtocol.status = 429
        StubProtocol.body = Data(#"{"title":"Too many requests","detail":"Try again in a minute."}"#.utf8)
        await #expect(throws: APIError(message: "Try again in a minute.")) { try await client().reportPhoto(id: 7) }
    }

    @Test func readingStillUsesGet() async throws {
        StubProtocol.status = 200
        StubProtocol.body = Data("[]".utf8)
        _ = try await client().ringColours()
        #expect(StubProtocol.lastRequest?.httpMethod == "GET")
    }
}
