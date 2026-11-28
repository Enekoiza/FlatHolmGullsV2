namespace Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public sealed class DeletedSubmissionConfiguration : IEntityTypeConfiguration<DeletedSubmission>
{
    public void Configure(EntityTypeBuilder<DeletedSubmission> builder)
    {
        builder.ToTable("deleted_submission");
        builder.HasKey(d => d.SubmissionId);

        builder.Property(d => d.SubmissionId).HasColumnName("SubmissionId").HasColumnType("char(36)").ValueGeneratedNever();
        builder.Property(d => d.DeletedTs).HasColumnName("DeletedTs").HasColumnType("datetime(6)");
    }
}
