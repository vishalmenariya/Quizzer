using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quizzer.Core.Entities;

namespace Quizzer.Data.Configurations;

public sealed class StudentAnswerConfiguration : IEntityTypeConfiguration<StudentAnswer>
{
    public void Configure(EntityTypeBuilder<StudentAnswer> builder)
    {
        builder.ToTable("StudentAnswers");
        builder.HasKey(sa => sa.Id);

        builder.Property(sa => sa.AnsweredAtUtc)
            .IsRequired();

        builder.HasOne(sa => sa.Attempt)
            .WithMany(a => a.Answers)
            .HasForeignKey(sa => sa.AttemptId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(sa => sa.Question)
            .WithMany()
            .HasForeignKey(sa => sa.QuestionId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(sa => sa.SelectedOption)
            .WithMany()
            .HasForeignKey(sa => sa.SelectedOptionId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(sa => new { sa.AttemptId, sa.QuestionId })
            .IsUnique()
            .HasDatabaseName("IX_StudentAnswers_Attempt_Question");
    }
}