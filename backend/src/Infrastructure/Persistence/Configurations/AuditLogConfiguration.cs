namespace Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("auditlogs");
        builder.HasKey(a => a.AuditId);

        builder.Property(a => a.AuditId).HasColumnName("AuditId").ValueGeneratedOnAdd();
        builder.Property(a => a.Message).HasColumnName("Message").HasColumnType("text");
        builder.Property(a => a.Ts).HasColumnName("Ts").HasColumnType("datetime");
        builder.Property(a => a.Type).HasColumnName("Type").HasColumnType("varchar(255)");
        builder.Property(a => a.Class).HasColumnName("Class").HasColumnType("varchar(255)");
        builder.Property(a => a.Method).HasColumnName("Method").HasColumnType("varchar(255)");

        builder.HasIndex(a => a.Ts).HasDatabaseName("IX_AuditLogs_Ts");
    }
}
