namespace Api.Common;

using Application.Common.Exceptions;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;
using System.Text.Json;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly IProblemDetailsService problemDetailsService;
    private readonly ILogger<GlobalExceptionHandler> logger;

    public GlobalExceptionHandler(IProblemDetailsService problemDetailsService, ILogger<GlobalExceptionHandler> logger)
    {
        this.problemDetailsService = problemDetailsService;
        this.logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, code, title, detail, errors) = Map(exception);

        if (status >= StatusCodes.Status500InternalServerError)
        {
            this.logger.LogError(exception, "Unhandled exception: {Message}", exception.Message);
        }
        else
        {
            this.logger.LogWarning("Request failed ({Status} {Code}): {Message}", status, code, exception.Message);
        }

        httpContext.Response.StatusCode = status;

        ProblemDetails problemDetails = new()
        {
            Status = status,
            Title = title,
            Detail = detail,
            Type = $"https://httpstatuses.io/{status}",
            Instance = httpContext.Request.Path,
        };
        problemDetails.Extensions["code"] = code;
        if (errors is not null)
        {
            problemDetails.Extensions["errors"] = errors;
        }

        return await this.problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails,
            Exception = exception,
        });
    }

    private static (int Status, string Code, string Title, string Detail, IDictionary<string, string[]>? Errors) Map(Exception exception) =>
        exception switch
        {
            ValidationException validation => (
                StatusCodes.Status400BadRequest,
                ErrorCodes.ValidationFailed,
                "One or more validation errors occurred.",
                "Please correct the highlighted fields and try again.",
                validation.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray())),

            SightingRuleException sighting => (
                StatusCodes.Status422UnprocessableEntity,
                sighting.Code,
                "The sighting could not be recorded.",
                sighting.Message,
                null),

            NotFoundException notFound => (
                StatusCodes.Status404NotFound,
                notFound.Code,
                "Not found.",
                notFound.Message,
                null),

            BadRequestException badRequestEx => (
                StatusCodes.Status400BadRequest,
                badRequestEx.Code,
                "The request could not be processed.",
                badRequestEx.Message,
                null),

            // A row failed a database constraint (e.g. an over-length value that slipped past
            // application-level validation) after passing every earlier check. Without this
            // case a single bad row in a large import aborts the whole batch with a bare 500 and
            // no indication of which row or why.
            DbUpdateException => (
                StatusCodes.Status400BadRequest,
                ErrorCodes.ImportFailed,
                "The request could not be processed.",
                "One of the rows contains a value that is too long or otherwise invalid for its column. No rows were saved.",
                null),

            InvalidCredentialsException invalid => (
                StatusCodes.Status401Unauthorized,
                ErrorCodes.InvalidCredentials,
                "Authentication failed.",
                invalid.Message,
                null),

            // Kestrel throws this (with its own StatusCode, usually 413) when a request body
            // exceeds MaxRequestBodySize, or for other malformed-request conditions it detects
            // before routing. Without this case it falls through to the generic 500 below,
            // which hides "your upload is too big" behind "something went wrong".
            BadHttpRequestException badRequest => (
                badRequest.StatusCode,
                badRequest.StatusCode == StatusCodes.Status413PayloadTooLarge
                    ? ErrorCodes.RequestTooLarge
                    : ErrorCodes.MalformedRequest,
                badRequest.StatusCode == StatusCodes.Status413PayloadTooLarge
                    ? "The request is too large."
                    : "The request could not be processed.",
                badRequest.Message,
                null),

            // Malformed multipart bodies, unreadable/corrupt uploaded spreadsheets, or invalid
            // JSON in a form field (e.g. the import column mapping) are all client input
            // problems, not server bugs.
            InvalidDataException or JsonException or NotSupportedException => (
                StatusCodes.Status400BadRequest,
                ErrorCodes.MalformedRequest,
                "The request could not be processed.",
                "The uploaded file or form data could not be read. Please check the file and try again.",
                null),

            _ => (
                StatusCodes.Status500InternalServerError,
                ErrorCodes.Unexpected,
                "An unexpected error occurred.",
                "Something went wrong while processing your request. Please try again later.",
                null),
        };
}
