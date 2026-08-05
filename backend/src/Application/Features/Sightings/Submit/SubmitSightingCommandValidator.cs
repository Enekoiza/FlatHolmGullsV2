namespace Application.Features.Sightings.Submit;

using Application.Abstractions;
using FluentValidation;

public sealed class SubmitSightingCommandValidator : AbstractValidator<SubmitSightingCommand>
{
    public SubmitSightingCommandValidator(PhotoUploadOptions uploadOptions, IDateTimeProvider clock)
    {
        RuleFor(x => x.ColourRingCode)
            .NotEmpty().WithMessage("Please enter the colour ring code.")
            // Both "F:J64" (prefixed) and "J64" (bare) are legitimate stored forms. Three code
            // shapes are accepted: letter+2 digits (J64), 3 digits (654), and digit+2 letters
            // (6JK) — each optionally preceded by a "<scheme letter>:" prefix.
            .Matches("^([A-Za-z]:)?([A-Za-z0-9][0-9]{2}|[0-9][A-Za-z]{2})$")
            .WithMessage("The format of the Colour Ring Code is not correct.");

        RuleFor(x => x.RingColour)
            .NotEmpty().WithMessage("Please enter the ring colour.")
            .MaximumLength(20).WithMessage("The ring colour must be 20 characters or fewer.");

        RuleFor(x => x.Status)
            .IsInEnum().WithMessage("Please select a valid status.");

        RuleFor(x => x.Species)
            .IsInEnum().WithMessage("Please select a valid species.");

        RuleFor(x => x.Date)
            .NotEqual(default(DateOnly)).WithMessage("Please provide the date of the sighting.")
            // Allow one extra day of slack: the client picks "today" in its own local
            // timezone, which can already be tomorrow in UTC for observers east of UTC
            // (this scheme gets sightings from across Europe and North Africa).
            .Must(date => date <= DateOnly.FromDateTime(clock.UtcNow).AddDays(1))
            .WithMessage("The date of the sighting cannot be in the future.");

        RuleFor(x => x.Latitude)
            .InclusiveBetween(-90m, 90m).WithMessage("Latitude must be between -90 and 90 degrees.");

        RuleFor(x => x.Longitude)
            .InclusiveBetween(-180m, 180m).WithMessage("Longitude must be between -180 and 180 degrees.");

        RuleFor(x => x.Notes)
            .MaximumLength(2000).WithMessage("Notes must be 2000 characters or fewer.")
            .When(x => x.Notes is not null);

        RuleFor(x => x.Email)
            .EmailAddress().WithMessage("Please enter a valid email address.")
            .MaximumLength(255).WithMessage("The email must be 255 characters or fewer.")
            .When(x => !string.IsNullOrWhiteSpace(x.Email));

        RuleFor(x => x.ObserverName)
            .MaximumLength(255).WithMessage("The observer name must be 255 characters or fewer.")
            .When(x => x.ObserverName is not null);

        RuleFor(x => x.Photos)
            .NotNull()
            .Must(photos => !uploadOptions.RequireAtLeastOne || (photos is not null && photos.Count > 0))
            .WithMessage("Please attach at least one photo.")
            .Must(photos => photos is null || photos.Count <= uploadOptions.MaxFileCount)
            .WithMessage($"You can attach at most {uploadOptions.MaxFileCount} photos.");

        RuleForEach(x => x.Photos).ChildRules(photo =>
        {
            photo.RuleFor(p => p.ContentType)
                .Must(ct => uploadOptions.AllowedContentTypes.Contains(ct, StringComparer.OrdinalIgnoreCase))
                .WithMessage($"Each photo must be one of: {string.Join(", ", uploadOptions.AllowedContentTypes)}.");

            photo.RuleFor(p => p.Length)
                .GreaterThan(0).WithMessage("Each photo must not be empty.")
                .LessThanOrEqualTo(uploadOptions.MaxFileSizeBytes)
                .WithMessage($"Each photo must be {uploadOptions.MaxFileSizeBytes / (1024 * 1024)} MB or smaller.");

            photo.RuleFor(p => p.Content)
                .Must(IsRecognisedImage)
                .WithMessage("Each file must be a valid image (JPEG, PNG or WebP).");
        });
    }

    private static bool IsRecognisedImage(byte[] content)
    {
        if (content.Length < 12)
        {
            return false;
        }

        // JPEG: FF D8 FF
        if (content[0] == 0xFF && content[1] == 0xD8 && content[2] == 0xFF)
        {
            return true;
        }

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (content[0] == 0x89 && content[1] == 0x50 && content[2] == 0x4E && content[3] == 0x47)
        {
            return true;
        }

        // WebP: "RIFF" .... "WEBP"
        if (content[0] == 0x52 && content[1] == 0x49 && content[2] == 0x46 && content[3] == 0x46
            && content[8] == 0x57 && content[9] == 0x45 && content[10] == 0x42 && content[11] == 0x50)
        {
            return true;
        }

        return false;
    }
}
