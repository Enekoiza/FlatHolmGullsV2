namespace Api.IntegrationTests.Tests;

using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

public sealed class LockBirdForUpdateTests : IntegrationTestBase
{
    public LockBirdForUpdateTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task LockBirdForUpdateAsync_refreshes_a_bird_already_tracked_from_before_the_lock()
    {
        // Reproduces the bug behind SubmitSightingCommandHandler's stale wasAlive/VerifyNotAlreadyDeadAsync
        // reads: a bird resolved (and tracked) earlier in the same DbContext — exactly what
        // ResolveBirdAsync does before the transaction starts — must see the row's current
        // committed value after the FOR UPDATE lock is acquired, not the value from when it was
        // first read. Without merging the locked row's values onto the tracked instance, EF's
        // identity resolution hands back the pre-lock instance untouched, so a concurrent commit
        // that happened while this request was waiting on the lock would be invisible.
        const string metalRing = "GJLOCK01";
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing, "F:L01", "Orange", alive: true));
            return Task.CompletedTask;
        });

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();

        // Mirrors ResolveBirdAsync: a tracking query that runs before any transaction/lock.
        var bird = await dbContext.Birds.SingleAsync(b => b.MetalRing == metalRing);
        bird.Alive.ShouldBeTrue();

        // Simulate a concurrent request committing a change to this row's Alive value —
        // through a separate DbContext, as a genuinely concurrent HTTP request would use.
        using (var otherScope = this.Factory.Services.CreateScope())
        {
            var otherDbContext = otherScope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
            var otherBird = await otherDbContext.Birds.SingleAsync(b => b.MetalRing == metalRing);
            otherBird.Alive = false;
            await otherDbContext.SaveChangesAsync();
        }

        await dbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync();
            await dbContext.LockBirdForUpdateAsync(metalRing, CancellationToken.None);

            // The row lock waited until the concurrent commit above finished, so this must
            // observe that commit's value — not the Alive=true value read before the lock was
            // taken.
            bird.Alive.ShouldBeFalse();

            await transaction.CommitAsync();
        });
    }
}
