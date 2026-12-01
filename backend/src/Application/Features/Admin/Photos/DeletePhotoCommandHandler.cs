namespace Application.Features.Admin.Photos;

using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;

public sealed class DeletePhotoCommandHandler : IRequestHandler<DeletePhotoCommand>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IPhotoStorage photoStorage;

    public DeletePhotoCommandHandler(IApplicationDbContext dbContext, IPhotoStorage photoStorage)
    {
        this.dbContext = dbContext;
        this.photoStorage = photoStorage;
    }

    public async Task Handle(DeletePhotoCommand request, CancellationToken cancellationToken)
    {
        var photo = await this.dbContext.Photos.FirstOrDefaultAsync(p => p.Id == request.PhotoId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.PhotoNotFound, "We couldn't find a photo with that id.");

        // The row is the source of truth: delete it first, then the file on a best-effort basis
        // (see DeleteSpotlogCommandHandler) — a file left behind is only disk waste, while a row
        // left behind after its file is gone would 404 every time it is viewed.
        this.dbContext.Photos.Remove(photo);
        await this.dbContext.SaveChangesAsync(cancellationToken);
        await this.photoStorage.DeleteAsync(photo.PhotoName, cancellationToken);
    }
}
