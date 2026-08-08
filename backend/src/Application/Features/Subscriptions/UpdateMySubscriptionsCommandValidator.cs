namespace Application.Features.Subscriptions;

using FluentValidation;

public sealed class UpdateMySubscriptionsCommandValidator : AbstractValidator<UpdateMySubscriptionsCommand>
{
    public UpdateMySubscriptionsCommandValidator()
    {
        RuleFor(x => x.Token).NotEmpty();

        // Defends against an unbounded request body on an anonymous endpoint — no legitimate
        // caller has more than a handful of subscriptions.
        RuleFor(x => x.Updates).Must(u => u.Count <= 500)
            .WithMessage("Too many subscriptions in a single request.");
    }
}
