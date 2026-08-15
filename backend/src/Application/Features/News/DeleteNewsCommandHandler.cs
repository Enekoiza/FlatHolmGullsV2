namespace Application.Features.News;

using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;

public sealed class DeleteNewsCommandHandler : IRequestHandler<DeleteNewsCommand>
{
    private readonly IApplicationDbContext dbContext;

    public DeleteNewsCommandHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task Handle(DeleteNewsCommand request, CancellationToken cancellationToken)
    {
        var item = await this.dbContext.News.FirstOrDefaultAsync(n => n.Id == request.Id, cancellationToken);

        if (item is null)
        {
            throw new NotFoundException(ErrorCodes.NewsNotFound, "We couldn't find a news item with that id.");
        }

        this.dbContext.News.Remove(item);
        await this.dbContext.SaveChangesAsync(cancellationToken);
    }
}
