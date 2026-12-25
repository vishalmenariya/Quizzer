using Quizzer.Core.Exceptions;

namespace Quizzer.Core.ValueObjects;

public sealed record SaveAiQuestionsRequest
{
    public required Guid TestId { get; init; }
    public required Guid TopicId { get; init; }
    public required decimal PointsPerQuestion { get; init; }
    public required IReadOnlyList<GeneratedQuestionDraft> Drafts { get; init; }

    public void EnsureValid()
    {
        if (TestId == Guid.Empty)
            throw new ArgumentException("Test ID cannot be empty.", nameof(TestId));

        if (TopicId == Guid.Empty)
            throw new ArgumentException("Topic ID cannot be empty.", nameof(TopicId));

        if (PointsPerQuestion <= 0m)
            throw new InvalidQuestionException("Points per question must be greater than zero.");

        if (Drafts is null || Drafts.Count == 0)
            throw new InvalidQuestionException("Select at least one generated question to save.");

        if (Drafts.Count > GenerateQuestionsRequest.MaxQuestionCount)
            throw new InvalidQuestionException(
                $"Cannot save more than {GenerateQuestionsRequest.MaxQuestionCount} generated questions at once.");

        for (var i = 0; i < Drafts.Count; i++)
        {
            var draft = Drafts[i]
                ?? throw new InvalidQuestionException($"Draft {i + 1}: entry cannot be null.");

            draft.EnsureValid(i + 1);
        }
    }
}