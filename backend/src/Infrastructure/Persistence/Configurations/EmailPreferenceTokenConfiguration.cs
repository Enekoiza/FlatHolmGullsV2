namespace Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public sealed class EmailPreferenceTokenConfiguration : IEntityTypeConfiguration<EmailPreferenceToken>
{
    public void Configure(EntityTypeBuilder<EmailPreferenceToken> builder)
    {
        builder.ToTable("emailpreferencetoken");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Id).HasColumnName("Id").ValueGeneratedOnAdd();
        builder.Property(t => t.Email).HasColumnName("Email").HasColumnType("varchar(255)");
        builder.Property(t => t.Token).HasColumnName("Token").HasColumnType("varchar(64)");
        builder.Property(t => t.CreatedTs).HasColumnName("CreatedTs").HasColumnType("datetime(6)");

        builder.HasIndex(t => t.Email).IsUnique();
        builder.HasIndex(t => t.Token).IsUnique();
    }
}
