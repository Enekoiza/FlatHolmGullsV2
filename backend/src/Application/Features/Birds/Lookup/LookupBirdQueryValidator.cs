namespace Application.Features.Birds.Lookup;

using FluentValidation;

public sealed class LookupBirdQueryValidator : AbstractValidator<LookupBirdQuery>
{
    public LookupBirdQueryValidator()
    {
        RuleFor(x => x)
            .Must(HasExactlyOneIdentifier)
            .WithName("query")
            .WithMessage("Provide exactly one of 'metalRing' or 'colourRingCode'.");

        RuleFor(x => x.MetalRing).MaximumLength(20).When(x => !string.IsNullOrWhiteSpace(x.MetalRing));
        RuleFor(x => x.ColourRingCode).MaximumLength(20).When(x => !string.IsNullOrWhiteSpace(x.ColourRingCode));
    }

    private static bool HasExactlyOneIdentifier(LookupBirdQuery query) =>
        string.IsNullOrWhiteSpace(query.MetalRing) ^ string.IsNullOrWhiteSpace(query.ColourRingCode);
}
