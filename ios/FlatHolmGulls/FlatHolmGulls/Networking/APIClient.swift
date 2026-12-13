import Foundation

/// Read-only calls (plus reporting a photo): the form's dropdowns and the Tracking, News and Statistics screens. Submitting a sighting goes through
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

    func news() async throws -> [NewsItem] {
        try await get("news")
    }

    func statistics() async throws -> StatisticsResult {
        try await get("statistics")
    }

    func lookupBird(_ query: BirdQuery) async throws -> [BirdRecord] {
        let response: BirdLookupResponse = try await get("birds/lookup", query: query.items)
        return response.birds
    }

    /// Downloads a bird's record as `pdf` or `xlsx` to a temporary file, ready to share.
    func birdDocument(for bird: BirdDetails, format: String) async throws -> URL {
        let data = try await data(
            "birds/\(bird.publicId)/document", query: [URLQueryItem(name: "format", value: format)])
        let code = (bird.colourRingCode ?? bird.publicId).replacingOccurrences(of: ":", with: "")
        let file = FileManager.default.temporaryDirectory.appending(path: "\(code)-Data.\(format)")
        try data.write(to: file, options: .atomic)
        return file
    }

    /// Flags a photo as inappropriate so an administrator reviews it (`POST /photos/{id}/report`, 204 on success).
    func reportPhoto(id: Int) async throws {
        _ = try await data("photos/\(id)/report", query: [], method: "POST")
    }

    private func get<T: Decodable>(_ path: String, query: [URLQueryItem] = []) async throws -> T {
        try JSONDecoder().decode(T.self, from: try await data(path, query: query))
    }

    private func data(_ path: String, query: [URLQueryItem], method: String = "GET") async throws -> Data {
        var url = baseURL.appending(path: path)
        if !query.isEmpty {
            url.append(queryItems: query)
        }
        var request = URLRequest(url: url)
        request.httpMethod = method
        request.timeoutInterval = 30

        let (data, response) = try await session.data(for: request)
        guard let http = response as? HTTPURLResponse else {
            throw URLError(.badServerResponse)
        }
        guard (200..<300).contains(http.statusCode) else {
            // Show the server's own explanation ("No bird found...") when it sends one.
            if let problem = try? JSONDecoder().decode(ProblemDetails.self, from: data),
               problem.detail != nil || problem.title != nil || problem.errors != nil {
                throw APIError(message: problem.message)
            }
            throw HTTPStatusError(statusCode: http.statusCode)
        }
        return data
    }
}

/// An error the API explained in words fit to show a person.
struct APIError: LocalizedError, Equatable {
    let message: String
    var errorDescription: String? { message }
}

/// A non-2xx reply the API did not explain (empty body), e.g. a rate-limited 429.
struct HTTPStatusError: Error, Equatable {
    let statusCode: Int
}
