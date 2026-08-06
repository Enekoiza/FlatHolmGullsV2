namespace Application.Features.Admin.Spotlogs;

using Application.Abstractions;
using FluentValidation;

public sealed class UpdateSpotlogCommandValidator : AbstractValidator<UpdateSpotlogCommand>
{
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
            .WithMessage("The sighting date cannot be in the future.");

        RuleFor(x => x.SubmissionTs)
            .Must(date => date!.Value <= clock.UtcNow.AddDays(1))
            .WithMessage("The submission date cannot be in the future.")
            .When(x => x.SubmissionTs is not null);
    }
}
