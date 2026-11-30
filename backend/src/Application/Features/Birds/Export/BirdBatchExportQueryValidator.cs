namespace Application.Features.Birds.Export;

using FluentValidation;

public sealed class BirdBatchExportQueryValidator : AbstractValidator<BirdBatchExportQuery>
{
    public BirdBatchExportQueryValidator()
    {
        this.RuleFor(q => q.PublicIds)
            .NotEmpty()
            .WithMessage("Choose at least one gull to download.")
            .Must(ids => ids.Count <= BirdBatchExportQuery.MaxBirds)
            .WithMessage($"You can download at most {BirdBatchExportQuery.MaxBirds} gulls at a time.");
    }
}
