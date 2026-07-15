namespace Domain.Enums;

public enum NotificationType
{
    /// <summary>A sighting moved a gull from alive to dead.</summary>
    BirdReportedDead,

    /// <summary>Someone tried to report a gull that is already marked dead as alive.</summary>
    DeadBirdReportedAlive,
}
