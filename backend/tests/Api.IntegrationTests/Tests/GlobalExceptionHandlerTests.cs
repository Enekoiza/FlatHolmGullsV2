namespace Api.IntegrationTests.Tests;

using Api.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

public sealed class GlobalExceptionHandlerTests
{
    [Fact]
    public async Task A_cancellation_from_a_disconnected_client_maps_to_499_without_writing_a_problem_body()
    {
        var handler = new GlobalExceptionHandler(new NeverCalledProblemDetailsService(), NullLogger<GlobalExceptionHandler>.Instance);
        var cts = new CancellationTokenSource();
        var httpContext = new DefaultHttpContext();
        httpContext.Features.Set<IHttpRequestLifetimeFeature>(new FakeLifetimeFeature(cts.Token));
        await cts.CancelAsync();

        // Never calling problemDetailsService.TryWriteAsync (see the fake below) is itself part
        // of the assertion — there's no client left to write a response body to.
        var handled = await handler.TryHandleAsync(httpContext, new OperationCanceledException(), CancellationToken.None);

        handled.ShouldBeTrue();
        httpContext.Response.StatusCode.ShouldBe(499);
    }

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

    private sealed class FakeLifetimeFeature(CancellationToken token) : IHttpRequestLifetimeFeature
    {
        public CancellationToken RequestAborted { get; set; } = token;

        public void Abort()
        {
        }
    }

    private sealed class NeverCalledProblemDetailsService : IProblemDetailsService
    {
        public ValueTask<bool> TryWriteAsync(ProblemDetailsContext context) =>
            throw new InvalidOperationException("Should not be called for an already-disconnected client.");

        public ValueTask WriteAsync(ProblemDetailsContext context) =>
            throw new InvalidOperationException("Should not be called for an already-disconnected client.");
    }

    private sealed class DecliningProblemDetailsService : IProblemDetailsService
    {
        public ValueTask<bool> TryWriteAsync(ProblemDetailsContext context) => ValueTask.FromResult(false);

        public ValueTask WriteAsync(ProblemDetailsContext context) => ValueTask.CompletedTask;
    }
}
