namespace Api.Endpoints;

using Application.Abstractions;
using Application.Features.Birds.Export;
using Application.Features.Birds.Lookup;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

public static class BirdEndpoints
{
    private const string XlsxContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string BatchFileBase = "Gulls-Data";

    public static IEndpointRouteBuilder MapBirdEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/birds").WithTags("Birds");

        group.MapGet("/lookup", async (
                string? metalRing, string? colourRingCode, string? colourRingColour, string? publicId, ISender sender, CancellationToken ct) =>
            {
                var response = await sender.Send(new LookupBirdQuery(metalRing, colourRingCode, colourRingColour, publicId), ct);
                return Results.Ok(response);
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimiting.LookupPolicy)
            .WithName("LookupBird")
            .WithSummary("Look up a bird by its public id, colour ring code, or (legacy links only) metal ring.")
            .Produces<BirdLookupResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/documents", async (
                [FromQuery(Name = "publicId")] string[]? publicIds,
                string? format,
                ISender sender,
                ISpreadsheetWriter writer,
                IBirdPdfGenerator pdf,
                CancellationToken ct) =>
            {
                var models = await sender.Send(new BirdBatchExportQuery(publicIds ?? []), ct);

                if (IsPdf(format))
                {
                    return Results.File(pdf.Generate(models), "application/pdf", $"{BatchFileBase}.pdf");
                }

                var (headers, rows) = BirdExcelLayout.Build(models);
                return Results.File(
                    writer.WriteXlsx(headers, rows, "Data"), XlsxContentType, $"{BatchFileBase}.xlsx");
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimiting.LookupPolicy)
            .WithName("BirdDocuments")
            .WithSummary("Download the data of several birds as one PDF or Excel file.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{publicId}/document", async (
                string publicId,
                string? format,
                ISender sender,
                ISpreadsheetWriter writer,
                IBirdPdfGenerator pdf,
                CancellationToken ct) =>
            {
                var model = await sender.Send(new BirdExportQuery(publicId), ct);
                var fileBase = $"{model.DisplayRing.Replace(":", string.Empty)}-Data";

                if (IsPdf(format))
                {
                    return Results.File(pdf.Generate(model), "application/pdf", $"{fileBase}.pdf");
                }

                var (headers, rows) = BirdExcelLayout.Build(model);
                var xlsx = writer.WriteXlsx(headers, rows, "Data");
                return Results.File(xlsx, XlsxContentType, $"{fileBase}.xlsx");
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimiting.LookupPolicy)
            .WithName("BirdDocument")
            .WithSummary("Download a single bird's data as a PDF or Excel file.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    // Anything else, or nothing, means Excel.
    private static bool IsPdf(string? format) => string.Equals(format, "pdf", StringComparison.OrdinalIgnoreCase);
}
