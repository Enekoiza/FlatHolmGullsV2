namespace Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public sealed class AccountTokenConfiguration : IEntityTypeConfiguration<AccountToken>
{
    public void Configure(EntityTypeBuilder<AccountToken> builder)
    {
        builder.ToTable("accounttoken");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).HasColumnName("Id").ValueGeneratedOnAdd();
        builder.Property(t => t.UserId).HasColumnName("UserId").HasColumnType("varchar(255)");
        builder.Property(t => t.TokenHash).HasColumnName("TokenHash").HasColumnType("char(64)");
        builder.Property(t => t.CreatedTs).HasColumnName("CreatedTs").HasColumnType("datetime(6)");
        builder.Property(t => t.ExpiresTs).HasColumnName("ExpiresTs").HasColumnType("datetime(6)");
        builder.HasIndex(t => t.TokenHash).IsUnique();
    }
}
