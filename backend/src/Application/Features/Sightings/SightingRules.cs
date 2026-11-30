namespace Application.Features.Sightings;

using Application.Abstractions;
using FluentValidation;

/// <summary>Rules for the details a single sighting and a batch have in common.</summary>
internal static class SightingRules
{
    public static void SightingDate<T>(this IRuleBuilder<T, DateOnly> rule, IDateTimeProvider clock) =>
        rule
            .NotEqual(default(DateOnly)).WithMessage("Please provide the date of the sighting.")
            // Allow one extra day of slack: the client picks "today" in its own local
            // timezone, which can already be tomorrow in UTC for observers east of UTC
            // (this scheme gets sightings from across Europe and North Africa).
            .Must(date => date <= DateOnly.FromDateTime(clock.UtcNow).AddDays(1))
            .WithMessage("The date of the sighting cannot be in the future.");

    public static void Latitude<T>(this IRuleBuilder<T, decimal> rule) =>
        rule.InclusiveBetween(-90m, 90m).WithMessage("Latitude must be between -90 and 90 degrees.");

    public static void Longitude<T>(this IRuleBuilder<T, decimal> rule) =>
        rule.InclusiveBetween(-180m, 180m).WithMessage("Longitude must be between -180 and 180 degrees.");

    public static IRuleBuilderOptions<T, string?> ObserverEmail<T>(this IRuleBuilder<T, string?> rule) =>
        rule
            .EmailAddress().WithMessage("Please enter a valid email address.")
            .MaximumLength(255).WithMessage("The email must be 255 characters or fewer.");

    public static IRuleBuilderOptions<T, string?> ObserverName<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(255).WithMessage("The observer name must be 255 characters or fewer.");
}
