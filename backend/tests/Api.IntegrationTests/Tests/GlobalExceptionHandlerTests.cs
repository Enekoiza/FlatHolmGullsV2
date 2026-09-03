namespace Api.IntegrationTests.Tests;

using Api.Common;
using Application.Common.Exceptions;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shared.Errors;
using Shouldly;
using Xunit;

public sealed class GlobalExceptionHandlerTests
{
    [Fact]
    public async Task Returns_true_even_when_the_problem_details_writer_declines_to_write()
    {
        // A caller whose Accept header lists no JSON-compatible type makes the real
        // DefaultProblemDetailsWriter.CanWrite return false — TryHandleAsync must still report
        // the exception as handled, or ExceptionHandlerMiddleware rethrows the original
        // exception and turns an already-mapped 404 into a raw 500 logged a second time.
        var handler = new GlobalExceptionHandler(new DecliningProblemDetailsService(), NullLogger<GlobalExceptionHandler>.Instance);
        var httpContext = new DefaultHttpContext();

        var handled = await handler.TryHandleAsync(httpContext, new InvalidOperationException("boom"), CancellationToken.None);

        handled.ShouldBeTrue();
    }

    [Fact]
    public async Task Validation_failures_are_logged_without_a_stack_trace()
    {
        // POST /sightings is anonymous, so this is what stops an unauthenticated caller from
        // amplifying log volume with stack traces.
        var recordingLogger = new RecordingLogger();
        var handler = new GlobalExceptionHandler(new DecliningProblemDetailsService(), recordingLogger);
        var httpContext = new DefaultHttpContext();
        var exception = new ValidationException("invalid", [new ValidationFailure("Field", "Required")]);

        await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);

        recordingLogger.Entries.Count.ShouldBe(1);
        recordingLogger.Entries[0].Level.ShouldBe(LogLevel.Warning);
        recordingLogger.Entries[0].Exception.ShouldBeNull();
    }

    [Fact]
    public async Task Other_client_errors_still_log_the_exception()
    {
        var recordingLogger = new RecordingLogger();
        var handler = new GlobalExceptionHandler(new DecliningProblemDetailsService(), recordingLogger);
        var httpContext = new DefaultHttpContext();
        var exception = new NotFoundException(ErrorCodes.BirdNotFound, "Not found.");

        await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);

        recordingLogger.Entries.Count.ShouldBe(1);
        recordingLogger.Entries[0].Level.ShouldBe(LogLevel.Warning);
        recordingLogger.Entries[0].Exception.ShouldBeSameAs(exception);
    }

    private sealed class DecliningProblemDetailsService : IProblemDetailsService
    {
        public ValueTask<bool> TryWriteAsync(ProblemDetailsContext context) => ValueTask.FromResult(false);

        public ValueTask WriteAsync(ProblemDetailsContext context) => ValueTask.CompletedTask;
    }

    private sealed class RecordingLogger : ILogger<GlobalExceptionHandler>
    {
        public List<(LogLevel Level, Exception? Exception)> Entries { get; } = [];

        public IDisposable BeginScope<TState>(TState state) where TState : notnull => null!;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            this.Entries.Add((logLevel, exception));
    }
}
