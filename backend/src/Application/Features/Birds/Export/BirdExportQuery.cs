namespace Application.Features.Birds.Export;

using MediatR;

/// <summary>Resolved by BirdBto.PublicId — this is a public, anonymous endpoint, so the metal
/// ring can never be the identifier it's reached by, nor appear anywhere in the generated
/// document (see BirdExportQueryHandler/BirdExportModel).</summary>
public sealed record BirdExportQuery(string PublicId) : IRequest<BirdExportModel>;
