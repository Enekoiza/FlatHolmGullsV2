namespace Application.Features.News;

using MediatR;

public sealed record UpdateNewsCommand(int Id, string Title, string Body) : IRequest<NewsItemDto>;
