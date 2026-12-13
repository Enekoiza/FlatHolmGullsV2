import Foundation
import Testing
@testable import FlatHolmGulls

struct PrivacyContentTests {
    @Test func bundledPrivacyNoticeDecodesWithContent() throws {
        let content = try #require(PrivacyContent.load())

        #expect(!content.updated.isEmpty)
        #expect(!content.blocks.isEmpty)
        #expect(content.blocks.contains { $0.kind == .h2 })
        for block in content.blocks {
            switch block.kind {
            case .h2, .p: #expect(!(block.text ?? "").isEmpty)
            case .list: #expect(!(block.items ?? []).isEmpty)
            }
        }
    }
}
