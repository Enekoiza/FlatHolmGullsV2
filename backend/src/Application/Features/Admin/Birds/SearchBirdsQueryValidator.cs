namespace Application.Features.Admin.Birds;

using FluentValidation;

public sealed class SearchBirdsQueryValidator : AbstractValidator<SearchBirdsQuery>
{
    public SearchBirdsQueryValidator()
    {
        RuleFor(x => x.Search)
            .NotEmpty().WithMessage("Please enter a ring to search for.")
            .MinimumLength(2).WithMessage("Enter at least 2 characters.")
            .MaximumLength(20).WithMessage("The search must be 20 characters or fewer.");
    }
}
