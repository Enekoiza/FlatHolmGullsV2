namespace Application.Features.Auth.SetPassword;

using FluentValidation;

public sealed class SetPasswordCommandValidator : AbstractValidator<SetPasswordCommand>
{
    public SetPasswordCommandValidator()
    {
        RuleFor(x => x.Password).NewPassword();
    }
}
