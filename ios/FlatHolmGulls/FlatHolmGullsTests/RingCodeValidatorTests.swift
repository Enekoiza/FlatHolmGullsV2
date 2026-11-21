import Testing
@testable import FlatHolmGulls

struct RingCodeValidatorTests {
    @Test(arguments: ["F:J64", "J64", "654", "6JK", "F:654", "f:j64", "A:6JK"])
    func acceptsTheShapesTheApiAccepts(code: String) {
        #expect(RingCodeValidator.isValid(code))
    }

    @Test(arguments: ["", "J6", "JJ64", "ABC", "F:", "F:J6", "FF:J64", "J64 ", "6J", "J-64", "1234"])
    func rejectsEverythingElse(code: String) {
        #expect(!RingCodeValidator.isValid(code))
    }
}
