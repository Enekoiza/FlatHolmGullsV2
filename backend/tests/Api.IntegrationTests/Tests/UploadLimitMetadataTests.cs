namespace Api.IntegrationTests.Tests;

using Api.Common;
using Api.IntegrationTests.Harness;
using Application.Abstractions;
using Application.Features.News;
using Microsoft.AspNetCore.Antiforgery;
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
public sealed class UploadLimitMetadataTests : IntegrationTestBase
{
    public UploadLimitMetadataTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public void Every_upload_route_declares_the_expected_request_size_limit()
    {
        var uploadOptions = this.Factory.Services.GetRequiredService<PhotoUploadOptions>();

        var expected = new Dictionary<string, long>
        {
            ["SubmitSighting"] = RequestLimits.MultipartBodyBytes(uploadOptions.MaxFileCount, uploadOptions.MaxFileSizeBytes),
            ["ImportPreview"] = RequestLimits.MaxImportFileBytes,
            ["ImportCommit"] = RequestLimits.MaxImportFileBytes,
            ["ImportSpotlogsPreview"] = RequestLimits.MaxImportFileBytes,
            ["ImportSpotlogsCommit"] = RequestLimits.MaxImportFileBytes,
            // /admin/news/photos only ever reads a single file (see NewsEndpoints), so this is
            // sized for 1 file, not PhotoUploadOptions.MaxFileCount.
            ["UploadNewsPhoto"] = RequestLimits.MultipartBodyBytes(1, uploadOptions.MaxFileSizeBytes),
            ["UploadNewsEmbed"] = RequestLimits.MultipartBodyBytes(1, UploadNewsEmbedCommandValidator.MaxSizeBytes),
        };

        var endpoints = this.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints;

        foreach (var (name, expectedBytes) in expected)
        {
            var endpoint = endpoints.SingleOrDefault(e => e.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName == name);
            endpoint.ShouldNotBeNull($"No endpoint named '{name}' was found.");

            var limit = endpoint.Metadata.GetMetadata<IRequestSizeLimitMetadata>();
            limit.ShouldNotBeNull($"'{name}' has no IRequestSizeLimitMetadata.");
            limit.MaxRequestBodySize.ShouldBe(expectedBytes, $"'{name}' has the wrong request size limit.");
        }
    }

    [Fact]
    public void No_multipart_route_is_left_without_a_request_size_limit()
    {
        var endpoints = this.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints;

        // .DisableAntiforgery() stamps AntiforgeryMetadata with RequiresValidation = false — every
        // route that accepts a raw request body outside the JSON model binder (i.e. every upload
        // route) opts out of antiforgery this way, so this filter finds exactly the routes that
        // need a size ceiling above the global JSON limit.
        var antiforgeryDisabledEndpoints = endpoints
            .Where(e => e.Metadata.GetMetadata<IAntiforgeryMetadata>() is { RequiresValidation: false })
            .ToList();

        // Deliberately brittle: adding a new upload route must force a conscious update of this
        // count (and the expectation map in the test above), not silently pass with a weaker check.
        antiforgeryDisabledEndpoints.Count.ShouldBe(7);

        foreach (var endpoint in antiforgeryDisabledEndpoints)
        {
            var limit = endpoint.Metadata.GetMetadata<IRequestSizeLimitMetadata>();
            limit.ShouldNotBeNull($"'{endpoint.DisplayName}' disables antiforgery but has no IRequestSizeLimitMetadata.");
        }
    }
}
