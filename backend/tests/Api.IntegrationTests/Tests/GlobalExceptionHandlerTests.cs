namespace Api.IntegrationTests.Tests;

using Api.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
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

    private sealed class DecliningProblemDetailsService : IProblemDetailsService
    {
        public ValueTask<bool> TryWriteAsync(ProblemDetailsContext context) => ValueTask.FromResult(false);

        public ValueTask WriteAsync(ProblemDetailsContext context) => ValueTask.CompletedTask;
    }
}
