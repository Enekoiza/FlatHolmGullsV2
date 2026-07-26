namespace Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public sealed class EmailContactConfiguration : IEntityTypeConfiguration<EmailContact>
{
    public void Configure(EntityTypeBuilder<EmailContact> builder)
    {
        builder.ToTable("email");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).HasColumnName("Id").ValueGeneratedOnAdd();
        builder.Property(e => e.Address).HasColumnName("Email").HasColumnType("varchar(255)");
        builder.Property(e => e.Name).HasColumnName("Name").HasColumnType("varchar(255)");
        builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true);

        builder.HasIndex(e => e.Address).HasDatabaseName("UX_Email_Email").IsUnique();
    }
}
