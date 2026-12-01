namespace Application.Features.Photos;

using Application.Abstractions;
using Application.Common.Email;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;

public sealed class ReportPhotoCommandHandler : IRequestHandler<ReportPhotoCommand>
{
    private static readonly TimeSpan NotificationQuietPeriod = TimeSpan.FromHours(1);

    private readonly IApplicationDbContext dbContext;
    private readonly IEmailQueue emailQueue;
    private readonly IDateTimeProvider clock;
    private readonly AppOptions appOptions;

    public ReportPhotoCommandHandler(
        IApplicationDbContext dbContext, IEmailQueue emailQueue, IDateTimeProvider clock, AppOptions appOptions)
    {
        this.dbContext = dbContext;
        this.emailQueue = emailQueue;
        this.clock = clock;
        this.appOptions = appOptions;
    }

    public async Task Handle(ReportPhotoCommand request, CancellationToken cancellationToken)
    {
        var now = this.clock.UtcNow;
        var quietSince = now - NotificationQuietPeriod;

        // The counter always goes up, but the email only goes out when no other report landed in
        // the last hour. Both are single atomic UPDATEs, so concurrent reports are never lost and
        // exactly one of them wins the right to notify.
        var claimed = await this.dbContext.Photos
            .Where(p => p.Id == request.PhotoId && !p.IsHidden && (p.LastReportedAt == null || p.LastReportedAt <= quietSince))
            .ExecuteUpdateAsync(
                s => s.SetProperty(p => p.ReportCount, p => p.ReportCount + 1).SetProperty(p => p.LastReportedAt, now),
                cancellationToken);

        if (claimed == 0)
        {
            var counted = await this.dbContext.Photos
                .Where(p => p.Id == request.PhotoId && !p.IsHidden)
                .ExecuteUpdateAsync(
                    s => s.SetProperty(p => p.ReportCount, p => p.ReportCount + 1).SetProperty(p => p.LastReportedAt, now),
                    cancellationToken);

            if (counted == 0)
            {
                // A hidden photo is treated as missing, as on the public /photos routes, so reports can't probe for it.
                throw new NotFoundException(ErrorCodes.PhotoNotFound, "We couldn't find that photo.");
            }

            return;
        }

        var row = await this.dbContext.Photos.AsNoTracking()
            .Where(p => p.Id == request.PhotoId)
            .Select(p => new { p.MetalRing, p.ReportCount })
            .FirstOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return;
        }

        await this.NotifyAdminsAsync(request.PhotoId, row.MetalRing, row.ReportCount, cancellationToken);
    }

    private async Task NotifyAdminsAsync(int photoId, string? metalRing, int reportCount, CancellationToken cancellationToken)
    {
        var recipients = await this.dbContext.AdminNotificationRecipients.AsNoTracking()
            .Where(r => r.IsActive)
            .Select(r => r.Email)
            .ToListAsync(cancellationToken);

        if (recipients.Count == 0)
        {
            return;
        }

        const string subject = "A sighting photo was reported";
        var galleryUrl = $"{this.appOptions.PublicUrl.TrimEnd('/')}/admin/gallery";
        var html = EmailTemplate.Wrap(
            subject,
            "<p>A visitor reported a photo as inappropriate. It stays visible until you hide it.</p>"
            + EmailTemplate.DetailTable(
            [
                ("Photo", $"#{photoId}"),
                ("Ring", string.IsNullOrWhiteSpace(metalRing) ? "Not linked to a gull" : metalRing),
                ("Reports so far", reportCount.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ])
            + EmailTemplate.Button("Review in the gallery", galleryUrl));

        foreach (var email in recipients)
        {
            await this.emailQueue.EnqueueAsync(new EmailMessage(email, subject, html), cancellationToken);
        }
    }
}
