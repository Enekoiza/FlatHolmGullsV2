namespace Application.Features.News;

public static class NewsBodyLimits
{
    // Generous relative to any real article, but small enough that even at 4 bytes/char
    // (utf8mb4 worst case) it sits comfortably under the `mediumtext` column's 16MB capacity —
    // see 0021_news_body_mediumtext.sql for why the column itself had to grow to fit this.
    public const int MaxBodyLength = 100_000;
}
