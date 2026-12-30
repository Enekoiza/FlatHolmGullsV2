namespace Api.IntegrationTests.Tests;

using Api.IntegrationTests.Harness;
using Application.Abstractions;
using Application.Features.Account;
using Domain.Entities;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

public sealed class AccountDeletionFailureTests : IntegrationTestBase
{
    private const string Email = "ann@example.test";

    public AccountDeletionFailureTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task A_failed_account_delete_keeps_the_subscriptions_and_sends_nothing()
    {
        await this.SeedAsync(db =>
        {
            db.RingSubscribers.Add(new RingSubscriber { MetalRing = "GJ1234", Email = Email });
            db.EmailPreferenceTokens.Add(new EmailPreferenceToken
            {
                Email = Email,
                Token = "preference-token",
                CreatedTs = this.Factory.Clock.UtcNow,
            });
            return Task.CompletedTask;
        });
        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var deleter = new AccountDeleter(dbContext, new FailingDeleteAccounts(), this.Factory.EmailQueue);

        await Should.ThrowAsync<InvalidOperationException>(() => deleter.DeleteAsync("ann-id", CancellationToken.None));

        using var assertScope = this.Factory.Services.CreateScope();
        var assertContext = assertScope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        (await assertContext.RingSubscribers.CountAsync()).ShouldBe(1);
        (await assertContext.EmailPreferenceTokens.CountAsync()).ShouldBe(1);
        this.Factory.EmailQueue.Enqueued.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_delete_that_Identity_refuses_is_not_reported_as_done()
    {
        var userId = await this.CreateUserAsync(Email);
        using var scope = await this.ScopeWithStaleUserAsync(userId);
        var accounts = scope.ServiceProvider.GetRequiredService<IUserAccounts>();

        await Should.ThrowAsync<InvalidOperationException>(
            () => accounts.DeleteAsync(userId, CancellationToken.None));
    }

    [Fact]
    public async Task Ending_sessions_that_Identity_refuses_is_not_reported_as_done()
    {
        var userId = await this.CreateUserAsync(Email);
        using var scope = await this.ScopeWithStaleUserAsync(userId);
        var accounts = scope.ServiceProvider.GetRequiredService<IUserAccounts>();

        await Should.ThrowAsync<InvalidOperationException>(
            () => accounts.EndSessionsAsync(userId, CancellationToken.None));
    }

    // A scope that has already loaded the user, which another request then changes.
    private async Task<IServiceScope> ScopeWithStaleUserAsync(string userId)
    {
        var scope = this.Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>().FindByIdAsync(userId);
        await this.SeedAsync(async db =>
        {
            var user = await db.Users.SingleAsync(u => u.Id == userId);
            user.ConcurrencyStamp = Guid.NewGuid().ToString();
        });
        return scope;
    }

    private sealed class FailingDeleteAccounts : IUserAccounts
    {
        public Task<UserAccount?> FindByIdAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult<UserAccount?>(new UserAccount(userId, Email, false, true));

        public Task DeleteAsync(string userId, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("The delete failed.");

        public Task<UserAccount?> FindByEmailAsync(string email, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public bool IsReservedEmail(string email) => throw new NotSupportedException();

        public Task<UserAccount?> CreateUnconfirmedAsync(string email, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<UserAccount>> ListAsync(
            IReadOnlyCollection<string> userIds, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task EndSessionsAsync(string userId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<bool> CheckPasswordAsync(string userId, string password, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<bool> IsSessionValidAsync(string userId, string sessionKey, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<AuthenticatedUser?> SetPasswordAsync(
            string userId, string password, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task DeleteUnconfirmedAsync(string userId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
