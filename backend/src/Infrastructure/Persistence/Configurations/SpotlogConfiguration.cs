namespace Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public sealed class SpotlogConfiguration : IEntityTypeConfiguration<Spotlog>
{
    public void Configure(EntityTypeBuilder<Spotlog> builder)
    {
        builder.ToTable("spotlog");
        builder.HasKey(s => s.SpotId);

        builder.Property(s => s.SpotId).HasColumnName("SpotId").ValueGeneratedOnAdd();
        builder.Property(s => s.Ts).HasColumnName("Ts").HasColumnType("datetime");
        builder.Property(s => s.SubmissionTs).HasColumnName("SubmissionTs").HasColumnType("datetime");
        builder.Property(s => s.Longitude).HasColumnName("Longitude").HasColumnType("decimal(22,20)");
        builder.Property(s => s.Latitude).HasColumnName("Latitude").HasColumnType("decimal(22,20)");
        builder.Property(s => s.Email).HasColumnName("Email").HasColumnType("varchar(255)");
        builder.Property(s => s.GridRef).HasColumnName("GridRef").HasColumnType("varchar(20)");
        builder.Property(s => s.PlaceName).HasColumnName("PlaceName").HasColumnType("text");
        builder.Property(s => s.Age).HasColumnName("Age").HasColumnType("varchar(50)");
        builder.Property(s => s.MetalRing).HasColumnName("MetalRing").HasColumnType("varchar(20)");
        builder.Property(s => s.Notes).HasColumnName("Notes").HasColumnType("text");
        builder.Property(s => s.IsAlive).HasColumnName("IsAlive").HasColumnType("tinyint(1)").HasDefaultValue(true);
    }
}
