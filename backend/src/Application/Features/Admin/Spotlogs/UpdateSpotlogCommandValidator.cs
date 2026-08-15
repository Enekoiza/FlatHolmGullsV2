namespace Application.Features.Admin.Spotlogs;

using Application.Abstractions;
using FluentValidation;

public sealed class UpdateSpotlogCommandValidator : AbstractValidator<UpdateSpotlogCommand>
{
    // Well before any real ringing/sighting could exist, but excludes both a deliberately
    // malformed request and the ConvertZeroDateTime sentinel (DateTime.MinValue) that a
    // legacy MySQL "0000-00-00" round-trips to — saving that value here would corrupt the
    // reconciler's/SubmitSighting's "most recent by Ts" ordering for this ring going forward.
    private static readonly DateTime MinimumValidDate = new(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public UpdateSpotlogCommandValidator(IDateTimeProvider clock)
    {
        // Mirrors the varchar column widths in SpotlogConfiguration. PlaceName/Notes are `text`
        // columns with no fixed width, so they aren't length-checked here.
        RuleFor(x => x.Email).MaximumLength(255).WithMessage("Email must be 255 characters or fewer.");
        RuleFor(x => x.GridRef).MaximumLength(20).WithMessage("Grid reference must be 20 characters or fewer.");
        RuleFor(x => x.Age).MaximumLength(50).WithMessage("Age must be 50 characters or fewer.");

        RuleFor(x => x.Latitude).InclusiveBetween(-90m, 90m).WithMessage("Latitude must be between -90 and 90 degrees.");
        RuleFor(x => x.Longitude).InclusiveBetween(-180m, 180m).WithMessage("Longitude must be between -180 and 180 degrees.");

        RuleFor(x => x.Ts)
            .Must(date => date <= clock.UtcNow.AddDays(1))
            .WithMessage("The sighting date cannot be in the future.")
            .Must(date => date >= MinimumValidDate)
            .WithMessage("The sighting date is not valid.");

        RuleFor(x => x.SubmissionTs)
            .Must(date => date!.Value <= clock.UtcNow.AddDays(1))
            .WithMessage("The submission date cannot be in the future.")
            .Must(date => date!.Value >= MinimumValidDate)
            .WithMessage("The submission date is not valid.")
            .When(x => x.SubmissionTs is not null);
    }
}
