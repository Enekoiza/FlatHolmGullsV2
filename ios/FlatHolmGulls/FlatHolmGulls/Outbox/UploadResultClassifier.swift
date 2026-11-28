import Foundation

/// What the upload service should do with a finished upload.
enum UploadDecision: Equatable {
    /// Recorded by the server (a repeat of an earlier upload also counts).
    case succeeded
    /// No connection: keep it queued and try again when the network returns.
    case waitForNetwork
    /// A temporary problem: try again later.
    case retry(after: TimeInterval, message: String)
    /// The server will never accept it as it is: the person must change or delete it.
    case needsAttention(message: String)
    /// The server already holds this sighting with other details: it needs a new key before it can be sent again.
    case alreadySentWithDifferentDetails(message: String)
    /// An administrator removed this sighting. Final: it must not be edited or sent again, only deleted.
    case removedByAdministrator(message: String)
}

/// Turns an HTTP status, or a transport error, into a decision. Pure, so every case is unit-tested.
enum UploadResultClassifier {
    static let defaultRateLimitWait: TimeInterval = 60
    static let maximumBackoff: TimeInterval = 3600

    static func classify(
        statusCode: Int?,
        retryAfterHeader: String?,
        body: Data?,
        transportError: URLError.Code?,
        attempt: Int
    ) -> UploadDecision {
        if let transportError {
            switch transportError {
            case .notConnectedToInternet, .dataNotAllowed, .internationalRoamingOff, .networkConnectionLost, .cannotConnectToHost:
                return .waitForNetwork
            default:
                return .retry(after: backoff(attempt: attempt), message: "The upload was interrupted. It will be tried again.")
            }
        }

        guard let statusCode else {
            return .retry(after: backoff(attempt: attempt), message: "No response from the server. It will be tried again.")
        }

        switch statusCode {
        case 200..<300:
            return .succeeded

        case 429:
            let wait = retryAfterSeconds(retryAfterHeader) ?? defaultRateLimitWait
            return .retry(after: wait, message: "The server asked us to slow down. It will be tried again shortly.")

        case 408, 500..<600:
            return .retry(after: backoff(attempt: attempt), message: "The server is having trouble. It will be tried again.")

        case 413:
            return .needsAttention(message: "The photos are too large. Remove one and try again.")

        case 422 where problemCode(from: body) == "idempotency_key_reused":
            return .alreadySentWithDifferentDetails(message: "This sighting was already sent with different details. Edit and save it to send your changes as a new sighting, or delete it to keep the one already sent.")

        case 422 where problemCode(from: body) == "submission_deleted":
            return .removedByAdministrator(message: problemMessage(from: body) ?? "This sighting was removed by an administrator.")

        default:
            return .needsAttention(message: problemMessage(from: body) ?? "The server could not accept this sighting.")
        }
    }

    /// 30 seconds, doubling after each failed attempt, capped at one hour.
    static func backoff(attempt: Int) -> TimeInterval {
        let exponent = min(max(attempt, 0), 7)
        return min(30 * pow(2, Double(exponent)), maximumBackoff)
    }

    static func retryAfterSeconds(_ header: String?) -> TimeInterval? {
        guard let header, let seconds = TimeInterval(header.trimmingCharacters(in: .whitespaces)), seconds >= 0 else {
            return nil
        }
        return seconds
    }

    private static func problemMessage(from body: Data?) -> String? {
        guard let body, !body.isEmpty else { return nil }
        return (try? JSONDecoder().decode(ProblemDetails.self, from: body))?.message
    }

    private static func problemCode(from body: Data?) -> String? {
        guard let body, !body.isEmpty else { return nil }
        return (try? JSONDecoder().decode(ProblemDetails.self, from: body))?.code
    }
}
