import Foundation

/// Who to write to for help. Mirrors the website's `data/contact.ts`.
enum SupportContact {
    static let name = "Aurora Gonzalo Tarodo"
    static let email = "flatholmgulls@gmail.com"
    static let mailURL = URL(string: "mailto:\(email)")!
}
