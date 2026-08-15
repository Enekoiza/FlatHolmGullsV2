namespace Application.Features.News;

public sealed record NewsItemDto(int Id, string Title, string Body, string CreatedDisplay);
