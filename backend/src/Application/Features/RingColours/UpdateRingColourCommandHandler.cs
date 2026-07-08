namespace Application.Features.RingColours;

using Application.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;

public sealed class UpdateRingColourCommandHandler : IRequestHandler<UpdateRingColourCommand>
{
    private readonly IApplicationDbContext dbContext;

    public UpdateRingColourCommandHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task Handle(UpdateRingColourCommand request, CancellationToken cancellationToken)
    {
        var colour = await this.dbContext.RingColours
            .FirstOrDefaultAsync(c => c.Name == request.Name, cancellationToken);

        if (colour is null)
        {
            return;
        }

        colour.Enabled = request.Enabled;
        await this.dbContext.SaveChangesAsync(cancellationToken);
    }
}
