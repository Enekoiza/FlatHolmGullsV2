import Foundation
import Testing
@testable import FlatHolmGulls

struct MultipartBodyBuilderTests {
    private func temporaryDirectory() throws -> URL {
        let url = FileManager.default.temporaryDirectory.appending(path: UUID().uuidString, directoryHint: .isDirectory)
        try FileManager.default.createDirectory(at: url, withIntermediateDirectories: true)
        return url
    }

    @Test func writesTextFilesAndTheClosingBoundary() throws {
        let directory = try temporaryDirectory()
        defer { try? FileManager.default.removeItem(at: directory) }

        let photo = directory.appending(path: "in.jpg")
        try Data([0xFF, 0xD8, 0xFF, 0xD9]).write(to: photo)

        let builder = MultipartBodyBuilder(boundary: "TEST")
        let output = directory.appending(path: "body.tmp")
        try builder.write([
            .text("ColourRingCode", "F:J64"),
            .file("Photos", url: photo, filename: "photo-1.jpg", mimeType: "image/jpeg"),
        ], to: output)

        let body = try Data(contentsOf: output)
        let text = String(decoding: body, as: UTF8.self)

        #expect(builder.contentType == "multipart/form-data; boundary=TEST")
        #expect(text.contains("Content-Disposition: form-data; name=\"ColourRingCode\"\r\n\r\nF:J64\r\n"))
        #expect(text.contains("name=\"Photos\"; filename=\"photo-1.jpg\"\r\nContent-Type: image/jpeg\r\n\r\n"))
        #expect(text.hasSuffix("--TEST--\r\n"))
        #expect(body.range(of: Data([0xFF, 0xD8, 0xFF, 0xD9])) != nil)
    }

    @Test func requestCarriesTheIdempotencyKeyAndTheFormFields() throws {
        let directory = try temporaryDirectory()
        defer { try? FileManager.default.removeItem(at: directory) }

        let key = UUID()
        let payload = SightingPayload(
            id: UUID(), submissionKey: key, colourRingCode: "F:J64", ringColour: "Orange", status: "Alive", species: "HerringGull",
            day: "2026-01-10", latitude: 51.38, longitude: -3.12,
            observerName: "Sam", email: nil, notes: nil, notifyOnFutureSightings: false, photoFiles: [])

        let bodyFile = directory.appending(path: "body.tmp")
        let request = try SubmissionRequestFactory.build(
            payload, baseURL: URL(string: "https://api.example.test")!, bodyFile: bodyFile)

        #expect(request.url?.absoluteString == "https://api.example.test/sightings")
        #expect(request.httpMethod == "POST")
        #expect(request.value(forHTTPHeaderField: "Idempotency-Key") == key.uuidString)
        #expect(request.value(forHTTPHeaderField: "Content-Type")?.hasPrefix("multipart/form-data; boundary=") == true)

        let text = String(decoding: try Data(contentsOf: bodyFile), as: UTF8.self)
        for field in ["ColourRingCode", "RingColour", "Status", "Species", "Date", "Latitude", "Longitude", "NotifyOnFutureSightings", "ObserverName"] {
            #expect(text.contains("name=\"\(field)\""), "missing \(field)")
        }
        #expect(!text.contains("name=\"Email\""))
        #expect(text.contains("name=\"Date\"\r\n\r\n2026-01-10\r\n"))
        #expect(text.contains("51.380000"))
        #expect(text.contains("-3.120000"))
    }

    @Test func coordinatesUseADotWhateverTheRegion() {
        #expect(SubmissionFormatting.coordinate(51.5) == "51.500000")
        #expect(SubmissionFormatting.coordinate(-0.000001) == "-0.000001")
    }

    @Test func dateIsTheObserversCalendarDay() {
        let tokyo = TimeZone(identifier: "Asia/Tokyo")!
        let instant = Date(timeIntervalSince1970: 1_768_000_000) // 2026-01-09 23:06:40 UTC = 2026-01-10 in Tokyo
        #expect(SubmissionFormatting.date(instant, timeZone: tokyo) == "2026-01-10")
        #expect(SubmissionFormatting.date(instant, timeZone: TimeZone(identifier: "UTC")!) == "2026-01-09")
    }
}
