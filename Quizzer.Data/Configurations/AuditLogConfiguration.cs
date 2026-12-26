using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quizzer.Core.Entities;

namespace Quizzer.Data.Configurations;

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.HasKey(l => l.Id);

        builder.Property(l => l.Action)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(l => l.EntityType)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(l => l.EntityId)
            .IsRequired();

        builder.Property(l => l.Details)
            .IsRequired()
            .HasMaxLength(1000);

        builder.Property(l => l.TimestampUtc)
            .IsRequired();

        builder.HasOne(l => l.Actor)
            .WithMany()
            .HasForeignKey(l => l.ActorId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(l => l.TimestampUtc)
            .HasDatabaseName("IX_AuditLogs_TimestampUtc");

        builder.HasIndex(l => l.TimestampUtc)
            .HasDatabaseName("IX_AuditLogs_TimestampUtc");

        builder.HasIndex(l => l.ActorId)
            .HasDatabaseName("IX_AuditLogs_ActorId");

        builder.HasIndex(l => l.Action)
            .HasDatabaseName("IX_AuditLogs_Action");
    }
}