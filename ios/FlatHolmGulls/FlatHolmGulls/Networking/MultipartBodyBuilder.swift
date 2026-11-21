import Foundation

/// Builds a `multipart/form-data` body straight into a file on disk.
///
/// A background `URLSession` can only upload from a file, and writing it in chunks keeps up to
/// five full-size photos from ever being held in memory at once.
struct MultipartBodyBuilder {
    struct Part {
        enum Content {
            case text(String)
            case file(url: URL, filename: String, mimeType: String)
        }

        let name: String
        let content: Content

        static func text(_ name: String, _ value: String) -> Part {
            Part(name: name, content: .text(value))
        }

        static func file(_ name: String, url: URL, filename: String, mimeType: String) -> Part {
            Part(name: name, content: .file(url: url, filename: filename, mimeType: mimeType))
        }
    }

    let boundary: String

    init(boundary: String = "FlatHolmGulls-\(UUID().uuidString)") {
        self.boundary = boundary
    }

    var contentType: String {
        "multipart/form-data; boundary=\(boundary)"
    }

    func write(_ parts: [Part], to destination: URL) throws {
        let fileManager = FileManager.default
        try fileManager.createDirectory(at: destination.deletingLastPathComponent(), withIntermediateDirectories: true)
        if fileManager.fileExists(atPath: destination.path) {
            try fileManager.removeItem(at: destination)
        }
        guard fileManager.createFile(atPath: destination.path, contents: nil) else {
            throw CocoaError(.fileWriteUnknown)
        }

        let output = try FileHandle(forWritingTo: destination)
        defer { try? output.close() }

        for part in parts {
            try output.write(contentsOf: Data("--\(boundary)\r\n".utf8))

            switch part.content {
            case .text(let value):
                try output.write(contentsOf: Data(
                    "Content-Disposition: form-data; name=\"\(Self.escape(part.name))\"\r\n\r\n".utf8))
                try output.write(contentsOf: Data(value.utf8))

            case .file(let url, let filename, let mimeType):
                try output.write(contentsOf: Data((
                    "Content-Disposition: form-data; name=\"\(Self.escape(part.name))\"; "
                    + "filename=\"\(Self.escape(filename))\"\r\n"
                    + "Content-Type: \(mimeType)\r\n\r\n").utf8))
                try Self.copy(url, to: output)
            }

            try output.write(contentsOf: Data("\r\n".utf8))
        }

        try output.write(contentsOf: Data("--\(boundary)--\r\n".utf8))
    }

    private static func copy(_ source: URL, to output: FileHandle) throws {
        let input = try FileHandle(forReadingFrom: source)
        defer { try? input.close() }

        while let chunk = try input.read(upToCount: 64 * 1024), !chunk.isEmpty {
            try output.write(contentsOf: chunk)
        }
    }

    private static func escape(_ value: String) -> String {
        value
            .replacingOccurrences(of: "\\", with: "\\\\")
            .replacingOccurrences(of: "\"", with: "\\\"")
            .replacingOccurrences(of: "\r", with: "")
            .replacingOccurrences(of: "\n", with: "")
    }
}
