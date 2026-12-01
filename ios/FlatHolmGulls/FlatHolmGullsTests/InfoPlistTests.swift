import Foundation
import Testing
import UIKit
@testable import FlatHolmGulls

/// The tests run inside the app, so `Bundle.main` is the app that gets shipped.
struct InfoPlistTests {
    @Test func everyDeclaredFontShipsInTheApp() throws {
        let fonts = try #require(Bundle.main.object(forInfoDictionaryKey: "UIAppFonts") as? [String])

        #expect(fonts.count == 7)
        for font in fonts {
            #expect(Bundle.main.url(forResource: font, withExtension: nil) != nil, "\(font) is missing")
        }
    }

    @Test func declaresNoNonExemptEncryption() {
        let declared = Bundle.main.object(forInfoDictionaryKey: "ITSAppUsesNonExemptEncryption") as? Bool

        #expect(declared == false)
    }

    @Test(arguments: [
        ("Public Sans", ["PublicSans-Regular", "PublicSans-Italic", "PublicSans-SemiBold", "PublicSans-Bold"]),
        ("Spectral", ["Spectral-SemiBold"]),
        ("IBM Plex Mono", ["IBMPlexMono-Regular", "IBMPlexMono-SemiBold"]),
    ])
    func websiteFontsAreRegistered(family: String, names: [String]) {
        let registered = UIFont.fontNames(forFamilyName: family)

        for name in names {
            #expect(registered.contains(name), "\(name) is not registered in \(family): \(registered)")
        }
    }
}
