import Testing
@testable import FlatHolmGulls

struct CoordinateParserTests {
    @Test func parsesDecimalWithComma() {
        #expect(CoordinateParser.parse("51.3783, -3.1206") == GeoPoint(latitude: 51.3783, longitude: -3.1206))
    }

    @Test func parsesDecimalWithSpace() {
        #expect(CoordinateParser.parse("51.3783 -3.1206") == GeoPoint(latitude: 51.3783, longitude: -3.1206))
    }

    @Test func parsesDmsWithLetters() throws {
        let point = try #require(CoordinateParser.parse("40°38'49.0\"N 8°45'26.0\"E"))
        #expect(abs(point.latitude - 40.646944) < 0.00001)
        #expect(abs(point.longitude - 8.757222) < 0.00001)
    }

    @Test func southAndWestAreNegative() throws {
        let point = try #require(CoordinateParser.parse("40°38'49.0\"S 8°45'26.0\"W"))
        #expect(point.latitude < 0)
        #expect(point.longitude < 0)
    }

    @Test func rejectsOutOfRange() {
        #expect(CoordinateParser.parse("91, 0") == nil)
        #expect(CoordinateParser.parse("0, 181") == nil)
    }

    @Test func rejectsMinutesOrSecondsOver59() {
        #expect(CoordinateParser.parse("10°99'10\"N 8°10'10\"W") == nil)
        #expect(CoordinateParser.parse("10°10'99\"N 8°10'10\"W") == nil)
    }

    @Test func rejectsGarbageAndEmpty() {
        #expect(CoordinateParser.parse("") == nil)
        #expect(CoordinateParser.parse("   ") == nil)
        #expect(CoordinateParser.parse("hello") == nil)
    }
}
