namespace Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public sealed class RingColourConfiguration : IEntityTypeConfiguration<RingColour>
{
    public void Configure(EntityTypeBuilder<RingColour> builder)
    {
        builder.ToTable("ringcolours");
        builder.HasKey(c => c.Name);

        builder.Property(c => c.Name).HasColumnName("Name").HasColumnType("varchar(20)");
        builder.Property(c => c.Enabled).HasColumnName("Enabled");
        builder.Property(c => c.SortOrder).HasColumnName("SortOrder");
    }
}
