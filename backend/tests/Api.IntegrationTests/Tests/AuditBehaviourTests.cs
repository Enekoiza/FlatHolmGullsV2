namespace Api.IntegrationTests.Tests;

using Application.Abstractions;
using Application.Common.Behaviours;
using Application.Common.Exceptions;
using Application.Features.Admin.Import;
using Shared.Errors;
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

    public static TheoryData<Exception> CausesThatMayQuoteACell => new()
    {
        new FormatException("Unable to parse 'someone@example.test'"),
        new InvalidOperationException("Unable to parse 'someone@example.test'"),
    };

    [Theory]
    [MemberData(nameof(CausesThatMayQuoteACell))]
    public async Task An_invalid_workbook_records_only_the_type_of_a_cause_that_may_quote_a_cell(Exception cause)
    {
        await this.RunFailingImportAsync<BadRequestException>("gulls.xlsx", InvalidWorkbook(cause));

        this.auditLogger.Entries.ShouldHaveSingleItem().Message.ShouldBe(
            $"Import of \"gulls.xlsx\" failed: The Excel file is invalid. (cause: {cause.GetType().Name})");
    }

    [Fact]
    public async Task A_missing_part_keeps_its_technical_cause()
    {
        await this.RunFailingImportAsync<BadRequestException>(
            "gulls.xlsx",
            InvalidWorkbook(new InvalidOperationException("Specified part does not exist in the package.")));

        this.auditLogger.Entries.ShouldHaveSingleItem().Message.ShouldBe(
            "Import of \"gulls.xlsx\" failed: The Excel file is invalid. "
            + "(cause: InvalidOperationException: Specified part does not exist in the package.)");
    }

    [Fact]
    public async Task A_missing_part_message_with_anything_appended_records_only_the_type()
    {
        await this.RunFailingImportAsync<BadRequestException>(
            "gulls.xlsx",
            InvalidWorkbook(new InvalidOperationException(
                "Specified part does not exist in the package. 'someone@example.test'")));

        this.auditLogger.Entries.ShouldHaveSingleItem().Message.ShouldBe(
            "Import of \"gulls.xlsx\" failed: The Excel file is invalid. (cause: InvalidOperationException)");
    }

    [Fact]
    public async Task An_unexpected_sightings_import_failure_warns_that_rows_may_have_been_saved()
    {
        var behaviour = new AuditBehaviour<ImportSpotlogsCommand, ImportSpotlogsResponse>(this.auditLogger);

        await Should.ThrowAsync<InvalidOperationException>(() => behaviour.Handle(
            new ImportSpotlogsCommand("gulls.xlsx", [], new Dictionary<string, string>()),
            _ => Task.FromException<ImportSpotlogsResponse>(
                new InvalidOperationException("Duplicate entry 'someone@example.test'")),
            CancellationToken.None));

        this.auditLogger.Entries.ShouldHaveSingleItem().Message.ShouldBe(
            "Import of \"gulls.xlsx\" failed: unexpected error (InvalidOperationException); "
            + "some rows may already have been saved");
    }

    private static BadRequestException InvalidWorkbook(Exception cause) =>
        new(ErrorCodes.BadRequest, "The Excel file is invalid.", cause);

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
