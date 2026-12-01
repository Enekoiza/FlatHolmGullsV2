namespace Application.Features.Admin.Photos;

using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;

public sealed class ModeratePhotoCommandHandler : IRequestHandler<ModeratePhotoCommand>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IDateTimeProvider clock;

    public ModeratePhotoCommandHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    {
        this.dbContext = dbContext;
        this.clock = clock;
    }

    public async Task Handle(ModeratePhotoCommand request, CancellationToken cancellationToken)
    {
        var photo = await this.dbContext.Photos.FirstOrDefaultAsync(p => p.Id == request.PhotoId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.PhotoNotFound, "We couldn't find a photo with that id.");

        switch (request.Action)
        {
            case PhotoModerationAction.Hide:
                // Hiding stops new public responses only; copies already cached under PhotoEndpoints.PublicCacheControl may live on (accepted limitation).
                photo.IsHidden = true;
                break;
            case PhotoModerationAction.Show:
                photo.IsHidden = false;
                break;
        }

        // Every decision counts as a review, so the photo leaves the "not yet reviewed" filter, and the "reported" filter until a newer report arrives (see GalleryPhotosQueryHandler).
        photo.ReviewedAt = this.clock.UtcNow;
        await this.dbContext.SaveChangesAsync(cancellationToken);
    }
}
