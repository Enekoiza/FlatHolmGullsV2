namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using Api.Endpoints;
using Api.IntegrationTests.Harness;
using Application.Features.RingColours;
using Domain.Entities;
using Shouldly;
using Xunit;

public sealed class RingColoursTests : IntegrationTestBase
{
    public RingColoursTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Get_ring_colours_is_public()
    {
        await this.SeedAsync(db =>
        {
            db.RingColours.Add(new RingColour { Name = "Yellow", Enabled = true, SortOrder = 1 });
            return Task.CompletedTask;
        });

        var client = this.CreateClient();

        var colours = await client.GetFromJsonAsync<List<RingColourDto>>("/ring-colours");

        colours!.ShouldContain(c => c.Name == "Yellow" && c.Enabled);
    }

    [Fact]
    public async Task Update_ring_colour_without_a_token_returns_401()
    {
        var client = this.CreateClient();

        var response = await client.PutAsJsonAsync("/admin/ring-colours/Yellow", new UpdateRingColourRequest(false));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Update_ring_colour_with_a_token_disables_it()
    {
        await this.SeedAsync(db =>
        {
            db.RingColours.Add(new RingColour { Name = "Green", Enabled = true, SortOrder = 2 });
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.PutAsJsonAsync("/admin/ring-colours/Green", new UpdateRingColourRequest(false));
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var colours = await client.GetFromJsonAsync<List<RingColourDto>>("/ring-colours");
        colours!.ShouldContain(c => c.Name == "Green" && !c.Enabled);
    }
}
