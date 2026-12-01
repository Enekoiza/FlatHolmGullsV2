namespace Application.Features.Admin.Photos;

using MediatR;

public enum PhotoModerationAction
{
    /// <summary>The photo was looked at and stays visible.</summary>
    Approve,

    /// <summary>The photo is taken out of every public listing and download.</summary>
    Hide,

    /// <summary>A hidden photo is made public again.</summary>
    Show,
}

public sealed record ModeratePhotoCommand(int PhotoId, PhotoModerationAction Action) : IRequest;
