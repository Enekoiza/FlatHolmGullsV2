namespace Application.Features.Sightings.SubmitBatch;

using Application.Abstractions;
using FluentValidation;

/// <summary>
/// Rules whose failure rejects the whole batch. Each gull's own details are validated one by one
/// by the handler.
/// </summary>
public sealed class SubmitSightingBatchCommandValidator : AbstractValidator<SubmitSightingBatchCommand>
{
    public SubmitSightingBatchCommandValidator(IDateTimeProvider clock)
    {
        RuleFor(x => x.Date).SightingDate(clock);

        RuleFor(x => x.Latitude).Latitude();

        RuleFor(x => x.Longitude).Longitude();

        RuleFor(x => x.Email)
            .ObserverEmail()
            .When(x => !string.IsNullOrWhiteSpace(x.Email));

        RuleFor(x => x.ObserverName)
            .ObserverName()
            .When(x => x.ObserverName is not null);

        RuleFor(x => x.Birds)
            .NotEmpty().WithMessage("Add at least one gull.")
            .Must(birds => birds.Count <= SubmitSightingBatchCommand.MaxBirds)
            .WithMessage($"You can submit at most {SubmitSightingBatchCommand.MaxBirds} gulls at a time.")
            .Must(HaveDistinctSubmissionIds)
            .WithMessage("Each gull must have its own submission id.");
    }

    private static bool HaveDistinctSubmissionIds(IReadOnlyList<BatchBird> birds)
    {
        var ids = birds.Where(b => b.SubmissionId is not null).Select(b => b.SubmissionId).ToList();
        return ids.Distinct().Count() == ids.Count;
    }
}
