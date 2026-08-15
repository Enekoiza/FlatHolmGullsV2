namespace Application.Features.News;

using Application.Abstractions;
using FluentValidation;

public sealed class UploadNewsPhotoCommandValidator : AbstractValidator<UploadNewsPhotoCommand>
{
    public UploadNewsPhotoCommandValidator(PhotoUploadOptions uploadOptions)
    {
        // Mirrors SubmitSightingCommandValidator's photo rules — same storage, same risk profile
        // (admin-authored rather than anonymous, but still ends up served to every visitor).
        RuleFor(x => x.ContentType)
            .Must(ct => uploadOptions.AllowedContentTypes.Contains(ct, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"The photo must be one of: {string.Join(", ", uploadOptions.AllowedContentTypes)}.");

        RuleFor(x => x.Content)
            .Must(c => c.Length > 0).WithMessage("The photo must not be empty.")
            .Must(c => c.Length <= uploadOptions.MaxFileSizeBytes)
            .WithMessage($"The photo must be {uploadOptions.MaxFileSizeBytes / (1024 * 1024)} MB or smaller.")
            .Must(IsRecognisedImage)
            .WithMessage("The file must be a valid image (JPEG, PNG or WebP).");
    }

    private static bool IsRecognisedImage(byte[] content)
    {
        if (content.Length < 12)
        {
            return false;
        }

        // JPEG: FF D8 FF
        if (content[0] == 0xFF && content[1] == 0xD8 && content[2] == 0xFF)
        {
            return true;
        }

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (content[0] == 0x89 && content[1] == 0x50 && content[2] == 0x4E && content[3] == 0x47)
        {
            return true;
        }

        // WebP: "RIFF" .... "WEBP"
        if (content[0] == 0x52 && content[1] == 0x49 && content[2] == 0x46 && content[3] == 0x46
            && content[8] == 0x57 && content[9] == 0x45 && content[10] == 0x42 && content[11] == 0x50)
        {
            return true;
        }

        return false;
    }
}
