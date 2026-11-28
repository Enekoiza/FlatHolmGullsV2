import ImageIO
import Testing
import UIKit
@testable import FlatHolmGulls

struct MediaTests {
    /// A noisy image compresses badly, so it makes a good stand-in for a large camera photo.
    private func noisyImage(width: Int, height: Int) -> Data {
        let renderer = UIGraphicsImageRenderer(size: CGSize(width: width, height: height))
        let image = renderer.image { context in
            for _ in 0..<4000 {
                UIColor(red: .random(in: 0...1), green: .random(in: 0...1), blue: .random(in: 0...1), alpha: 1).setFill()
                context.fill(CGRect(
                    x: .random(in: 0..<CGFloat(width)), y: .random(in: 0..<CGFloat(height)),
                    width: .random(in: 4...200), height: .random(in: 4...200)))
            }
        }
        return image.pngData()!
    }

    @Test func convertsToAJpegThatFitsTheLimit() throws {
        let original = noisyImage(width: 4000, height: 3000)
        let limit = 1_000_000

        let jpeg = try #require(ImageProcessing.prepareJPEG(from: original, maxBytes: limit))

        #expect(jpeg.count <= limit)
        #expect(jpeg.prefix(2) == Data([0xFF, 0xD8])) // JPEG start-of-image marker
    }

    @Test func downscalesLargePhotos() throws {
        let jpeg = try #require(ImageProcessing.prepareJPEG(from: noisyImage(width: 4000, height: 3000)))
        let source = try #require(CGImageSourceCreateWithData(jpeg as CFData, nil))
        let properties = try #require(CGImageSourceCopyPropertiesAtIndex(source, 0, nil) as? [String: Any])
        let width = try #require(properties[kCGImagePropertyPixelWidth as String] as? Int)

        #expect(width <= ImageProcessing.largestEdge)
    }

    @Test func refusesDataThatIsNotAnImage() {
        #expect(ImageProcessing.prepareJPEG(from: Data("not an image".utf8)) == nil)
    }

    @Test func readsGpsAndDateFromExif() {
        let properties: [String: Any] = [
            kCGImagePropertyExifDictionary as String: [
                kCGImagePropertyExifDateTimeOriginal as String: "2026:01:10 14:32:05",
            ],
            kCGImagePropertyGPSDictionary as String: [
                kCGImagePropertyGPSLatitude as String: 51.38,
                kCGImagePropertyGPSLatitudeRef as String: "N",
                kCGImagePropertyGPSLongitude as String: 3.12,
                kCGImagePropertyGPSLongitudeRef as String: "W",
            ],
        ]

        let metadata = PhotoMetadata.parse(properties: properties)

        #expect(metadata.coordinate == GeoPoint(latitude: 51.38, longitude: -3.12))
        let components = Calendar(identifier: .gregorian).dateComponents([.year, .month, .day, .hour], from: metadata.date!)
        #expect(components.year == 2026 && components.month == 1 && components.day == 10 && components.hour == 14)
    }

    @Test func southernAndNullIslandPositionsAreHandled() {
        let south = PhotoMetadata.parse(properties: [
            kCGImagePropertyGPSDictionary as String: [
                kCGImagePropertyGPSLatitude as String: 33.87,
                kCGImagePropertyGPSLatitudeRef as String: "S",
                kCGImagePropertyGPSLongitude as String: 151.21,
                kCGImagePropertyGPSLongitudeRef as String: "E",
            ],
        ])
        #expect(south.coordinate == GeoPoint(latitude: -33.87, longitude: 151.21))

        let nullIsland = PhotoMetadata.parse(properties: [
            kCGImagePropertyGPSDictionary as String: [
                kCGImagePropertyGPSLatitude as String: 0.0,
                kCGImagePropertyGPSLongitude as String: 0.0,
            ],
        ])
        #expect(nullIsland.coordinate == nil) // a camera with no fix often writes 0,0
    }

    @Test func missingMetadataIsNotAnError() {
        #expect(PhotoMetadata.parse(properties: [:]) == PhotoMetadata())
    }
}
