namespace Application.Features.Auth;

using FluentValidation;

public static class AccountRules
{
    public const int MaxNameLength = 100;

    public static IRuleBuilderOptions<T, string> PersonName<T>(this IRuleBuilder<T, string> rule, string requiredMessage) =>
        rule
            .NotEmpty().WithMessage(requiredMessage)
            .MaximumLength(MaxNameLength).WithMessage($"Names must be {MaxNameLength} characters or fewer.");
}
