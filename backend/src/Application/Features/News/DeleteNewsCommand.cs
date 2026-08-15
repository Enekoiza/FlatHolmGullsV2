namespace Application.Features.News;

using MediatR;

public sealed record DeleteNewsCommand(int Id) : IRequest;
