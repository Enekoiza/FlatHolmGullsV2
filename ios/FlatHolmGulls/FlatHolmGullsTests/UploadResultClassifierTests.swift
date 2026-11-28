import Foundation
import Testing
@testable import FlatHolmGulls

struct UploadResultClassifierTests {
    private func classify(
        status: Int? = nil,
        retryAfter: String? = nil,
        body: String? = nil,
        error: URLError.Code? = nil,
        attempt: Int = 0
    ) -> UploadDecision {
        UploadResultClassifier.classify(
            statusCode: status,
            retryAfterHeader: retryAfter,
            body: body.map { Data($0.utf8) },
            transportError: error,
            attempt: attempt)
    }

    @Test func createdIsSuccess() {
        #expect(classify(status: 201) == .succeeded)
    }

    @Test func noConnectionWaitsForTheNetworkInsteadOfCountingAsAFailure() {
        #expect(classify(error: .notConnectedToInternet) == .waitForNetwork)
        #expect(classify(error: .networkConnectionLost) == .waitForNetwork)
    }

    @Test func rateLimitedHonoursRetryAfter() {
        guard case .retry(let delay, _) = classify(status: 429, retryAfter: "45") else {
            Issue.record("Expected a retry")
            return
        }
        #expect(delay == 45)
    }

    @Test func rateLimitedWithoutAHeaderWaitsAMinute() {
        guard case .retry(let delay, _) = classify(status: 429) else {
            Issue.record("Expected a retry")
            return
        }
        #expect(delay == UploadResultClassifier.defaultRateLimitWait)
    }

    @Test func serverErrorsAreRetriedWithGrowingDelay() {
        guard case .retry(let first, _) = classify(status: 503, attempt: 0),
              case .retry(let later, _) = classify(status: 500, attempt: 3) else {
            Issue.record("Expected retries")
            return
        }
        #expect(first == 30)
        #expect(later == 240)
    }

    @Test func backoffIsCapped() {
        #expect(UploadResultClassifier.backoff(attempt: 50) == UploadResultClassifier.maximumBackoff)
    }

    @Test func unprocessableUsesTheServersMessage() {
        let body = #"{"title":"The sighting could not be recorded.","detail":"The specie is not correct"}"#
        #expect(classify(status: 422, body: body) == .needsAttention(message: "The specie is not correct"))
    }

    @Test func keyReusedAsksForANewKey() {
        let body = #"{"detail":"This sighting was already recorded with different details.","code":"idempotency_key_reused"}"#
        guard case .alreadySentWithDifferentDetails = classify(status: 422, body: body) else {
            Issue.record("Expected alreadySentWithDifferentDetails")
            return
        }
    }

    @Test func otherRuleCodesStillNeedAttention() {
        let body = #"{"detail":"This gull was marked as dead and cannot be reported as alive.","code":"bird_marked_dead"}"#
        #expect(classify(status: 422, body: body)
            == .needsAttention(message: "This gull was marked as dead and cannot be reported as alive."))
    }

    @Test func deletedSubmissionShowsTheServerMessage() {
        let body = #"{"detail":"This sighting was removed by an administrator.","code":"submission_deleted"}"#
        #expect(classify(status: 422, body: body)
            == .removedByAdministrator(message: "This sighting was removed by an administrator."))
    }

    @Test func validationErrorsAreListedByField() {
        let body = #"{"title":"One or more validation errors occurred.","errors":{"ColourRingCode":["The format of the Colour Ring Code is not correct."]}}"#
        #expect(classify(status: 400, body: body)
            == .needsAttention(message: "The format of the Colour Ring Code is not correct."))
    }

    @Test func badRequestWithoutABodyStillNeedsAttention() {
        guard case .needsAttention = classify(status: 400) else {
            Issue.record("Expected needsAttention")
            return
        }
    }

    @Test func otherTransportErrorsAreRetried() {
        guard case .retry = classify(error: .timedOut) else {
            Issue.record("Expected a retry")
            return
        }
    }
}
