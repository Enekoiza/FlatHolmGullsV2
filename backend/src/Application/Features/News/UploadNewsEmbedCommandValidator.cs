namespace Application.Features.News;

using System.Text;
using FluentValidation;

public sealed class UploadNewsEmbedCommandValidator : AbstractValidator<UploadNewsEmbedCommand>
{
    public const long MaxSizeBytes = 2 * 1024 * 1024;

    public UploadNewsEmbedCommandValidator()
    {
        RuleFor(x => x.Content)
            .Must(c => c.Length > 0).WithMessage("The file must not be empty.")
            .Must(c => c.Length <= MaxSizeBytes)
            .WithMessage($"The file must be {MaxSizeBytes / (1024 * 1024)} MB or smaller.")
            .Must(LooksLikeHtml)
            .WithMessage("The file must be an HTML document.");
    }

    private static bool LooksLikeHtml(byte[] content)
    {
        // Sniffs the first non-whitespace text rather than trusting the client-supplied
        // Content-Type — the same reasoning as the image magic-byte check in
        // UploadNewsPhotoCommandValidator, just for markup instead of binary signatures.
        var sample = Encoding.UTF8.GetString(content, 0, Math.Min(content.Length, 512)).TrimStart();
        sample = sample.TrimStart('﻿').TrimStart();
        return sample.StartsWith("<!doctype html", StringComparison.OrdinalIgnoreCase)
            || sample.StartsWith("<html", StringComparison.OrdinalIgnoreCase);
    }
}
