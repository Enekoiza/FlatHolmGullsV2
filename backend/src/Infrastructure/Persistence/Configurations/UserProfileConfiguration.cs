namespace Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public sealed class UserProfileConfiguration : IEntityTypeConfiguration<UserProfile>
{
    public void Configure(EntityTypeBuilder<UserProfile> builder)
    {
        builder.ToTable("userprofile");
        builder.HasKey(p => p.UserId);
        builder.Property(p => p.UserId).HasColumnName("UserId").HasColumnType("varchar(255)");
        builder.Property(p => p.FirstName).HasColumnName("FirstName").HasColumnType("varchar(100)");
        builder.Property(p => p.Surname).HasColumnName("Surname").HasColumnType("varchar(100)");
        builder.Property(p => p.RegisteredTs).HasColumnName("RegisteredTs").HasColumnType("datetime(6)");
        builder.Property(p => p.LastLoginTs).HasColumnName("LastLoginTs").HasColumnType("datetime(6)");
        builder.Property(p => p.BannedTs).HasColumnName("BannedTs").HasColumnType("datetime(6)");
        builder.Property(p => p.BanReason).HasColumnName("BanReason").HasColumnType("varchar(500)");
        builder.Ignore(p => p.FullName);
    }
}
