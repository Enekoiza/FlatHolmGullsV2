namespace Application.Features.Sightings.Submit;

using Application.Abstractions;
using MediatR;

public sealed class SubmitSightingCommandHandler
    : IRequestHandler<SubmitSightingCommand, SubmitSightingResponse>
{
    private readonly SightingRecorder recorder;
    private readonly IReverseGeocoder geocoder;

    public SubmitSightingCommandHandler(SightingRecorder recorder, IReverseGeocoder geocoder)
    {
        this.recorder = recorder;
        this.geocoder = geocoder;
    }

    public Task<SubmitSightingResponse> Handle(SubmitSightingCommand request, CancellationToken cancellationToken) =>
        this.recorder.RecordAsync(
            request,
            token => this.geocoder.GetPlaceNameAsync(request.Latitude, request.Longitude, token),
            adminDigest: null,
            cancellationToken);
}
