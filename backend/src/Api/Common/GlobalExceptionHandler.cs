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
        // Minimal APIs bind a handler's CancellationToken parameter to HttpContext.RequestAborted,
        // so this fires on routine client behaviour — a mobile observer navigating away mid-upload,
        // an admin cancelling a large export — not a server bug. Handled separately from Map/the
        // generic 500 below so it's never logged as an error, and so no attempt is made to write a
        // problem-details body to a connection the client has already closed.
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            this.logger.LogInformation("Client disconnected before the response completed: {Path}", httpContext.Request.Path);
            httpContext.Response.StatusCode = 499;
            return true;
        }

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
