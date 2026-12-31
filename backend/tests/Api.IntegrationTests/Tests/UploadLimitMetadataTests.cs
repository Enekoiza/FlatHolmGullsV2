namespace Api.IntegrationTests.Tests;

using Api.Common;
using Api.IntegrationTests.Harness;
using Application.Abstractions;
using Application.Features.News;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

// Microsoft.AspNetCore.TestHost implements no IHttpMaxRequestBodySizeFeature, so under
// WebApplicationFactory the routing middleware silently skips the size limit and logs at Debug —
// a transport-level test (POST an oversized body, expect 413) would pass whether or not the
// RequestSizeLimitAttribute metadata exists on the route. Asserting the metadata directly is the
// only thing that actually fails when a route loses its ceiling.
//
// Deliberately does not derive from IntegrationTestBase: every fact in this file reads only
// Services/EndpointDataSource, which are fixed at host start-up, so the per-test Respawn DB reset
// and output-cache eviction IntegrationTestBase performs on every test buy nothing here. The
// collection fixture still supplies the shared FlatHolmGullsWebAppFactory directly.
[Collection(IntegrationCollection.Name)]
public sealed class UploadLimitMetadataTests
{
    private readonly FlatHolmGullsWebAppFactory factory;

    public UploadLimitMetadataTests(FlatHolmGullsWebAppFactory factory)
    {
        this.factory = factory;
    }
    // The routes whose ceiling isn't derived from Upload:* and therefore must restate it for the
    // multipart parser too (see RequestLimits.cs's comment) — RequestSizeLimitAttribute alone only
    // raises Kestrel's transport ceiling, not FormOptions.MultipartBodyLengthLimit.
    private static readonly string[] RoutesNeedingOwnFormLimit =
    [
        "ImportPreview",
        "ImportCommit",
        "ImportSpotlogsPreview",
        "ImportSpotlogsCommit",
        "UploadNewsEmbed",
        "SubmitSightingBatch",
    ];

    // Every named route in the API that is not one of the 8 upload routes above. Program.cs never
    // calls UseAntiforgery(), so .DisableAntiforgery() is inert as an authorization mechanism and
    // cannot be used to detect "is this an upload route" — filtering on it (as this test used to)
    // left a new upload route that forgot to call it invisible to this test. Anchoring on the
    // complete endpoint-name roster instead means ANY new route (upload or not) fails this test
    // until its author consciously adds it to either ExpectedUploadLimits (with a ceiling) or this
    // allowlist — a deliberately brittle, fail-closed design.
    private static readonly string[] NonUploadRouteNames =
    [
        "RecordVisit",
        "GetEmbed",
        "AdminOverview",
        "AdminObservers",
        "AdminSightings",
        "AdminGalleryPhotos",
        "AdminPhotoApprove",
        "AdminPhotoHide",
        "AdminPhotoShow",
        "DeleteAdminPhoto",
        "AdminPhotoFile",
        "AdminPhotoThumbnail",
        "AdminVisitors",
        "AdminSubscribers",
        "SetSubscriberActive",
        "AdminNotificationRecipients",
        "AddNotificationRecipient",
        "SetNotificationRecipientActive",
        "DeleteNotificationRecipient",
        "AdminNotifications",
        "MarkNotificationsRead",
        "DeleteObserver",
        "SearchAdminBirds",
        "GetAdminBird",
        "UpdateAdminBird",
        "ClearBirdAliveOverride",
        "ListAdminSpotlogs",
        "UpdateAdminSpotlog",
        "DeleteAdminSpotlog",
        "ImportTemplate",
        "ImportSpotlogsTemplate",
        "ExportBirds",
        "ExportVisitors",
        "GetPhoto",
        "ReportPhoto",
        "GetPhotoThumbnail",
        "GetStatistics",
        "Health",
        "GetNews",
        "CreateNews",
        "UpdateNews",
        "DeleteNews",
        "MySubscriptions",
        "UpdateMySubscriptions",
        "GetReferenceData",
        "GetRingColours",
        "UpdateRingColour",
        "Login",
        "Register",
        "SetPassword",
        "ForgotPassword",
        "AccountHistory",
        "AccountDetails",
        "AdminUsers",
        "BanUser",
        "UnbanUser",
        "DeleteUser",
        "UpdateAccount",
        "ChangePassword",
        "DeleteAccount",
        "DisownSighting",
        "LookupBird",
        "BirdDocument",
        "BirdDocuments",
    ];

    [Fact]
    public void Every_upload_route_declares_the_expected_request_size_limit()
    {
        var uploadOptions = this.factory.Services.GetRequiredService<PhotoUploadOptions>();
        var expected = ExpectedUploadLimits(uploadOptions);

        var endpoints = this.factory.Services.GetRequiredService<EndpointDataSource>().Endpoints;

        foreach (var (name, expectedBytes) in expected)
        {
            var endpoint = endpoints.SingleOrDefault(e => e.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName == name);
            endpoint.ShouldNotBeNull($"No endpoint named '{name}' was found.");

            var limit = endpoint.Metadata.GetMetadata<IRequestSizeLimitMetadata>();
            limit.ShouldNotBeNull($"'{name}' has no IRequestSizeLimitMetadata.");
            limit.MaxRequestBodySize.ShouldBe(expectedBytes, $"'{name}' has the wrong request size limit.");

            if (RoutesNeedingOwnFormLimit.Contains(name))
            {
                var formLimit = endpoint.Metadata.GetMetadata<IFormOptionsMetadata>();
                formLimit.ShouldNotBeNull($"'{name}' has no IFormOptionsMetadata.");
                formLimit.MultipartBodyLengthLimit.ShouldBe(expectedBytes, $"'{name}' has the wrong multipart form limit.");
            }
        }
    }

    [Fact]
    public void Every_route_either_declares_a_request_size_limit_or_is_on_the_no_upload_allowlist()
    {
        var uploadOptions = this.factory.Services.GetRequiredService<PhotoUploadOptions>();
        var expected = ExpectedUploadLimits(uploadOptions);

        var endpoints = this.factory.Services.GetRequiredService<EndpointDataSource>().Endpoints;

        var named = endpoints
            .Select(e => (Endpoint: e, Name: e.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName))
            .ToList();

        foreach (var (endpoint, name) in named)
        {
            name.ShouldNotBeNull($"Endpoint '{endpoint.DisplayName}' has no name — every route in this API must call .WithName(...).");
        }

        var withLimit = named
            .Where(e => e.Endpoint.Metadata.GetMetadata<IRequestSizeLimitMetadata>() is not null)
            .Select(e => e.Name!)
            .ToHashSet();
        var withoutLimit = named
            .Where(e => e.Endpoint.Metadata.GetMetadata<IRequestSizeLimitMetadata>() is null)
            .Select(e => e.Name!)
            .ToHashSet();

        withLimit.ShouldBe(expected.Keys.ToHashSet(), ignoreOrder: true);
        withoutLimit.ShouldBe(NonUploadRouteNames.ToHashSet(), ignoreOrder: true);
    }

    private static Dictionary<string, long> ExpectedUploadLimits(PhotoUploadOptions uploadOptions) =>
        new()
        {
            ["SubmitSighting"] = RequestLimits.MultipartBodyBytes(uploadOptions.MaxFileCount, uploadOptions.MaxFileSizeBytes),
            ["SubmitSightingBatch"] = RequestLimits.BatchBodyBytes(uploadOptions.MaxBatchSizeBytes),
            ["ImportPreview"] = RequestLimits.MaxImportFileBytes,
            ["ImportCommit"] = RequestLimits.MaxImportFileBytes,
            ["ImportSpotlogsPreview"] = RequestLimits.MaxImportFileBytes,
            ["ImportSpotlogsCommit"] = RequestLimits.MaxImportFileBytes,
            // /admin/news/photos only ever reads a single file (see NewsEndpoints), so this is
            // sized for 1 file, not PhotoUploadOptions.MaxFileCount.
            ["UploadNewsPhoto"] = RequestLimits.MultipartBodyBytes(1, uploadOptions.MaxFileSizeBytes),
            ["UploadNewsEmbed"] = RequestLimits.MultipartBodyBytes(1, UploadNewsEmbedCommandValidator.MaxSizeBytes),
        };

    [Fact]
    public void The_multipart_ceiling_formula_allows_one_extra_file_of_headroom()
    {
        // Every other assertion in this file computes both sides with RequestLimits.MultipartBodyBytes,
        // so a change to the formula itself would move every route's ceiling in lockstep and still pass.
        // This pins the intent — one file's worth of headroom for part headers and form fields — so that
        // change has to be deliberate.
        RequestLimits.MultipartBodyBytes(3, 2000).ShouldBe(8000);
    }
}
