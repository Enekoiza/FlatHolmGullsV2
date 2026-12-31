namespace Application.Features.Auth.Register;

using Application.Features.Auth;
using Application.Features.Sightings;
using FluentValidation;

public sealed class RegisterCommandValidator : AbstractValidator<RegisterCommand>
{
    public RegisterCommandValidator()
    {
        RuleFor(x => x.FirstName).PersonName("Please enter your first name.");
        RuleFor(x => x.Surname).PersonName("Please enter your surname.");
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Please enter your email address.")
            .ObserverEmail();
    }
}
