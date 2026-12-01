namespace Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public sealed class PhotoConfiguration : IEntityTypeConfiguration<Photo>
{
    public void Configure(EntityTypeBuilder<Photo> builder)
    {
        builder.ToTable("photo");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Id).HasColumnName("Id").ValueGeneratedOnAdd();
        builder.Property(p => p.PhotoName).HasColumnName("PhotoName").HasColumnType("varchar(255)");
        builder.Property(p => p.MetalRing).HasColumnName("MetalRing").HasColumnType("varchar(255)");
        builder.Property(p => p.SpotId).HasColumnName("SpotId").HasColumnType("int");
        builder.Property(p => p.IsHidden).HasColumnName("IsHidden").HasColumnType("tinyint(1)").HasDefaultValue(false);
        builder.Property(p => p.ReviewedAt).HasColumnName("ReviewedAt").HasColumnType("datetime(6)");
        builder.Property(p => p.ReportCount).HasColumnName("ReportCount").HasColumnType("int").HasDefaultValue(0);
        builder.Property(p => p.LastReportedAt).HasColumnName("LastReportedAt").HasColumnType("datetime(6)");

        builder.HasIndex(p => p.MetalRing).HasDatabaseName("IX_Photo_MetalRing");
        builder.HasIndex(p => p.PhotoName).HasDatabaseName("IX_Photo_PhotoName");
    }
}
