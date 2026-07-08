namespace Application.Abstractions;

using Application.Features.Birds.Export;

public interface IBirdPdfGenerator
{
    byte[] Generate(BirdExportModel model);
}
