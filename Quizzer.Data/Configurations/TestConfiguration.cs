using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quizzer.Core.Entities;

namespace Quizzer.Data.Configurations;

public sealed class TestConfiguration : IEntityTypeConfiguration<Test>
{
    public void Configure(EntityTypeBuilder<Test> builder)
    {
        builder.ToTable("Tests");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(t => t.Description)
            .IsRequired()
            .HasMaxLength(1000);

        builder.Property(t => t.IsArchived)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(t => t.CreatedAtUtc)
            .IsRequired();

        builder.OwnsOne(t => t.Schedule, schedule =>
        {
            schedule.Property(s => s.StartTimeUtc)
                .HasColumnName("StartTimeUtc")
                .IsRequired();

            schedule.Property(s => s.EndTimeUtc)
                .HasColumnName("EndTimeUtc")
                .IsRequired();

            schedule.Property(s => s.DurationMinutes)
                .HasColumnName("DurationMinutes")
                .IsRequired();

            schedule.HasIndex(s => s.StartTimeUtc)
                .HasDatabaseName("IX_Tests_StartTimeUtc");
        });

        builder.HasOne(t => t.CreatedByTeacher)
            .WithMany()
            .HasForeignKey(t => t.CreatedByTeacherId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}