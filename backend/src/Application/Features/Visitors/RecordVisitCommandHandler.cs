namespace Application.Features.Visitors;

using Application.Abstractions;
using Domain.Entities;
using MediatR;

public sealed class RecordVisitCommandHandler : IRequestHandler<RecordVisitCommand>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IIpGeolocator geolocator;
    private readonly IDateTimeProvider clock;

    public RecordVisitCommandHandler(
        IApplicationDbContext dbContext,
        IIpGeolocator geolocator,
        IDateTimeProvider clock)
    {
        this.dbContext = dbContext;
        this.geolocator = geolocator;
        this.clock = clock;
    }

    public async Task Handle(RecordVisitCommand request, CancellationToken cancellationToken)
    {
        var location = await this.geolocator.LocateAsync(request.Ip, cancellationToken);

        this.dbContext.Visitors.Add(new Visitor
        {
            Ip = request.Ip,
            Country = location?.Country,
            City = location?.City,
            Ts = this.clock.UtcNow,
            IsMobile = request.IsMobile,
        });

        await this.dbContext.SaveChangesAsync(cancellationToken);
    }
}
