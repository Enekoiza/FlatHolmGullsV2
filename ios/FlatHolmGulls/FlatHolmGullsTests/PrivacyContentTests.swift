import Foundation
import Testing
@testable import FlatHolmGulls

struct PrivacyContentTests {
    @Test func bundledPrivacyNoticeExplainsPhotoModeration() throws {
        let content = try #require(PrivacyContent.load())
        let text = content.blocks.compactMap(\.text).joined(separator: " ")

        #expect(text.contains("appear on the website and in the app straight away, before anyone has checked them"))
        #expect(text.contains("administrator can hide or delete any photo"))
        #expect(text.contains("does not store who sent it"))
        #expect(text.contains("we let the administrators know by email"))
        #expect(text.contains("hidden or deleted may stay visible for up to a year in browser, app or proxy caches"))
    }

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
