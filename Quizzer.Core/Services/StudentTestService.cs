using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Services;

public sealed class StudentTestService : IStudentTestService
{
    private readonly ITestRepository _tests;
    private readonly ITestAttemptRepository _attempts;
    private readonly IUserRepository _users;
    private readonly IAuditService _audit;
    private readonly IClock _clock;
    private readonly AttemptAutoSubmitter _autoSubmitter;

    public StudentTestService(
        ITestRepository tests,
        ITestAttemptRepository attempts,
        IUserRepository users,
        IAuditService audit,
        IClock clock)
    {
        _tests = tests;
        _attempts = attempts;
        _users = users;
        _audit = audit;
        _clock = clock;
        _autoSubmitter = new AttemptAutoSubmitter(attempts, audit, clock);
    }

    public async Task<IReadOnlyList<StudentTestListingItem>> GetAvailableTestsAsync(Guid studentId)
    {
        var student = await ServiceGuards.FindAuthorizedStudentAsync(_users, studentId, "view available tests");
        var (attempts, _) = await LoadAndSyncAttemptsAsync(student.Id);

        var tests = await _tests.GetAvailableForStudentsAsync();
        var attemptByTestId = attempts.ToDictionary(attempt => attempt.TestId);
        var now = _clock.UtcNow;

        return tests
            .Select(test => MapListingItem(test, now, attemptByTestId.GetValueOrDefault(test.Id)))
            .Where(item => item.Status is TestStatus.Live or TestStatus.Scheduled)
            .OrderBy(item => item.Status == TestStatus.Live ? 0 : 1)
            .ThenBy(item => item.StartTimeUtc)
            .ToList();
    }

    public async Task<StudentAttemptSession> StartOrResumeAttemptAsync(Guid studentId, Guid testId)
    {
        Guard.AgainstEmpty(testId, "Test ID", nameof(testId));

        var student = await ServiceGuards.FindAuthorizedStudentAsync(_users, studentId, "take tests");
        var test = await ServiceGuards.FindRequiredTestWithDetailsAsync(_tests, testId);
        var existingAttempt = await _attempts.FindByTestAndStudentAsync(testId, student.Id);

        if (existingAttempt is not null)
            return await ResumeOrAutoSubmitAsync(existingAttempt, test);

        return await StartNewAttemptAsync(student.Id, test);
    }

    public async Task SaveAnswerAsync(Guid studentId, SaveAnswerRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var student = await ServiceGuards.FindAuthorizedStudentAsync(_users, studentId, "save answers");
        var attempt = await FindOwnedAttemptAsync(student.Id, request.AttemptId);
        attempt.EnsureInProgress();

        var test = await ServiceGuards.FindRequiredTestWithDetailsAsync(_tests, attempt.TestId);
        var effectiveDeadlineUtc = test.Schedule.CalculateEffectiveDeadline(attempt.StartedAtUtc);
        var now = _clock.UtcNow;

        if (now > effectiveDeadlineUtc)
        {
            await _autoSubmitter.AutoSubmitAsync(attempt, test, effectiveDeadlineUtc);
            throw new AttemptExpiredException(attempt.Id);
        }

        var question = FindRequiredQuestion(test, request.QuestionId);
        EnsureOptionBelongsToQuestion(question, request.SelectedOptionId);

        var isNewAnswer = attempt.Answers.All(answer => answer.QuestionId != request.QuestionId);
        var savedAnswer = attempt.SaveOrUpdateAnswer(request.QuestionId, request.SelectedOptionId, now);

        if (isNewAnswer)
            await _attempts.AddAnswerAsync(savedAnswer);
        else
            await _attempts.UpdateAnswerAsync(savedAnswer);
    }

    public async Task<AttemptSummary> SubmitAttemptAsync(Guid studentId, Guid attemptId)
    {
        var student = await ServiceGuards.FindAuthorizedStudentAsync(_users, studentId, "submit attempts");
        var attempt = await FindOwnedAttemptAsync(student.Id, attemptId);
        attempt.EnsureInProgress();

        var test = await ServiceGuards.FindRequiredTestWithDetailsAsync(_tests, attempt.TestId);
        var effectiveDeadlineUtc = test.Schedule.CalculateEffectiveDeadline(attempt.StartedAtUtc);
        var now = _clock.UtcNow;

        if (now > effectiveDeadlineUtc)
        {
            await _autoSubmitter.AutoSubmitAsync(attempt, test, effectiveDeadlineUtc);
            return ResultAnalytics.BuildAttemptSummary(attempt, test);
        }

        var finalScore = test.CalculateScore(attempt);
        attempt.SubmitManually(finalScore, now);
        await _attempts.UpdateAsync(attempt);

        await _audit.RecordUserActionAsync(
            student.Id,
            new AuditEvent(AuditActions.AttemptSubmitted, nameof(TestAttempt), attempt.Id, $"TestId: {test.Id}, Score: {finalScore}"));

        return ResultAnalytics.BuildAttemptSummary(attempt, test);
    }

    public async Task<IReadOnlyList<AttemptSummary>> GetStudentAttemptsAsync(Guid studentId)
    {
        var student = await ServiceGuards.FindAuthorizedStudentAsync(_users, studentId, "view attempt history");
        var (attempts, _) = await LoadAndSyncAttemptsAsync(student.Id);

        return attempts
            .OrderByDescending(attempt => attempt.StartedAtUtc)
            .Select(attempt => ResultAnalytics.BuildAttemptSummary(attempt, attempt.Test))
            .ToList();
    }

    public async Task<int> AutoSubmitExpiredAttemptsAsync(Guid studentId)
    {
        var student = await ServiceGuards.FindAuthorizedStudentAsync(_users, studentId, "sync expired attempts");
        var (_, finalizedCount) = await LoadAndSyncAttemptsAsync(student.Id);
        return finalizedCount;
    }

    private async Task<StudentAttemptSession> StartNewAttemptAsync(Guid studentId, Test test)
    {
        var now = _clock.UtcNow;
        test.EnsureCanBeStarted(now);

        var attempt = new TestAttempt(test.Id, studentId, now);
        await _attempts.AddAsync(attempt);

        await _audit.RecordUserActionAsync(
            studentId,
            new AuditEvent(AuditActions.AttemptStarted, nameof(TestAttempt), attempt.Id, $"TestId: {test.Id}"));

        var effectiveDeadlineUtc = test.Schedule.CalculateEffectiveDeadline(now);
        return BuildSession(attempt, test, effectiveDeadlineUtc);
    }

    private async Task<StudentAttemptSession> ResumeOrAutoSubmitAsync(TestAttempt existingAttempt, Test test)
    {
        if (existingAttempt.Status != AttemptStatus.InProgress)
            throw new DuplicateAttemptException(test.Id, existingAttempt.StudentId);

        var effectiveDeadlineUtc = test.Schedule.CalculateEffectiveDeadline(existingAttempt.StartedAtUtc);
        if (_clock.UtcNow > effectiveDeadlineUtc)
            await _autoSubmitter.AutoSubmitAsync(existingAttempt, test, effectiveDeadlineUtc);

        return BuildSession(existingAttempt, test, effectiveDeadlineUtc);
    }

    private async Task<(IReadOnlyList<TestAttempt> Attempts, int FinalizedCount)> LoadAndSyncAttemptsAsync(
        Guid studentId)
    {
        var attempts = await _attempts.GetByStudentIdAsync(studentId);
        var finalizedCount = await _autoSubmitter.SyncExpiredForStudentAsync(attempts);
        return (attempts, finalizedCount);
    }

    private async Task<TestAttempt> FindOwnedAttemptAsync(Guid studentId, Guid attemptId)
    {
        Guard.AgainstEmpty(attemptId, "Attempt ID", nameof(attemptId));

        var attempt = await _attempts.FindByIdWithAnswersAsync(attemptId)
            ?? throw new AttemptNotFoundException(attemptId);

        attempt.EnsureOwnedBy(studentId);
        return attempt;
    }

    private static Question FindRequiredQuestion(Test test, Guid questionId)
    {
        return test.Questions.FirstOrDefault(question => question.Id == questionId)
            ?? throw new QuestionNotFoundException(questionId);
    }

    private static void EnsureOptionBelongsToQuestion(Question question, Guid? selectedOptionId)
    {
        if (!selectedOptionId.HasValue)
            return;

        if (!question.Options.Any(option => option.Id == selectedOptionId.Value))
            throw new InvalidOptionException(selectedOptionId.Value, question.Id);
    }

    private static StudentTestListingItem MapListingItem(Test test, DateTime nowUtc, TestAttempt? attempt)
    {
        var attemptScore = attempt is not null && attempt.Status != AttemptStatus.InProgress
            ? attempt.Score
            : (decimal?)null;

        return new StudentTestListingItem(
            test.Id,
            test.Title,
            test.Description,
            test.GetStatus(nowUtc),
            test.Schedule.StartTimeUtc,
            test.Schedule.EndTimeUtc,
            test.Schedule.DurationMinutes,
            test.Questions.Count,
            test.GetTotalPoints(),
            attempt?.Status,
            attemptScore,
            attempt?.Id);
    }

    private static StudentAttemptSession BuildSession(
        TestAttempt attempt,
        Test test,
        DateTime effectiveDeadlineUtc)
    {
        var selectedOptionByQuestionId = attempt.Answers
            .ToDictionary(answer => answer.QuestionId, answer => answer.SelectedOptionId);

        var questions = test.Questions
            .OrderBy(question => question.Id)
            .Select(question => new StudentQuestionView(
                question.Id,
                question.Topic?.Name ?? "General",
                question.QuestionText,
                question.Points,
                question.Options
                    .OrderBy(option => option.Id)
                    .Select(option => new StudentOptionView(option.Id, option.OptionText))
                    .ToList(),
                selectedOptionByQuestionId.GetValueOrDefault(question.Id)))
            .ToList();

        return new StudentAttemptSession(
            attempt,
            test.Title,
            effectiveDeadlineUtc,
            test.GetTotalPoints(),
            questions);
    }
}