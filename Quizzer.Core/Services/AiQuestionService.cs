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
        var test = await FindRequiredTestWithDetailsAsync(request.TestId);
        test.EnsureCanModify(actor, _clock.UtcNow);

        var topic = await FindRequiredTopicAsync(request.TopicId);
        var prompt = new AiPromptSpec(topic.Name, request.Difficulty, request.Count, request.FocusArea);

        var drafts = await _generator.GenerateAsync(prompt, cancellationToken);
        return ValidateAndNormalizeDrafts(drafts, request.Count);
    }

    public async Task<IReadOnlyList<Question>> SaveDraftsAsync(
        Guid actorId,
        SaveAiQuestionsRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.EnsureValid();

        var actor = await ServiceGuards.FindAuthorizedStaffAsync(_users, actorId, "save AI-generated questions");
        var test = await FindRequiredTestWithDetailsAsync(request.TestId);
        var now = _clock.UtcNow;
        test.EnsureCanModify(actor, now);

        await FindRequiredTopicAsync(request.TopicId);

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

    private async Task<Test> FindRequiredTestWithDetailsAsync(Guid testId)
    {
        return await _tests.FindByIdWithDetailsAsync(testId)
            ?? throw new TestNotFoundException(testId);
    }

    private async Task<Topic> FindRequiredTopicAsync(Guid topicId)
    {
        return await _topics.FindByIdAsync(topicId)
            ?? throw new TopicNotFoundException(topicId);
    }

    private static IReadOnlyList<GeneratedQuestionDraft> ValidateAndNormalizeDrafts(
        IReadOnlyList<GeneratedQuestionDraft> rawDrafts,
        int expectedCount)
    {
        if (rawDrafts is null || rawDrafts.Count == 0)
            throw new AiGenerationFailedException("The AI provider returned no questions.");

        var normalized = new List<GeneratedQuestionDraft>(rawDrafts.Count);
        for (var i = 0; i < rawDrafts.Count; i++)
        {
            var draft = rawDrafts[i];
            if (draft is null)
                throw new AiGenerationFailedException($"AI response contained a null entry at draft {i + 1}.");

            try
            {
                draft.EnsureValid(i + 1);
            }
            catch (InvalidQuestionException ex)
            {
                throw new AiGenerationFailedException($"AI generated an invalid question: {ex.Message}", ex);
            }

            var cleanOptions = draft.Options
                .Select(o => new GeneratedOptionDraft(o.Text.Trim(), o.IsCorrect))
                .ToList()
                .AsReadOnly();

            normalized.Add(new GeneratedQuestionDraft(draft.QuestionText.Trim(), cleanOptions));
        }

        if (normalized.Count != expectedCount)
            throw new AiGenerationFailedException(
                $"Expected {expectedCount} question(s), but the AI provider returned {normalized.Count}.");

        return normalized;
    }

    private static List<Question> BuildAiQuestions(Guid testId, SaveAiQuestionsRequest request)
    {
        var questions = new List<Question>(request.Drafts.Count);

        foreach (var draft in request.Drafts)
        {
            var details = new QuestionDetails(request.TopicId, draft.QuestionText.Trim(), request.PointsPerQuestion);
            var question = Question.CreateAiGenerated(testId, details);

            foreach (var optionDraft in draft.Options)
            {
                var text = optionDraft.Text.Trim();
                var option = optionDraft.IsCorrect
                    ? Option.CreateCorrect(question.Id, text)
                    : Option.CreateIncorrect(question.Id, text);

                question.AddOption(option);
            }

            questions.Add(question);
        }

        return questions;
    }
}