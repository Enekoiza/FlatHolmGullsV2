namespace Application.Features.Subscriptions;

using FluentValidation;

public sealed class UpdateMySubscriptionsCommandValidator : AbstractValidator<UpdateMySubscriptionsCommand>
{
    public UpdateMySubscriptionsCommandValidator()
    {
        RuleFor(x => x.Token).NotEmpty();

        // NotNull first: this is an anonymous endpoint, so a malformed body (e.g. an "updates"
        // key present but explicitly null) is entirely attacker-controlled input. Without this,
        // the Count check right below throws a NullReferenceException instead of a clean 400,
        // and the handler's own request.Updates.Select(...) would do the same.
        RuleFor(x => x.Updates).NotNull().WithMessage("Updates is required.");

        // Defends against an unbounded request body on an anonymous endpoint — no legitimate
        // caller has more than a handful of subscriptions.
        RuleFor(x => x.Updates).Must(u => u.Count <= 500)
            .When(x => x.Updates is not null)
            .WithMessage("Too many subscriptions in a single request.");
    }
}
