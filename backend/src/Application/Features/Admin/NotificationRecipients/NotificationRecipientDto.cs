namespace Application.Features.Admin.NotificationRecipients;

public sealed record NotificationRecipientDto(int Id, string Email, bool IsActive, string CreatedDisplay);
