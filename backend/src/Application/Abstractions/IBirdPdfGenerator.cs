namespace Application.Abstractions;

using Application.Features.Birds.Export;

public interface IBirdPdfGenerator
{
    byte[] Generate(BirdExportModel model);

    /// <summary>One document for several birds: a cover listing them, then each from a new page.</summary>
    byte[] Generate(IReadOnlyList<BirdExportModel> models);
}
