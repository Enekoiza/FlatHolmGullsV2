import Foundation
import Testing
@testable import FlatHolmGulls

struct SupportContactTests {
    @Test func supportContactIsAuroraAtTheProjectAddress() {
        #expect(SupportContact.name == "Aurora Gonzalo Tarodo")
        #expect(SupportContact.email == "flatholmgulls@gmail.com")
    }

    @Test func supportEmailOpensAMailtoLink() {
        #expect(SupportContact.mailURL.absoluteString == "mailto:flatholmgulls@gmail.com")
    }
}
