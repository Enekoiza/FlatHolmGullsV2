namespace Application.Common.Exceptions;

/// <summary>A photo was hidden but its file could not be removed. The deletion is safe to retry:
/// nothing is served while the row is hidden, and a missing file does not throw.</summary>
public sealed class PhotoFileDeletionException(string code, string message, Exception innerException)
    : Exception(message, innerException)
{
    public string Code { get; } = code;
}
