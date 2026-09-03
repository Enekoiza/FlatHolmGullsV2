namespace Application.Common.Exceptions;

/// <summary>A client-input problem that isn't a FluentValidation failure — a required import
/// column left unmapped, an unreadable workbook, a malformed upload — that would otherwise fall
/// through to the generic 500 branch and hide an actionable message behind "something went
/// wrong".</summary>
public sealed class BadRequestException : Exception
{
    public BadRequestException(string code, string message) : base(message)
    {
        this.Code = code;
    }

    public BadRequestException(string code, string message, Exception innerException) : base(message, innerException)
    {
        this.Code = code;
    }

    public string Code { get; }
}
