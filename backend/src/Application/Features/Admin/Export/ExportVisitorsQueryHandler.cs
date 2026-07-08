namespace Application.Features.Admin.Export;

using Application.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Formatting;

public sealed class ExportVisitorsQueryHandler : IRequestHandler<ExportVisitorsQuery, ExportData>
{
    private static readonly string[] Headers =
    [
        "IP", "Country", "City", "When", "Mobile", "Data submitted", "Photo submitted", "Email submitted",
    ];

    private readonly IApplicationDbContext dbContext;

    public ExportVisitorsQueryHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<ExportData> Handle(ExportVisitorsQuery request, CancellationToken cancellationToken)
    {
        var visitors = await this.dbContext.Visitors.AsNoTracking()
            .OrderByDescending(v => v.Ts)
            .ToListAsync(cancellationToken);

        var rows = visitors
            .Select(v => (IReadOnlyList<string>)new[]
            {
                v.Ip ?? string.Empty,
                v.Country ?? string.Empty,
                v.City ?? string.Empty,
                v.Ts.ToBritishDateTime(),
                YesNo(v.IsMobile),
                YesNo(v.IsDataSubmitted),
                YesNo(v.IsPhotoSubmitted),
                YesNo(v.IsEmailSubmitted),
            })
            .ToList();

        return new(Headers, rows);
    }

    private static string YesNo(bool value) => value ? "Yes" : "No";
}
