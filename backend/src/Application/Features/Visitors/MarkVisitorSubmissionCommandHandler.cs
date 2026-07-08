namespace Application.Features.Visitors;

using Application.Abstractions;
using Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

public sealed class MarkVisitorSubmissionCommandHandler : IRequestHandler<MarkVisitorSubmissionCommand>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IIpGeolocator geolocator;
    private readonly IDateTimeProvider clock;

    public MarkVisitorSubmissionCommandHandler(
        IApplicationDbContext dbContext,
        IIpGeolocator geolocator,
        IDateTimeProvider clock)
    {
        this.dbContext = dbContext;
        this.geolocator = geolocator;
        this.clock = clock;
    }

    public async Task Handle(MarkVisitorSubmissionCommand request, CancellationToken cancellationToken)
    {
        var visitor = string.IsNullOrWhiteSpace(request.Ip)
            ? null
            : await this.dbContext.Visitors
                .Where(v => v.Ip == request.Ip)
                .OrderByDescending(v => v.Ts)
                .FirstOrDefaultAsync(cancellationToken);

        if (visitor is null)
        {
            var location = await this.geolocator.LocateAsync(request.Ip, cancellationToken);
            visitor = new Visitor
            {
                Ip = request.Ip,
                Country = location?.Country,
                City = location?.City,
                Ts = this.clock.UtcNow,
                IsMobile = request.IsMobile,
            };
            this.dbContext.Visitors.Add(visitor);
        }

        visitor.IsDataSubmitted = true;
        visitor.IsPhotoSubmitted = visitor.IsPhotoSubmitted || request.HasPhoto;
        visitor.IsEmailSubmitted = visitor.IsEmailSubmitted || request.HasEmail;

        await this.dbContext.SaveChangesAsync(cancellationToken);
    }
}
