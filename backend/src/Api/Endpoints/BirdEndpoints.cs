namespace Api.Endpoints;

using Application.Abstractions;
using Application.Features.Birds.Export;
using Application.Features.Birds.Lookup;
using MediatR;
using Microsoft.AspNetCore.RateLimiting;

public static class BirdEndpoints
{
    public static IEndpointRouteBuilder MapBirdEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/birds").WithTags("Birds");

        group.MapGet("/lookup", async (
                string? metalRing, string? colourRingCode, string? colourRingColour, ISender sender, CancellationToken ct) =>
            {
                var response = await sender.Send(new LookupBirdQuery(metalRing, colourRingCode, colourRingColour), ct);
                return Results.Ok(response);
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimiting.LookupPolicy)
            .WithName("LookupBird")
            .WithSummary("Look up a bird by metal ring or colour ring code, with sighting history and photos.")
            .Produces<BirdLookupResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{metalRing}/document", async (
                string metalRing,
                string? format,
                ISender sender,
                ISpreadsheetWriter writer,
                IBirdPdfGenerator pdf,
                CancellationToken ct) =>
            {
                var model = await sender.Send(new BirdExportQuery(metalRing), ct);
                var code = (model.ColourRingCode ?? model.MetalRing).Replace(":", string.Empty);
                var fileBase = $"{code}-Data";

                if (string.Equals(format, "pdf", StringComparison.OrdinalIgnoreCase))
                {
                    return Results.File(pdf.Generate(model), "application/pdf", $"{fileBase}.pdf");
                }

                var (headers, rows) = BirdExcelLayout.Build(model);
                var xlsx = writer.WriteXlsx(headers, rows, "Data");
                return Results.File(
                    xlsx,
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    $"{fileBase}.xlsx");
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimiting.LookupPolicy)
            .WithName("BirdDocument")
            .WithSummary("Download a single bird's data as a PDF or Excel file.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }
}
