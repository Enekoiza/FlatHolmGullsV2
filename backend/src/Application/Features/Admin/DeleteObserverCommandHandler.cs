namespace Application.Features.Admin;

using Application.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;

public sealed class DeleteObserverCommandHandler : IRequestHandler<DeleteObserverCommand>
{
    private readonly IApplicationDbContext dbContext;

    public DeleteObserverCommandHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task Handle(DeleteObserverCommand request, CancellationToken cancellationToken)
    {
        var contacts = await this.dbContext.EmailContacts
            .Where(e => e.Address == request.Email)
            .ToListAsync(cancellationToken);

        if (contacts.Count == 0)
        {
            return;
        }

        this.dbContext.EmailContacts.RemoveRange(contacts);
        await this.dbContext.SaveChangesAsync(cancellationToken);
    }
}
