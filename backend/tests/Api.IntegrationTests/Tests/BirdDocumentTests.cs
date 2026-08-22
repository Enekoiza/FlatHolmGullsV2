namespace Api.IntegrationTests.Tests;

using System.Net;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Shouldly;
using Xunit;

/// <summary>
/// The public document-download endpoint used to be reached (and internally resolve) by metal
/// ring, and embedded that metal ring directly in the generated file's content and its
/// Content-Disposition file name — visible to whoever downloaded it regardless of how they found
/// the link. It's now reached by PublicId, and the metal ring must not appear anywhere in the
/// response.
/// </summary>
public sealed class BirdDocumentTests : IntegrationTestBase
{
    public BirdDocumentTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Downloading_by_public_id_succeeds_and_the_file_name_never_contains_the_metal_ring()
    {
        var bird = SeedData.Bird(metalRing: "GJDOC001", colourRingCode: "D01", colourRingColour: "Orange");
        await this.SeedAsync(db => { db.Birds.Add(bird); return Task.CompletedTask; });

        var client = this.CreateClient();

        var response = await client.GetAsync($"/birds/{bird.PublicId}/document?format=xlsx");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
            ?? response.Content.Headers.ContentDisposition?.FileName;
        fileName.ShouldNotBeNull();
        fileName.ShouldNotContain(bird.MetalRing);
    }

    [Fact]
    public async Task Downloading_a_pdf_by_public_id_succeeds_and_the_file_name_never_contains_the_metal_ring()
    {
        var bird = SeedData.Bird(metalRing: "GJDOC002");
        await this.SeedAsync(db => { db.Birds.Add(bird); return Task.CompletedTask; });

        var client = this.CreateClient();

        var response = await client.GetAsync($"/birds/{bird.PublicId}/document?format=pdf");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
            ?? response.Content.Headers.ContentDisposition?.FileName;
        fileName.ShouldNotBeNull();
        fileName.ShouldNotContain(bird.MetalRing);
    }

    [Fact]
    public async Task Downloading_by_metal_ring_no_longer_resolves()
    {
        var bird = SeedData.Bird(metalRing: "GJDOC003");
        await this.SeedAsync(db => { db.Birds.Add(bird); return Task.CompletedTask; });

        var client = this.CreateClient();

        var response = await client.GetAsync("/birds/GJDOC003/document?format=xlsx");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Downloading_an_unknown_public_id_returns_404()
    {
        var client = this.CreateClient();

        var response = await client.GetAsync("/birds/doesnotexist12/document?format=xlsx");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
