namespace Api.Common;

using Application.Common.Exceptions;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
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
            // ValidationException is the most common exception in the app and it comes overwhelmingly
            // from the anonymous POST /sightings, so attaching the exception object here let any
            // unauthenticated caller pump a full FluentValidation stack trace into Serilog with one
            // malformed form post, burying the 4xx worth reading. The mapped code, message and
            // per-field errors already carry everything a validation failure is worth; the stack
            // trace is still logged for every other 4xx (404s from storage, BadRequestException
            // from the importer).
            Exception? loggedException = exception is ValidationException ? null : exception;
            this.logger.LogWarning(loggedException, "Request failed ({Status} {Code}): {Message}", status, code, exception.Message);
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

        // Always true once we've decided how to map this exception — TryWriteAsync can return
        // false for a request whose Accept header lists no JSON-compatible type (no real client
        // does this, but nothing stops one), and returning that false here would make
        // ExceptionHandlerMiddleware conclude the exception was never handled and rethrow it,
        // turning an already-mapped 400/404 into a raw 500 logged a second time.
        await this.problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails,
            Exception = exception,
        });
        return true;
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

            ConflictException conflict => (
                StatusCodes.Status409Conflict,
                conflict.Code,
                "The request conflicts with the current state.",
                conflict.Message,
                null),

            AccountBannedException banned => (
                StatusCodes.Status403Forbidden,
                ErrorCodes.AccountBanned,
                "Account suspended.",
                banned.Message,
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

            // Malformed multipart bodies or invalid JSON in a form field (e.g. the import column
            // mapping) are client input problems, not server bugs. NotSupportedException is
            // deliberately not included here: the only intentional source (SpreadsheetReader's
            // unsupported-extension case) throws BadRequestException instead, so a genuine
            // NotSupportedException now falls through to the 500 below on purpose — it means a
            // real BCL/EF/SkiaSharp/System.Text.Json bug, not a client mistake.
            InvalidDataException or JsonException => (
                StatusCodes.Status400BadRequest,
                ErrorCodes.MalformedRequest,
                "The request could not be processed.",
                "The uploaded file or form data could not be read. Please check the file and try again.",
                null),

            PhotoFileDeletionException photoFile => (
                StatusCodes.Status500InternalServerError,
                photoFile.Code,
                "The deletion could not be completed.",
                photoFile.Message,
                null),

            _ => (
                StatusCodes.Status500InternalServerError,
                ErrorCodes.Unexpected,
                "An unexpected error occurred.",
                "Something went wrong while processing your request. Please try again later.",
                null),
        };
}
