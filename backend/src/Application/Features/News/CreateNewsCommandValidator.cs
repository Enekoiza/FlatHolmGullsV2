namespace Application.Features.News;

using FluentValidation;

public sealed class CreateNewsCommandValidator : AbstractValidator<CreateNewsCommand>
{
    public CreateNewsCommandValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Please enter a title.")
            .MaximumLength(200).WithMessage("The title must be 200 characters or fewer.");

        RuleFor(x => x.Body)
            .NotEmpty().WithMessage("Please enter the news body.")
            .MaximumLength(NewsBodyLimits.MaxBodyLength)
            .WithMessage($"The body must be {NewsBodyLimits.MaxBodyLength:N0} characters or fewer.");
    }
}
