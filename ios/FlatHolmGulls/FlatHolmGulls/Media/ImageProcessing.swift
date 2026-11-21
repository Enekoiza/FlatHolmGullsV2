import ImageIO
import UIKit
import UniformTypeIdentifiers

/// Prepares photos for upload. iPhones shoot HEIC, but the API only accepts JPEG, PNG or WebP and
/// at most 5 MB each, so every photo is converted to a JPEG and shrunk until it fits.
///
/// The conversion writes the pixels only: EXIF data (including the photo's own GPS position) is
/// not copied into the upload. The sighting's location is the one chosen on the form.
enum ImageProcessing {
    static let largestEdge = 2048
    private static let smallestEdge = 640

    static func prepareJPEG(from data: Data, maxBytes: Int = AppConfig.maxPhotoBytes) -> Data? {
        guard let source = CGImageSourceCreateWithData(data as CFData, nil) else { return nil }

        var edge = largestEdge
        while edge >= smallestEdge {
            let options: [CFString: Any] = [
                kCGImageSourceCreateThumbnailFromImageAlways: true,
                kCGImageSourceCreateThumbnailWithTransform: true,
                kCGImageSourceThumbnailMaxPixelSize: edge,
            ]
            guard let image = CGImageSourceCreateThumbnailAtIndex(source, 0, options as CFDictionary) else {
                return nil
            }

            var quality = 0.85
            while quality >= 0.4 {
                if let jpeg = encodeJPEG(image, quality: quality), jpeg.count <= maxBytes {
                    return jpeg
                }
                quality -= 0.15
            }
            edge = edge * 3 / 4
        }
        return nil
    }

    static func thumbnail(from data: Data, maxEdge: Int = 240) -> UIImage? {
        guard let source = CGImageSourceCreateWithData(data as CFData, nil) else { return nil }
        let options: [CFString: Any] = [
            kCGImageSourceCreateThumbnailFromImageAlways: true,
            kCGImageSourceCreateThumbnailWithTransform: true,
            kCGImageSourceThumbnailMaxPixelSize: maxEdge,
        ]
        return CGImageSourceCreateThumbnailAtIndex(source, 0, options as CFDictionary).map { UIImage(cgImage: $0) }
    }

    private static func encodeJPEG(_ image: CGImage, quality: Double) -> Data? {
        let output = NSMutableData()
        guard let destination = CGImageDestinationCreateWithData(output, UTType.jpeg.identifier as CFString, 1, nil) else {
            return nil
        }
        let properties: [CFString: Any] = [kCGImageDestinationLossyCompressionQuality: quality]
        CGImageDestinationAddImage(destination, image, properties as CFDictionary)
        return CGImageDestinationFinalize(destination) ? output as Data : nil
    }
}
