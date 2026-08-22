namespace Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public sealed class VisitorConfiguration : IEntityTypeConfiguration<Visitor>
{
    public void Configure(EntityTypeBuilder<Visitor> builder)
    {
        builder.ToTable("visitor");
        builder.HasKey(v => v.Id);

        builder.Property(v => v.Id).HasColumnName("Id").ValueGeneratedOnAdd();
        builder.Property(v => v.Ip).HasColumnName("Ip").HasColumnType("varchar(255)");
        builder.Property(v => v.Country).HasColumnName("Country").HasColumnType("varchar(255)");
        builder.Property(v => v.City).HasColumnName("City").HasColumnType("varchar(255)");
        builder.Property(v => v.Ts).HasColumnName("Ts").HasColumnType("datetime(6)");
        builder.Property(v => v.IsMobile).HasColumnName("IsMobile");
        builder.Property(v => v.IsDataSubmitted).HasColumnName("IsDataSubmitted");
        builder.Property(v => v.IsPhotoSubmitted).HasColumnName("IsPhotoSubmitted");
        builder.Property(v => v.IsEmailSubmitted).HasColumnName("IsEmailSubmitted");

        builder.HasIndex(v => v.Ts).HasDatabaseName("IX_Visitor_Ts");
        builder.HasIndex(v => new { v.Ip, v.Ts }).HasDatabaseName("IX_Visitor_Ip_Ts");
        builder.HasIndex(v => new { v.IsDataSubmitted, v.Country }).HasDatabaseName("IX_Visitor_IsDataSubmitted_Country");
    }
}
