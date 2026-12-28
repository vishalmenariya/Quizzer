using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quizzer.Core.Entities;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Data.Configurations;

public sealed class QuestionConfiguration : IEntityTypeConfiguration<Question>
{
    public void Configure(EntityTypeBuilder<Question> builder)
    {
        builder.ToTable("Questions");
        builder.HasKey(q => q.Id);

        builder.Property(q => q.QuestionText)
            .IsRequired()
            .HasMaxLength(QuestionDetails.MaxTextLength);

        builder.Property(q => q.Points)
            .IsRequired()
            .HasPrecision(5, 2)
            .HasDefaultValue(1.00m);

        builder.Property(q => q.IsAiGenerated)
            .IsRequired()
            .HasDefaultValue(false);

        builder.HasOne(q => q.Test)
            .WithMany(t => t.Questions)
            .HasForeignKey(q => q.TestId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(q => q.Topic)
            .WithMany()
            .HasForeignKey(q => q.TopicId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(q => q.TopicId)
            .HasDatabaseName("IX_Questions_TopicId");
    }
}