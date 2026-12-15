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

        // The public routes only hide a photo while its row says so; a file with no row is served.
        // So the row must outlive the file: hide it first, remove the file, and only then remove
        // the row. If the file cannot be removed this throws PhotoFileDeletionException with the
        // row still hidden, so nothing is served and the administrator can simply retry. Once the
        // file is gone the row is removed with CancellationToken.None: a client disconnect at that
        // point must not leave a hidden row whose file no longer exists.
        photo.IsHidden = true;
        await this.dbContext.SaveChangesAsync(cancellationToken);

        try
        {
            await this.photoStorage.DeleteAsync(photo.PhotoName, cancellationToken);
        }
        catch (IOException ex)
        {
            throw new PhotoFileDeletionException(
                ErrorCodes.PhotoFileNotDeleted,
                "The photo is hidden but its file couldn't be removed. Please try again to finish deleting it.",
                ex);
        }

        this.dbContext.Photos.Remove(photo);
        await this.dbContext.SaveChangesAsync(CancellationToken.None);
    }
}
