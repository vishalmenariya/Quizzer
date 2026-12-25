using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Interfaces;

public interface IAiQuestionGenerator
{
    Task<IReadOnlyList<GeneratedQuestionDraft>> GenerateAsync(
        AiPromptSpec prompt,
        CancellationToken cancellationToken = default);
}