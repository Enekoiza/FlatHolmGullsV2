namespace Application.Features.Account;

using Application.Abstractions;
using Application.Common.Email;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// Removes an account and its subscriptions. Its sightings keep their name and email, as ones
/// sent without an account.
/// </summary>
public sealed class AccountDeleter
{
    private readonly IApplicationDbContext dbContext;
    private readonly IUserAccounts accounts;
    private readonly IEmailQueue emailQueue;

    public AccountDeleter(IApplicationDbContext dbContext, IUserAccounts accounts, IEmailQueue emailQueue)
    {
        this.dbContext = dbContext;
        this.accounts = accounts;
        this.emailQueue = emailQueue;
    }

    public async Task DeleteAsync(string userId, CancellationToken cancellationToken)
    {
        var email = await this.accounts.EmailOfAsync(userId, cancellationToken);

        // Together, so that a failed account delete keeps the subscriptions.
        await this.dbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            // A retry runs this again from the start, and the tracker still holds the failed attempt.
            this.dbContext.ChangeTracker.Clear();
            await using var transaction = await this.dbContext.Database.BeginTransactionAsync(cancellationToken);

            var subscriptions = await this.dbContext.RingSubscribers
                .Where(r => r.Email == email)
                .ToListAsync(cancellationToken);
            this.dbContext.RingSubscribers.RemoveRange(
                subscriptions.Where(r => EmailMatching.IsSameAddress(r.Email, email)));

            var preferenceTokens = await this.dbContext.EmailPreferenceTokens
                .Where(t => t.Email == email)
                .ToListAsync(cancellationToken);
            this.dbContext.EmailPreferenceTokens.RemoveRange(
                preferenceTokens.Where(t => EmailMatching.IsSameAddress(t.Email, email)));

            await this.dbContext.SaveChangesAsync(cancellationToken);
            await this.accounts.DeleteAsync(userId, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });

        const string Subject = "Your Flat Holm Gulls account has been deleted";
        await this.emailQueue.EnqueueAsync(
            new EmailMessage(
                email,
                Subject,
                EmailTemplate.Wrap(
                    Subject,
                    "<p>Your account and its bird notifications have been deleted.</p>" +
                    "<p>The sightings you sent are kept in the records.</p>")),
            CancellationToken.None);
    }
}
