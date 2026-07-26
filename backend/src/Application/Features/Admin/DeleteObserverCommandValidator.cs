namespace Application.Features.Admin;

using FluentValidation;

public sealed class DeleteObserverCommandValidator : AbstractValidator<DeleteObserverCommand>
{
    public DeleteObserverCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty();
    }
}
