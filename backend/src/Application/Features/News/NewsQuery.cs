namespace Application.Features.News;

using MediatR;

/// <summary>Every published news item, newest first. Public — no authorization required.</summary>
public sealed record NewsQuery : IRequest<IReadOnlyList<NewsItemDto>>;
