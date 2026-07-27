namespace Application.Features.Admin.Birds;

using MediatR;

public sealed record SearchBirdsQuery(string Search) : IRequest<IReadOnlyList<AdminBirdDto>>;
