namespace Api.IntegrationTests.Tests;

using Application.Abstractions;
using Application.Common.Behaviours;
using Application.Features.Admin.Import;
using Shouldly;
using Xunit;

public sealed class AuditBehaviourTests
{
    private readonly RecordingAuditLogger auditLogger = new();

    [Fact]
    public async Task An_unexpected_import_failure_records_only_the_exception_type()
    {
        await this.RunFailingImportAsync<InvalidOperationException>(
            "gulls.xlsx", new InvalidOperationException("Duplicate entry 'someone@example.test'"));

        this.auditLogger.Entries.ShouldHaveSingleItem().Message.ShouldBe(
            "Import of \"gulls.xlsx\" failed: unexpected error (InvalidOperationException)");
    }

    [Fact]
    public async Task A_cancelled_import_is_not_recorded_as_a_failure()
    {
        await this.RunFailingImportAsync<OperationCanceledException>("gulls.xlsx", new OperationCanceledException());

        this.auditLogger.Entries.ShouldBeEmpty();
    }

    [Fact]
    public async Task The_file_name_is_trimmed_to_a_single_short_line()
    {
        var fileName = "C:\\Users\\someone\\gulls\r\n" + new string('a', 300) + ".xlsx";

        await this.RunFailingImportAsync<InvalidOperationException>(fileName, new InvalidOperationException());

        var message = this.auditLogger.Entries.ShouldHaveSingleItem().Message;
        message.ShouldStartWith("Import of \"gulls  aaa");
        message.ShouldNotContain("someone");
        message.ShouldNotContain("\n");
        message.Length.ShouldBeLessThan(200);
    }

    private async Task RunFailingImportAsync<TException>(string fileName, TException failure)
        where TException : Exception
    {
        var behaviour = new AuditBehaviour<ImportPreviewCommand, ImportPreviewResponse>(this.auditLogger);

        await Should.ThrowAsync<TException>(() => behaviour.Handle(
            new ImportPreviewCommand(fileName, []),
            _ => Task.FromException<ImportPreviewResponse>(failure),
            CancellationToken.None));
    }

    private sealed class RecordingAuditLogger : IAuditLogger
    {
        public List<AuditEntry> Entries { get; } = [];

        public Task WriteAsync(AuditEntry entry, CancellationToken cancellationToken)
        {
            this.Entries.Add(entry);
            return Task.CompletedTask;
        }
    }
}
