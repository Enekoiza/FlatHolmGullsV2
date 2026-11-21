import Foundation

/// Mirrors the API's rule in `SubmitSightingCommandValidator`: a colour ring code is a letter and
/// two digits (J64), three digits (654), or a digit and two letters (6JK), each optionally
/// preceded by a one-letter scheme prefix such as `F:`.
enum RingCodeValidator {
    private static let pattern = "^([A-Za-z]:)?([A-Za-z0-9][0-9]{2}|[0-9][A-Za-z]{2})$"

    static func isValid(_ code: String) -> Bool {
        code.range(of: pattern, options: .regularExpression) != nil
    }
}
