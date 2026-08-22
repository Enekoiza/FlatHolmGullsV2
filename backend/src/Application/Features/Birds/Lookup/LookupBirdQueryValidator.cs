namespace Application.Features.Birds.Lookup;

using FluentValidation;

public sealed class LookupBirdQueryValidator : AbstractValidator<LookupBirdQuery>
{
    public LookupBirdQueryValidator()
    {
        RuleFor(x => x)
            .Must(HasExactlyOneIdentifier)
            .WithName("query")
            .WithMessage("Provide exactly one of 'publicId', 'metalRing' or 'colourRingCode'.");

        RuleFor(x => x.MetalRing).MaximumLength(20).When(x => !string.IsNullOrWhiteSpace(x.MetalRing));
        RuleFor(x => x.ColourRingCode).MaximumLength(20).When(x => !string.IsNullOrWhiteSpace(x.ColourRingCode));
        RuleFor(x => x.PublicId).MaximumLength(16).When(x => !string.IsNullOrWhiteSpace(x.PublicId));
    }

    private static bool HasExactlyOneIdentifier(LookupBirdQuery query)
    {
        var provided = new[] { query.PublicId, query.MetalRing, query.ColourRingCode }
            .Count(v => !string.IsNullOrWhiteSpace(v));
        return provided == 1;
    }
}
