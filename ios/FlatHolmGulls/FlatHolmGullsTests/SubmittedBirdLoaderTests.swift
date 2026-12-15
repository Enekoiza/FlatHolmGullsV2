import Foundation
import Testing
@testable import FlatHolmGulls

@MainActor
struct SubmittedBirdLoaderTests {
    private struct Unreachable: Error {}

    private func record(publicId: String) throws -> BirdRecord {
        let json = """
        {"bird":{"publicId":"\(publicId)","species":"Herring Gull","alive":true,"age":null,
        "colourRingCode":"J64","colourRingColour":"Yellow","latitude":null,"longitude":null,
        "placeName":null,"ringedDateDisplay":null},"sightings":[],"photos":[]}
        """
        return try JSONDecoder().decode(BirdRecord.self, from: Data(json.utf8))
    }

    @Test func loadsRecordByPublicId() async throws {
        let expected = try record(publicId: "abc123")
        var asked: BirdQuery?
        let loader = SubmittedBirdLoader(publicId: "abc123") { query in
            asked = query
            return [expected]
        }

        await loader.load()

        #expect(asked == .publicId("abc123"))
        #expect(loader.state == .loaded(expected))
    }

    @Test func emptyResultSetsNotFound() async {
        let loader = SubmittedBirdLoader(publicId: "abc123") { _ in [] }

        await loader.load()

        #expect(loader.state == .failed("This bird's record is not available yet. Please try again in a moment."))
    }

    @Test func networkErrorSetsRetryableError() async throws {
        var fail = true
        let expected = try record(publicId: "abc123")
        let loader = SubmittedBirdLoader(publicId: "abc123") { _ in
            if fail { throw Unreachable() }
            return [expected]
        }

        await loader.load()
        #expect(loader.state == .failed("The record could not be loaded. Check your connection and try again."))

        fail = false
        await loader.load()
        #expect(loader.state == .loaded(expected))
    }
}
