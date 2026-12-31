namespace Application.Features.Sightings.SubmitBatch;

using Application.Abstractions;
using Application.Common.Exceptions;
using Application.Features.Sightings.Submit;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.Extensions.Logging;
using Shared.Errors;

public sealed class SubmitSightingBatchCommandHandler
    : IRequestHandler<SubmitSightingBatchCommand, SubmitSightingBatchResponse>
{
    private const string UnexpectedMessage =
        "This gull could not be saved because of a server problem. Please try again.";

    private readonly SightingRecorder recorder;
    private readonly IValidator<SubmitSightingCommand> sightingValidator;
    private readonly IReverseGeocoder geocoder;
    private readonly IApplicationDbContext dbContext;
    private readonly ILogger<SubmitSightingBatchCommandHandler> logger;

    public SubmitSightingBatchCommandHandler(
        SightingRecorder recorder,
        IValidator<SubmitSightingCommand> sightingValidator,
        IReverseGeocoder geocoder,
        IApplicationDbContext dbContext,
        ILogger<SubmitSightingBatchCommandHandler> logger)
    {
        this.recorder = recorder;
        this.sightingValidator = sightingValidator;
        this.geocoder = geocoder;
        this.dbContext = dbContext;
        this.logger = logger;
    }

    public async Task<SubmitSightingBatchResponse> Handle(
        SubmitSightingBatchCommand request, CancellationToken cancellationToken)
    {
        // Every gull shares the location, so it is looked up once, and only if a gull gets far
        // enough to need it.
        var placeName = new Lazy<Task<string?>>(
            () => this.geocoder.GetPlaceNameAsync(request.Latitude, request.Longitude, cancellationToken));

        var results = new List<BatchSightingResult>(request.Birds.Count);

        var savedForAdmins = new List<SavedSighting>();

        try
        {
            // One at a time: the gulls share this request's DbContext.
            for (var index = 0; index < request.Birds.Count; index++)
            {
                try
                {
                    results.Add(await this.RecordBirdAsync(index, request, placeName, savedForAdmins, cancellationToken));
                }
                finally
                {
                    // Nothing tracked for one gull, saved or abandoned halfway, may leak into the
                    // next one or into the audit entry written after this handler.
                    this.dbContext.ChangeTracker.Clear();
                }
            }
        }
        finally
        {
            await this.NotifyAdminsAsync(request, savedForAdmins);
        }

        return new(results);
    }

    // The gulls are already committed: a client hanging up must not stop them being reported, and
    // a failed email must never turn saved gulls into a failed response.
    private async Task NotifyAdminsAsync(SubmitSightingBatchCommand request, IReadOnlyList<SavedSighting> saved)
    {
        try
        {
            await this.recorder.NotifyAdminRecipientsOfBatchAsync(
                saved, request.ObserverName, request.Email, CancellationToken.None);
        }
        catch (Exception exception)
        {
            this.logger.LogError(exception, "Failed to queue the admin summary for {Count} sightings of a batch.", saved.Count);
        }
    }

    private async Task<BatchSightingResult> RecordBirdAsync(
        int index,
        SubmitSightingBatchCommand batch,
        Lazy<Task<string?>> placeName,
        ICollection<SavedSighting> savedForAdmins,
        CancellationToken cancellationToken)
    {
        var bird = batch.Birds[index];
        var command = new SubmitSightingCommand(
            bird.ColourRingCode,
            bird.RingColour,
            bird.Status,
            bird.Species,
            batch.Date,
            batch.Latitude,
            batch.Longitude,
            batch.ObserverName,
            batch.Email,
            bird.Notes,
            batch.NotifyOnFutureSightings,
            bird.Photos,
            bird.SubmissionId,
            batch.UserId);

        try
        {
            var validation = await this.sightingValidator.ValidateAsync(command, cancellationToken);
            List<ValidationFailure> failures = [.. bird.Failures, .. validation.Errors];
            if (failures.Count > 0)
            {
                return Invalid(index, failures);
            }

            var saved = await this.recorder.RecordAsync(command, _ => placeName.Value, savedForAdmins, cancellationToken);
            return new(index, Saved: true, saved.SpotId, saved.PublicId);
        }
        catch (SightingRuleException rule)
        {
            return new(index, Saved: false, Code: rule.Code, Message: rule.Message);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // The gulls already saved stay saved, so the caller must still get their results.
            this.logger.LogError(exception, "Failed to record gull {Index} of a batch.", index);
            return new(index, Saved: false, Code: ErrorCodes.Unexpected, Message: UnexpectedMessage);
        }
    }

    private static BatchSightingResult Invalid(int index, IReadOnlyList<ValidationFailure> failures) =>
        new(
            index,
            Saved: false,
            Code: ErrorCodes.ValidationFailed,
            Message: failures[0].ErrorMessage,
            Errors: failures
                .GroupBy(f => f.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(f => f.ErrorMessage).ToArray()));
}
