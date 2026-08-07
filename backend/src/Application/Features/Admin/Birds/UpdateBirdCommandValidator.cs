namespace Application.Features.Admin.Birds;

using Application.Abstractions;
using FluentValidation;

public sealed class UpdateBirdCommandValidator : AbstractValidator<UpdateBirdCommand>
{
    public UpdateBirdCommandValidator(IDateTimeProvider clock)
    {
        RuleFor(x => x.MetalRing).NotEmpty();

        // Mirrors the varchar column widths in BirdBtoConfiguration.
        RuleFor(x => x.Sex).MaximumLength(20).WithMessage("Sex must be 20 characters or fewer.");
        RuleFor(x => x.Specie).MaximumLength(50).WithMessage("Species must be 50 characters or fewer.");
        RuleFor(x => x.Age).MaximumLength(50).WithMessage("Age must be 50 characters or fewer.");
        RuleFor(x => x.ColourRingPosition).MaximumLength(20).WithMessage("Ring position must be 20 characters or fewer.");
        RuleFor(x => x.ColourRingColour).MaximumLength(20).WithMessage("Ring colour must be 20 characters or fewer.");
        RuleFor(x => x.GridRef).MaximumLength(20).WithMessage("Grid reference must be 20 characters or fewer.");
        RuleFor(x => x.PlaceName).MaximumLength(255).WithMessage("Place name must be 255 characters or fewer.");

        RuleFor(x => x.Latitude)
            .InclusiveBetween(-90m, 90m).WithMessage("Latitude must be between -90 and 90 degrees.")
            .When(x => x.Latitude is not null);

        RuleFor(x => x.Longitude)
            .InclusiveBetween(-180m, 180m).WithMessage("Longitude must be between -180 and 180 degrees.")
            .When(x => x.Longitude is not null);

        RuleFor(x => x.RingedDateUtc)
            .Must(date => date!.Value <= clock.UtcNow.AddDays(1))
            .WithMessage("The ringing date cannot be in the future.")
            .When(x => x.RingedDateUtc is not null);
    }
}
