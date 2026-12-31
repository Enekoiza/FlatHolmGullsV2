namespace Application.Features.Auth.ForgotPassword;

using Application.Features.Sightings;
using FluentValidation;

public sealed class ForgotPasswordCommandValidator : AbstractValidator<ForgotPasswordCommand>
{
    public ForgotPasswordCommandValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Please enter your email address.")
            .ObserverEmail();
    }
}
