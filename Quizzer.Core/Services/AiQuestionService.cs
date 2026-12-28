using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Services;

public sealed class AiQuestionService : IAiQuestionService
{
    private readonly ITestRepository _tests;
    private readonly ITopicRepository _topics;
    private readonly IUserRepository _users;
    private readonly IAiQuestionGenerator _generator;
    private readonly IAuditService _audit;
    private readonly IClock _clock;

    public AiQuestionService(
        ITestRepository tests,
        ITopicRepository topics,
        IUserRepository users,
        IAiQuestionGenerator generator,
        IAuditService audit,
        IClock clock)
    {
        _tests = tests;
        _topics = topics;
        _users = users;
        _generator = generator;
        _audit = audit;
        _clock = clock;
    }

    public async Task<IReadOnlyList<GeneratedQuestionDraft>> GenerateDraftsAsync(
        Guid actorId,
        GenerateQuestionsRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.EnsureValid();

        var actor = await ServiceGuards.FindAuthorizedStaffAsync(_users, actorId, "generate AI questions");
        var test = await ServiceGuards.FindRequiredTestWithDetailsAsync(_tests, request.TestId);
        test.EnsureCanModify(actor, _clock.UtcNow);

        var topic = await ServiceGuards.FindRequiredTopicAsync(_topics, request.TopicId);
        var prompt = new AiPromptSpec(topic.Name, request.Difficulty, request.Count, request.FocusArea);

        var drafts = await _generator.GenerateAsync(prompt, cancellationToken);
        return ValidateAndNormalizeDrafts(drafts, request.Count);
    }

    private static IReadOnlyList<GeneratedQuestionDraft> ValidateAndNormalizeDrafts(
        IReadOnlyList<GeneratedQuestionDraft> rawDrafts,
        int expectedCount)
    {
        if (rawDrafts is null || rawDrafts.Count == 0)
            throw new AiGenerationFailedException("The AI provider returned no questions.");

        var normalizedDrafts = new List<GeneratedQuestionDraft>(rawDrafts.Count);
        for (var i = 0; i < rawDrafts.Count; i++)
            normalizedDrafts.Add(NormalizeDraft(rawDrafts[i], i + 1));

        if (normalizedDrafts.Count != expectedCount)
            throw new AiGenerationFailedException(
                $"Expected {expectedCount} question(s), but the AI provider returned {normalizedDrafts.Count}.");

        return normalizedDrafts;
    }

    private static GeneratedQuestionDraft NormalizeDraft(GeneratedQuestionDraft? draft, int draftNumber)
    {
        if (draft is null)
            throw new AiGenerationFailedException($"AI response contained a null entry at draft {draftNumber}.");

        try
        {
            draft.EnsureValid(draftNumber);
        }
        catch (InvalidQuestionException ex)
        {
            throw new AiGenerationFailedException($"AI generated an invalid question: {ex.Message}", ex);
        }

        var normalizedOptions = draft.Options
            .Select(option => new GeneratedOptionDraft(option.Text.Trim(), option.IsCorrect))
            .ToList()
            .AsReadOnly();

        return new GeneratedQuestionDraft(draft.QuestionText.Trim(), normalizedOptions);
    }

    public async Task<IReadOnlyList<Question>> SaveDraftsAsync(
        Guid actorId,
        SaveAiQuestionsRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.EnsureValid();

        var actor = await ServiceGuards.FindAuthorizedStaffAsync(_users, actorId, "save AI-generated questions");
        var test = await ServiceGuards.FindRequiredTestWithDetailsAsync(_tests, request.TestId);
        var now = _clock.UtcNow;
        test.EnsureCanModify(actor, now);

        await ServiceGuards.FindRequiredTopicAsync(_topics, request.TopicId);

        var questions = BuildAiQuestions(test.Id, request);
        foreach (var question in questions)
            test.AddQuestion(question, actor, now);

        await _tests.AddQuestionsAsync(questions);

        await _audit.RecordUserActionAsync(
            actor.Id,
            new AuditEvent(
                AuditActions.AiQuestionsGenerated,
                nameof(Test),
                test.Id,
                $"TopicId: {request.TopicId}, Count: {questions.Count}, PointsEach: {request.PointsPerQuestion}"));

        return questions;
    }

    private static List<Question> BuildAiQuestions(Guid testId, SaveAiQuestionsRequest request)
    {
        var questions = new List<Question>(request.Drafts.Count);

        foreach (var draft in request.Drafts)
        {
            var details = new QuestionDetails(request.TopicId, draft.QuestionText, request.PointsPerQuestion);
            var question = Question.CreateAiGenerated(testId, details);
            QuestionFactory.AddOptions(
                question,
                draft.Options.Select(option => new OptionInput(option.Text, option.IsCorrect)));

            questions.Add(question);
        }

        return questions;
    }
}