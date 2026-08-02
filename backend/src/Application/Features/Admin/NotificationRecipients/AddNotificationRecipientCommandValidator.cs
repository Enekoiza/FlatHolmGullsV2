namespace Application.Features.Admin.NotificationRecipients;

using FluentValidation;

public sealed class AddNotificationRecipientCommandValidator : AbstractValidator<AddNotificationRecipientCommand>
{
    public AddNotificationRecipientCommandValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Please enter an email address.")
            .EmailAddress().WithMessage("Please enter a valid email address.")
            .MaximumLength(255).WithMessage("The email must be 255 characters or fewer.");
    }
}
