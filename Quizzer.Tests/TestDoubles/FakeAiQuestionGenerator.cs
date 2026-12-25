using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Tests.TestDoubles;

public sealed class FakeAiQuestionGenerator : IAiQuestionGenerator
{
    public IReadOnlyList<GeneratedQuestionDraft> DraftsToReturn { get; set; } = Array.Empty<GeneratedQuestionDraft>();
    public Exception? ExceptionToThrow { get; set; }
    public AiPromptSpec? LastPrompt { get; private set; }
    public int CallCount { get; private set; }

    public Task<IReadOnlyList<GeneratedQuestionDraft>> GenerateAsync(
        AiPromptSpec prompt,
        CancellationToken cancellationToken = default)
    {
        CallCount++;
        LastPrompt = prompt;

        if (ExceptionToThrow is not null)
            throw ExceptionToThrow;

        return Task.FromResult(DraftsToReturn);
    }
}