namespace Api.IntegrationTests.Tests;

using Api.Endpoints;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

/// <summary>
/// AuditBehaviour writes a generic "Handled X" entry for every Command, except for commands that
/// write their own detailed entry (ISelfAudited) or are exempt entirely (IAuditExempt). Those
/// three categories must not overlap or double up for the same request.
/// </summary>
public sealed class AuditLoggingTests : IntegrationTestBase
{
    public AuditLoggingTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task An_ordinary_admin_command_still_writes_the_generic_audit_entry()
    {
        const string email = "audited-observer@example.test";
        await this.SeedAsync(db =>
        {
            db.EmailContacts.Add(new Domain.Entities.EmailContact { Address = email, Name = "Audited Observer" });
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        (await client.DeleteAsync($"/admin/observers/{Uri.EscapeDataString(email)}")).EnsureSuccessStatusCode();

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var entry = await dbContext.AuditLogs.SingleAsync(a => a.Class == typeof(Application.Features.Admin.DeleteObserverCommand).FullName);

        entry.Type.ShouldBe("Command");
        entry.Message.ShouldBe("Handled DeleteObserverCommand");
    }

    [Fact]
    public async Task Updating_a_bird_does_not_also_write_the_generic_audit_entry()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJAUDIT1", colourRingCode: "J91", colourRingColour: "White", specie: "Herring Gull"));
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var request = new UpdateBirdRequest(null, "Lesser Black-backed Gull", true, null, null, "J91", "White", null, null, null, null, null);
        (await client.PutAsJsonAsync("/admin/birds/GJAUDIT1", request)).EnsureSuccessStatusCode();

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();

        // Exactly one row for this request: the detailed DataChange entry, never the generic
        // "Handled UpdateBirdCommand" one too.
        var entries = await dbContext.AuditLogs
            .Where(a => a.Class == typeof(Application.Features.Admin.Birds.UpdateBirdCommand).FullName)
            .ToListAsync();

        var entry = entries.ShouldHaveSingleItem();
        entry.Type.ShouldBe("DataChange");
    }

    [Theory]
    [InlineData("/admin/import/preview", "ImportPreviewCommand")]
    [InlineData("/admin/import/commit", "ImportBirdsCommand")]
    [InlineData("/admin/import/spotlogs/preview", "ImportSpotlogsPreviewCommand")]
    [InlineData("/admin/import/spotlogs/commit", "ImportSpotlogsCommand")]
    public async Task A_failed_import_writes_one_audit_entry_with_the_file_name_and_cause(string route, string command)
    {
        var client = await this.CreateAuthenticatedClientAsync();
        var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(BrokenWorkbook.WithMissingPart()), "file", "sightings.xlsx" },
        };

        await client.PostAsync(route, form);

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var className = $"Application.Features.Admin.Import.{command}";
        var entry = (await dbContext.AuditLogs.Where(a => a.Class == className).ToListAsync()).ShouldHaveSingleItem();

        entry.Type.ShouldBe("ImportFailed");
        entry.Message.ShouldBe(
            "Import of \"sightings.xlsx\" failed: The Excel file is invalid. Open it in Excel, save a new copy as .xlsx and try again. "
            + "(cause: InvalidOperationException: Specified part does not exist in the package.)");
    }
}
