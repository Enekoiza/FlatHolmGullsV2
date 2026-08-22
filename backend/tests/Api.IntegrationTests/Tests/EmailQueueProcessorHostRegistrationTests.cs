namespace Api.IntegrationTests.Tests;

using Api.IntegrationTests.Harness;
using Infrastructure.Email;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;
using Xunit;

public sealed class EmailQueueProcessorHostRegistrationTests : IntegrationTestBase
{
    public EmailQueueProcessorHostRegistrationTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public void The_shared_test_host_never_runs_the_real_email_queue_processor()
    {
        // Nothing in the suite writes to the real EmailQueue (tests replace IEmailQueue with a
        // fake), so it does no work in the shared host — it only sat on the critical path of
        // every test run's teardown. FlatHolmGullsWebAppFactory removes it explicitly; this pins
        // that removal so it can't silently come back (e.g. via a future DI registration change)
        // and reopen the teardown risk. Its own shutdown behaviour stays covered directly by
        // EmailQueueProcessorTests, which construct and stop it in isolation.
        var hostedServices = this.Factory.Services.GetServices<IHostedService>();

        hostedServices.ShouldNotContain(service => service is EmailQueueProcessor);
    }
}
