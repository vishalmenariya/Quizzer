using Quizzer.Core.Common;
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
        Guard.AgainstEmpty(TestId, "Test ID", nameof(TestId));
        Guard.AgainstEmpty(TopicId, "Topic ID", nameof(TopicId));
        QuestionDetails.EnsureValidPoints(PointsPerQuestion, "Points per question must be greater than zero.");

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