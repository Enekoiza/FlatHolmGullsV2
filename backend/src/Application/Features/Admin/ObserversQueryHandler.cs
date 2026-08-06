namespace Application.Features.Admin;

using Application.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Formatting;

public sealed class ObserversQueryHandler : IRequestHandler<ObserversQuery, IReadOnlyList<ObserverDto>>
{
    private readonly IApplicationDbContext dbContext;

    public ObserversQueryHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<IReadOnlyList<ObserverDto>> Handle(ObserversQuery request, CancellationToken cancellationToken)
    {
        var contacts = await this.dbContext.EmailContacts.AsNoTracking().ToListAsync(cancellationToken);

        var stats = await this.dbContext.Spotlogs.AsNoTracking()
            .Where(s => s.Email != null)
            .GroupBy(s => s.Email!)
            .Select(g => new { Email = g.Key, Count = g.Count(), Last = g.Max(x => x.SubmissionTs) })
            .ToListAsync(cancellationToken);
        var statMap = stats.ToDictionary(x => x.Email, StringComparer.OrdinalIgnoreCase);

        return contacts
            .Select(contact =>
            {
                var count = 0;
                DateTime? last = null;
                if (contact.Address != null && statMap.TryGetValue(contact.Address, out var stat))
                {
                    count = stat.Count;
                    last = stat.Last;
                }

                return new ObserverDto(contact.Name, contact.Address, count, last?.ToBritishDate());
            })
            .OrderByDescending(o => o.Sightings)
            // EmailContact has no CreatedTs to pre-limit the query by (unlike
            // SubscribersQueryHandler/VisitorsQueryHandler), and this list is sorted by sighting
            // count — capping before that sort would risk dropping a long-time, highly-active
            // observer in favour of someone recently added. Capping the sorted result is a
            // partial mitigation: it doesn't reduce the underlying GroupBy scan, but it bounds
            // what's actually serialized and sent to the client.
            .Take(500)
            .ToList();
    }
}
