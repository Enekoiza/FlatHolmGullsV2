namespace Application.Features.Birds.Export;

using MediatR;

public sealed record BirdExportQuery(string MetalRing) : IRequest<BirdExportModel>;
