using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quizzer.Core.Entities;

namespace Quizzer.Data.Configurations;

public sealed class TestAttemptConfiguration : IEntityTypeConfiguration<TestAttempt>
{
    public void Configure(EntityTypeBuilder<TestAttempt> builder)
    {
        builder.ToTable("TestAttempts");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.StartedAtUtc)
            .IsRequired();

        builder.Property(a => a.SubmittedAtUtc)
            .IsRequired(false);

        builder.Property(a => a.Score)
            .IsRequired()
            .HasPrecision(7, 2)
            .HasDefaultValue(0m);

        builder.Property(a => a.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.HasOne(a => a.Test)
            .WithMany()
            .HasForeignKey(a => a.TestId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(a => a.Student)
            .WithMany()
            .HasForeignKey(a => a.StudentId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(a => new { a.TestId, a.StudentId })
            .IsUnique()
            .HasDatabaseName("IX_TestAttempts_Test_Student");

        builder.HasIndex(a => new { a.TestId, a.Score, a.SubmittedAtUtc })
            .HasDatabaseName("IX_TestAttempts_Leaderboard");
    }
}