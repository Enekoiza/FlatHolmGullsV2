namespace Application.Features.Auth;

using FluentValidation;

public static class AccountRules
{
    public const int MaxNameLength = 100;

    public static IRuleBuilderOptions<T, string> PersonName<T>(this IRuleBuilder<T, string> rule, string requiredMessage) =>
        rule
            .NotEmpty().WithMessage(requiredMessage)
            .MaximumLength(MaxNameLength).WithMessage($"Names must be {MaxNameLength} characters or fewer.");

    public const int MinPasswordLength = 12;

    public static IRuleBuilderOptions<T, string> NewPassword<T>(this IRuleBuilder<T, string> rule) =>
        rule
            .MinimumLength(MinPasswordLength).WithMessage($"The password must be at least {MinPasswordLength} characters.")
            .MaximumLength(256).WithMessage("The password must be 256 characters or fewer.");
}
