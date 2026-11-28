import Foundation

/// Read-only calls used to fill the form's dropdowns. Submitting a sighting goes through
/// `BackgroundUploader` instead, so it can finish while the app is suspended.
struct APIClient: Sendable {
    var baseURL: URL = AppConfig.apiBaseURL
    var session: URLSession = .shared

    func referenceData() async throws -> ReferenceDataResponse {
        try await get("reference")
    }

    func ringColours() async throws -> [RingColour] {
        try await get("ring-colours")
    }

    private func get<T: Decodable>(_ path: String) async throws -> T {
        var request = URLRequest(url: baseURL.appending(path: path))
        request.timeoutInterval = 15
        request.setValue("application/json", forHTTPHeaderField: "Accept")

        let (data, response) = try await session.data(for: request)
        guard let http = response as? HTTPURLResponse, (200..<300).contains(http.statusCode) else {
            throw URLError(.badServerResponse)
        }
        return try JSONDecoder().decode(T.self, from: data)
    }
}
