namespace Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public sealed class BirdBtoConfiguration : IEntityTypeConfiguration<BirdBto>
{
    public void Configure(EntityTypeBuilder<BirdBto> builder)
    {
        builder.ToTable("birdbto");
        builder.HasKey(b => b.MetalRing);

        builder.Property(b => b.MetalRing).HasColumnName("MetalRing").HasColumnType("varchar(20)");
        builder.Property(b => b.Sex).HasColumnName("Sex").HasColumnType("varchar(20)");
        builder.Property(b => b.Specie).HasColumnName("Specie").HasColumnType("varchar(50)");
        builder.Property(b => b.Alive).HasColumnName("Alive").HasColumnType("tinyint(1)");
        builder.Property(b => b.Age).HasColumnName("Age").HasColumnType("varchar(50)");
        builder.Property(b => b.ColourRingCode).HasColumnName("ColourRingCode").HasColumnType("varchar(20)");
        builder.Property(b => b.ColourRingColour).HasColumnName("ColourRingColour").HasColumnType("varchar(20)");
        builder.Property(b => b.ColourRingPosition).HasColumnName("ColourRingPosition").HasColumnType("varchar(20)");
        builder.Property(b => b.Longitude).HasColumnName("Longitude").HasColumnType("decimal(9,6)");
        builder.Property(b => b.Latitude).HasColumnName("Latitude").HasColumnType("decimal(9,6)");
        builder.Property(b => b.GridRef).HasColumnName("GridRef").HasColumnType("varchar(20)");
        builder.Property(b => b.PlaceName).HasColumnName("PlaceName").HasColumnType("varchar(255)");
        builder.Property(b => b.Ts).HasColumnName("Ts").HasColumnType("datetime");
        builder.Property(b => b.PublicId).HasColumnName("PublicId").HasColumnType("varchar(16)");
        builder.Property(b => b.AliveManualOverride).HasColumnName("AliveManualOverride").HasColumnType("tinyint(1)");
        builder.Property(b => b.AliveOverrideSetUtc).HasColumnName("AliveOverrideSetTs").HasColumnType("datetime(6)");

        // The hottest query in the app: every public submission and every colour-ring lookup
        // filters on these columns. Without an index this was a full table scan of birdbto.
        builder.HasIndex(b => new { b.ColourRingCode, b.ColourRingColour, b.Ts })
            .HasDatabaseName("IX_BirdBto_ColourRingCode_Colour_Ts");

        builder.HasIndex(b => b.PublicId).IsUnique().HasDatabaseName("UX_BirdBto_PublicId");
    }
}
