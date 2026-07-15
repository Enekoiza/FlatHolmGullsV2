namespace Application.Features.Sightings.Submit;

using Application.Abstractions;
using Application.Common.Exceptions;
using Domain.Entities;
using Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;

public sealed class SubmitSightingCommandHandler
    : IRequestHandler<SubmitSightingCommand, SubmitSightingResponse>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IPhotoStorage photoStorage;
    private readonly IDateTimeProvider clock;
    private readonly IReverseGeocoder geocoder;
    private readonly IEmailQueue emailQueue;

    public SubmitSightingCommandHandler(
        IApplicationDbContext dbContext,
        IPhotoStorage photoStorage,
        IDateTimeProvider clock,
        IReverseGeocoder geocoder,
        IEmailQueue emailQueue)
    {
        this.dbContext = dbContext;
        this.photoStorage = photoStorage;
        this.clock = clock;
        this.geocoder = geocoder;
        this.emailQueue = emailQueue;
    }

    public async Task<SubmitSightingResponse> Handle(SubmitSightingCommand request, CancellationToken cancellationToken)
    {
        var bird = await this.ResolveBirdAsync(request.ColourRingCode, request.RingColour, cancellationToken);
        var metalRing = bird.MetalRing;

        VerifySpecies(bird, request.Species);

        var isAlive = request.Status == SightingStatus.Alive;
        await this.VerifyNotAlreadyDeadAsync(bird, isAlive, cancellationToken);

        var wasAlive = bird.Alive;
        bird.Alive = isAlive;

        var sightingUtc = DateTime.SpecifyKind(request.Date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);

        var placeName = await this.geocoder.GetPlaceNameAsync(request.Latitude, request.Longitude, cancellationToken);

        var spotlog = new Spotlog
        {
            Ts = sightingUtc,
            SubmissionTs = this.clock.UtcNow,
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            IsAlive = isAlive,
            MetalRing = metalRing,
            PlaceName = placeName,
            Email = request.Email,
            Notes = request.Notes,
        };

        this.dbContext.Spotlogs.Add(spotlog);

        await this.PairEmailWithNameAsync(request.Email, request.ObserverName, cancellationToken);
        await this.SubscribeToRingAsync(metalRing, request.Email, cancellationToken);

        await this.dbContext.SaveChangesAsync(cancellationToken);

        // Only the alive -> dead transition is newsworthy; re-reporting a known
        // dead gull is not. SpotId is only known once the spotlog is saved.
        if (wasAlive && !isAlive)
        {
            this.dbContext.Notifications.Add(new Notification
            {
                Type = NotificationType.BirdReportedDead,
                MetalRing = metalRing,
                Ring = DisplayRing(bird),
                SpotId = spotlog.SpotId,
                CreatedTs = this.clock.UtcNow,
            });

            await this.dbContext.SaveChangesAsync(cancellationToken);
        }

        await this.NotifySubscribersAsync(bird, request.Email, cancellationToken);

        var photoNames = new List<string>(request.Photos.Count);
        foreach (var upload in request.Photos)
        {
            var storedName = await this.photoStorage.SaveAsync(
                new PhotoContent(upload.FileName, upload.ContentType, upload.Content),
                cancellationToken);

            this.dbContext.Photos.Add(new Photo
            {
                PhotoName = storedName,
                MetalRing = metalRing,
                SpotId = spotlog.SpotId,
            });

            photoNames.Add(storedName);
        }

        if (photoNames.Count > 0)
        {
            await this.dbContext.SaveChangesAsync(cancellationToken);
        }

        return new(spotlog.SpotId, metalRing, photoNames);
    }

    private async Task SubscribeToRingAsync(string metalRing, string? email, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return;
        }

        var alreadySubscribed = await this.dbContext.RingSubscribers
            .AnyAsync(r => r.MetalRing == metalRing && r.Email == email, cancellationToken);

        if (alreadySubscribed)
        {
            return;
        }

        this.dbContext.RingSubscribers.Add(new RingSubscriber
        {
            MetalRing = metalRing,
            Email = email,
            IsActive = true,
            CreatedTs = this.clock.UtcNow,
        });
    }

    private async Task NotifySubscribersAsync(BirdBto bird, string? submitterEmail, CancellationToken cancellationToken)
    {
        var recipients = await this.dbContext.RingSubscribers.AsNoTracking()
            .Where(r => r.MetalRing == bird.MetalRing && r.IsActive)
            .Select(r => r.Email)
            .ToListAsync(cancellationToken);

        var ring = DisplayRing(bird);

        var subject = $"New sighting logged for gull {ring}";
        var html =
            $"<p>Hello,</p><p>A new sighting has just been reported for the gull <strong>{ring}</strong> " +
            "that you asked to follow on the Flat Holm Gulls scheme.</p>" +
            "<p>Thank you for contributing to our seabird ringing project.</p>" +
            "<p>— Flat Holm Gulls</p>";

        foreach (var email in recipients)
        {
            if (string.Equals(email, submitterEmail, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            await this.emailQueue.EnqueueAsync(new EmailMessage(email, subject, html), cancellationToken);
        }
    }

    private async Task PairEmailWithNameAsync(string? email, string? name, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var alreadyPaired = await this.dbContext.EmailContacts
            .AnyAsync(e => e.Address == email, cancellationToken);

        if (alreadyPaired)
        {
            return;
        }

        this.dbContext.EmailContacts.Add(new EmailContact
        {
            Address = email,
            Name = name,
        });
    }

    /// <summary>
    /// Death is final: once a gull is recorded as dead it cannot be reported alive again.
    /// A reused colour ring resolves to a newer <see cref="BirdBto"/> row, so this only
    /// blocks resurrecting the same bird. The attempt is worth telling the admin about,
    /// so it is saved before the request is rejected — at this point the change tracker
    /// holds only the untouched bird, so this persists the notification and nothing else.
    /// </summary>
    private async Task VerifyNotAlreadyDeadAsync(BirdBto bird, bool isAlive, CancellationToken cancellationToken)
    {
        if (!isAlive || bird.Alive)
        {
            return;
        }

        this.dbContext.Notifications.Add(new Notification
        {
            Type = NotificationType.DeadBirdReportedAlive,
            MetalRing = bird.MetalRing,
            Ring = DisplayRing(bird),
            CreatedTs = this.clock.UtcNow,
        });

        await this.dbContext.SaveChangesAsync(cancellationToken);

        throw new SightingRuleException(
            ErrorCodes.BirdMarkedDead,
            "This gull was marked as dead and cannot be reported as alive.");
    }

    /// <summary>The colour ring if the bird has one, otherwise the metal ring.</summary>
    private static string DisplayRing(BirdBto bird)
    {
        var ring = string.Join(" ", new[] { bird.ColourRingColour, bird.ColourRingCode }
            .Where(part => !string.IsNullOrWhiteSpace(part)));

        return string.IsNullOrWhiteSpace(ring) ? bird.MetalRing : ring;
    }

    private static void VerifySpecies(BirdBto bird, GullSpecies selected)
    {
        if (string.IsNullOrWhiteSpace(bird.Specie))
        {
            return;
        }

        if (Normalize(bird.Specie) == Normalize(selected.ToString()))
        {
            return;
        }

        throw new SightingRuleException(ErrorCodes.SpeciesMismatch, "The specie is not correct");
    }

    private static string Normalize(string value) =>
        new(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private async Task<BirdBto> ResolveBirdAsync(string colourRingCode, string ringColour, CancellationToken cancellationToken)
    {
        var bird = await this.dbContext.Birds
            .Where(b => b.ColourRingCode == colourRingCode && b.ColourRingColour == ringColour)
            .OrderByDescending(b => b.Ts)
            .FirstOrDefaultAsync(cancellationToken);

        if (bird is null)
        {
            throw new SightingRuleException(
                ErrorCodes.ColourRingNotFound,
                "The colour ring code does not exist.");
        }

        return bird;
    }
}
