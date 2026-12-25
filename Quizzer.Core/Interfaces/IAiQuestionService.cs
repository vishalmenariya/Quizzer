using Quizzer.Core.Entities;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Interfaces;

public interface IAiQuestionService
{
    Task<IReadOnlyList<GeneratedQuestionDraft>> GenerateDraftsAsync(
        Guid actorId,
        GenerateQuestionsRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Question>> SaveDraftsAsync(
        Guid actorId,
        SaveAiQuestionsRequest request);
}