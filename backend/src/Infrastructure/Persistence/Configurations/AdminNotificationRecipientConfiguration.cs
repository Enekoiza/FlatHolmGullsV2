namespace Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public sealed class AdminNotificationRecipientConfiguration : IEntityTypeConfiguration<AdminNotificationRecipient>
{
    public void Configure(EntityTypeBuilder<AdminNotificationRecipient> builder)
    {
        builder.ToTable("adminnotificationrecipient");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Id).HasColumnName("Id").ValueGeneratedOnAdd();
        builder.Property(r => r.Email).HasColumnName("Email").HasColumnType("varchar(255)");
        builder.Property(r => r.IsActive).HasColumnName("IsActive").HasDefaultValue(true);
        builder.Property(r => r.CreatedTs).HasColumnName("CreatedTs").HasColumnType("datetime(6)");

        builder.HasIndex(r => r.Email).IsUnique();
    }
}
