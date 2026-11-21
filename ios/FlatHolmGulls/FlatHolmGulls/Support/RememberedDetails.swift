import Foundation
import Security

/// The observer's name and email, remembered on this device only when they switch it on.
/// Stored in the Keychain rather than UserDefaults because the email is personal data.
enum RememberedDetails {
    struct Details: Codable, Equatable {
        var name: String
        var email: String
    }

    private static let service = "FlatHolmGulls.observerDetails"
    private static let account = "observer"

    static func load() -> Details? {
        var query = baseQuery()
        query[kSecReturnData as String] = true
        query[kSecMatchLimit as String] = kSecMatchLimitOne

        var result: AnyObject?
        guard SecItemCopyMatching(query as CFDictionary, &result) == errSecSuccess,
              let data = result as? Data else { return nil }
        return try? JSONDecoder().decode(Details.self, from: data)
    }

    static func save(_ details: Details) {
        guard let data = try? JSONEncoder().encode(details) else { return }

        let update = [kSecValueData as String: data]
        let status = SecItemUpdate(baseQuery() as CFDictionary, update as CFDictionary)
        if status == errSecItemNotFound {
            var add = baseQuery()
            add[kSecValueData as String] = data
            add[kSecAttrAccessible as String] = kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly
            SecItemAdd(add as CFDictionary, nil)
        }
    }

    static func clear() {
        SecItemDelete(baseQuery() as CFDictionary)
    }

    private static func baseQuery() -> [String: Any] {
        [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: service,
            kSecAttrAccount as String: account,
        ]
    }
}
