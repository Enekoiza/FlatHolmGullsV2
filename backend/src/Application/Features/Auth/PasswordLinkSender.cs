namespace Application.Features.Auth;

using System.Net;
using System.Security.Cryptography;
using System.Text;
using Application.Abstractions;
using Application.Common.Email;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

/// <summary>Emails the single-use link that sets an account's password: to confirm it, or to reset it.</summary>
public sealed class PasswordLinkSender
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

    /// <summary>The shortest gap between two links to one account, so the form cannot flood an inbox.</summary>
    private static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(2);

    private readonly IApplicationDbContext dbContext;
    private readonly IDateTimeProvider clock;
    private readonly IEmailQueue emailQueue;
    private readonly AppOptions appOptions;

    public PasswordLinkSender(
        IApplicationDbContext dbContext, IDateTimeProvider clock, IEmailQueue emailQueue, AppOptions appOptions)
    {
        this.dbContext = dbContext;
        this.clock = clock;
        this.emailQueue = emailQueue;
        this.appOptions = appOptions;
    }

    public static string Hash(string token) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public async Task SendAsync(UserAccount account, CancellationToken cancellationToken)
    {
        var profile = await this.dbContext.UserProfiles.AsNoTracking()
            .SingleOrDefaultAsync(p => p.UserId == account.UserId, cancellationToken);

        // Only public accounts have a profile, and a banned one gets no way back in.
        if (profile is null || profile.BannedTs is not null || account.IsAdmin)
        {
            return;
        }

        var now = this.clock.UtcNow;
        var existing = await this.dbContext.AccountTokens
            .Where(t => t.UserId == account.UserId)
            .ToListAsync(cancellationToken);
        if (existing.Any(t => now - t.CreatedTs < Cooldown))
        {
            return;
        }

        var token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        this.dbContext.AccountTokens.RemoveRange(existing);
        this.dbContext.AccountTokens.Add(new AccountToken
        {
            UserId = account.UserId,
            TokenHash = Hash(token),
            CreatedTs = now,
            ExpiresTs = now + Lifetime,
        });
        await this.dbContext.SaveChangesAsync(cancellationToken);

        // In the fragment, which browsers never send to a server, so it stays out of access logs.
        var url = $"{this.appOptions.PublicUrl.TrimEnd('/')}/set-password#token={token}";
        var subject = account.IsConfirmed ? "Reset your Flat Holm Gulls password" : "Confirm your Flat Holm Gulls account";
        var action = account.IsConfirmed ? "Choose a new password" : "Create your password";
        var intro = account.IsConfirmed
            ? "Use this link to choose a new password for your account."
            : "Use this link to create a password and confirm your account.";
        var body =
            $"<p>Hello {WebUtility.HtmlEncode(profile.FirstName)},</p>" +
            $"<p>{intro}</p>" +
            EmailTemplate.Button(action, url) +
            "<p>The link works once and expires in 24 hours. If you did not ask for it, you can ignore this email.</p>";

        await this.emailQueue.EnqueueAsync(
            new EmailMessage(account.Email, subject, EmailTemplate.Wrap(subject, body)), cancellationToken);
    }
}
