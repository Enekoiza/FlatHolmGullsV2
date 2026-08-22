namespace Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public sealed class NewsItemConfiguration : IEntityTypeConfiguration<NewsItem>
{
    public void Configure(EntityTypeBuilder<NewsItem> builder)
    {
        builder.ToTable("news");
        builder.HasKey(n => n.Id);

        builder.Property(n => n.Id).HasColumnName("Id").ValueGeneratedOnAdd();
        builder.Property(n => n.Title).HasColumnName("Title").HasColumnType("varchar(200)");
        builder.Property(n => n.Body).HasColumnName("Body").HasColumnType("mediumtext");
        builder.Property(n => n.CreatedTs).HasColumnName("CreatedTs").HasColumnType("datetime(6)");

        builder.HasIndex(n => n.CreatedTs).HasDatabaseName("IX_News_CreatedTs");
    }
}
