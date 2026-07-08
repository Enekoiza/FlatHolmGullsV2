namespace Api.Common;

using Application.Common.Exceptions;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Shared.Errors;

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

            InvalidCredentialsException invalid => (
                StatusCodes.Status401Unauthorized,
                ErrorCodes.InvalidCredentials,
                "Authentication failed.",
                invalid.Message,
                null),

            _ => (
                StatusCodes.Status500InternalServerError,
                ErrorCodes.Unexpected,
                "An unexpected error occurred.",
                "Something went wrong while processing your request. Please try again later.",
                null),
        };
}
