namespace Application.Features.News;

using MediatR;

public sealed record CreateNewsCommand(string Title, string Body) : IRequest<NewsItemDto>;
