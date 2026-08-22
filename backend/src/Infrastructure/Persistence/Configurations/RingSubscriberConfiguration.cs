namespace Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public sealed class RingSubscriberConfiguration : IEntityTypeConfiguration<RingSubscriber>
{
    public void Configure(EntityTypeBuilder<RingSubscriber> builder)
    {
        builder.ToTable("ringsubscriber");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Id).HasColumnName("Id").ValueGeneratedOnAdd();
        builder.Property(r => r.MetalRing).HasColumnName("MetalRing").HasColumnType("varchar(20)");
        builder.Property(r => r.Email).HasColumnName("Email").HasColumnType("varchar(255)");
        builder.Property(r => r.IsActive).HasColumnName("IsActive").HasDefaultValue(true);
        builder.Property(r => r.CreatedTs).HasColumnName("CreatedTs").HasColumnType("datetime(6)");

        builder.HasIndex(r => new { r.MetalRing, r.Email }).IsUnique();
        builder.HasIndex(r => r.Email).HasDatabaseName("IX_RingSubscriber_Email");
    }
}
