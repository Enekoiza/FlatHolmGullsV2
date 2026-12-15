import Testing
@testable import FlatHolmGulls

@MainActor
struct SightingFormModelCoordinateTests {
    @Test func validTextSetsPin() {
        let model = SightingFormModel(defaultSpecies: "Herring Gull")
        model.errors[.location] = "Please choose where it was seen."

        let applied = model.applyTypedCoordinates("51.3783, -3.1206")

        #expect(applied)
        #expect(model.coordinate == GeoPoint(latitude: 51.3783, longitude: -3.1206))
        #expect(model.errors[.location] == nil)
        #expect(model.coordinateEntryError == nil)
    }

    @Test func invalidTextKeepsPinAndSetsMessage() {
        let model = SightingFormModel(defaultSpecies: "Herring Gull")
        model.setPin(GeoPoint(latitude: 51.0, longitude: -3.0))

        let applied = model.applyTypedCoordinates("not a place")

        #expect(!applied)
        #expect(model.coordinate == GeoPoint(latitude: 51.0, longitude: -3.0))
        #expect(model.coordinateEntryError
            == "Enter coordinates as decimal degrees or degrees, minutes, seconds (N/S/E/W).")
    }

    @Test func aValidEntryClearsEarlierError() {
        let model = SightingFormModel(defaultSpecies: "Herring Gull")
        _ = model.applyTypedCoordinates("nope")
        _ = model.applyTypedCoordinates("51.3783, -3.1206")

        #expect(model.coordinateEntryError == nil)
    }

    @Test(arguments: ["", "   "])
    func blankTextIsIgnored(text: String) {
        let model = SightingFormModel(defaultSpecies: "Herring Gull")
        model.setPin(GeoPoint(latitude: 51.0, longitude: -3.0))

        let applied = model.applyTypedCoordinates(text)

        #expect(!applied)
        #expect(model.coordinate == GeoPoint(latitude: 51.0, longitude: -3.0))
        #expect(model.coordinateEntryError == nil)
    }
}
