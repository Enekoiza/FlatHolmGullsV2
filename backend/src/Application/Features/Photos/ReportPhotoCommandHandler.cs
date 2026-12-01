namespace Application.Features.Photos;

using Application.Abstractions;
using Application.Common.Email;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;

public sealed class ReportPhotoCommandHandler : IRequestHandler<ReportPhotoCommand>
{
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
        var photo = await this.dbContext.Photos.FirstOrDefaultAsync(p => p.Id == request.PhotoId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.PhotoNotFound, "We couldn't find that photo.");

        photo.ReportCount++;
        photo.LastReportedAt = this.clock.UtcNow;
        await this.dbContext.SaveChangesAsync(cancellationToken);

        await this.NotifyAdminsAsync(photo.Id, photo.MetalRing, photo.ReportCount, cancellationToken);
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
