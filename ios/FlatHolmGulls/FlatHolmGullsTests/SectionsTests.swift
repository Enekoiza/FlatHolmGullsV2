import Foundation
import Testing
@testable import FlatHolmGulls

struct SectionsTests {
    private let birdJSON = #"""
    {"birds":[{"bird":{"publicId":"abc","species":"Herring Gull","sex":null,"alive":true,"age":null,
    "colourRingCode":"1ZF","colourRingColour":"Red","colourRingPosition":null,"latitude":51.3783,
    "longitude":-3.1206,"gridRef":null,"placeName":"Flat Holm","ringedDateUtc":null,"ringedDateDisplay":"01/07/2004"},
    "sightings":[
    {"spotId":1,"sightedDateUtc":"2020-01-01T00:00:00Z","sightedDateDisplay":"01/01/2020","latitude":36.7,"longitude":-4.5,"placeName":null},
    {"spotId":2,"sightedDateUtc":"2024-01-01T00:00:00Z","sightedDateDisplay":"01/01/2024","latitude":51.4,"longitude":-3.1,"placeName":null}],
    "photos":[{"id":9,"photoName":"a.jpg","url":"/photos/a.jpg","spotId":1}]}]}
    """#

    @Test func birdHistoryIsNewestFirstAndEndsWithTheCapture() throws {
        let record = try #require(
            try JSONDecoder().decode(BirdLookupResponse.self, from: Data(birdJSON.utf8)).birds.first)

        let entries = BirdHistoryEntry.entries(for: record)

        #expect(record.bird.displayRing == "Red 1ZF")
        #expect(entries.map(\.id) == ["spot-2", "spot-1", "original"])
        #expect(entries[1].photos.map(\.id) == [9])
        #expect(entries[2].distance == 0)
        #expect((entries[1].distance ?? 0) > 1600)
    }

    @Test func colourLookupSendsTheColourOnlyWhenKnown() {
        #expect(BirdQuery.colourRing(code: "1ZF", colour: nil).items.map(\.name) == ["colourRingCode"])
        #expect(BirdQuery.colourRing(code: "1ZF", colour: "Red").items.map(\.name)
            == ["colourRingCode", "colourRingColour"])
    }

    @Test func aboutContentShipsWithEveryPhotoAndMapPoint() {
        let blocks = AboutContent.blocks()
        let pictures = blocks.flatMap { $0.images ?? [] }

        #expect(blocks.filter { $0.kind == .season }.count == 2)
        #expect(blocks.contains { $0.kind == .map })
        #expect(!pictures.isEmpty)
        for picture in pictures {
            #expect(AboutContent.image(named: picture.file) != nil, "Missing \(picture.file)")
        }
        #expect(!AboutContent.mapPoints().isEmpty)
    }

    @Test func newsTitlesAreEscaped() {
        let html = NewsHTML.document(for: NewsItem(id: 1, title: "<b>&", body: "<p>Hi</p>", createdDisplay: "x"))

        #expect(html.contains("<h1>&lt;b>&amp;</h1>"))
        #expect(html.contains("<p>Hi</p>"))
    }

    @Test func remoteFailuresBecomeFriendlyMessages() {
        #expect(RemoteError.message(for: APIError(message: "No bird found.")) == "No bird found.")
        #expect(RemoteError.message(for: URLError(.notConnectedToInternet)) == "You're offline. Connect to the internet and try again.")
        #expect(RemoteError.message(for: HTTPStatusError(statusCode: 429)) == "You've made several requests in a short time. Please wait a minute and try again.")
        #expect(RemoteError.message(for: HTTPStatusError(statusCode: 500)) == "This could not be loaded. Please try again.")
        #expect(RemoteError.message(for: URLError(.badServerResponse)) == "This could not be loaded. Please try again.")
    }
}
