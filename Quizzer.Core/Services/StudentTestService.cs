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

    // Constructor uses 5 DI-injected dependencies (distinct types wired by the container, not manual call-site arguments).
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
    }

    public async Task<IReadOnlyList<StudentTestListingItem>> GetAvailableTestsAsync(Guid studentId)
    {
        var student = await FindAuthorizedStudentAsync(studentId, "view available tests");
        var (attempts, _) = await LoadAndSyncAttemptsAsync(student.Id);

        var tests = await _tests.GetAvailableForStudentsAsync();
        var attemptsByTest = attempts.ToDictionary(a => a.TestId);
        var now = _clock.UtcNow;

        return tests
            .Select(test => MapListingItem(test, now, attemptsByTest.GetValueOrDefault(test.Id)))
            .Where(item => item.Status is TestStatus.Live or TestStatus.Scheduled)
            .OrderBy(item => item.Status == TestStatus.Live ? 0 : 1)
            .ThenBy(item => item.StartTimeUtc)
            .ToList();
    }

    public async Task<StudentAttemptSession> StartOrResumeAttemptAsync(Guid studentId, Guid testId)
    {
        EnsureNotEmpty(testId, "Test ID", nameof(testId));

        var student = await FindAuthorizedStudentAsync(studentId, "take tests");
        var test = await FindRequiredTestWithDetailsAsync(testId);
        var existing = await _attempts.FindByTestAndStudentAsync(testId, student.Id);

        if (existing is not null)
            return await ResumeOrAutoSubmitAsync(existing, test);

        return await StartNewAttemptAsync(student.Id, test);
    }

    public async Task SaveAnswerAsync(Guid studentId, SaveAnswerRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var student = await FindAuthorizedStudentAsync(studentId, "save answers");
        var attempt = await FindOwnedAttemptAsync(student.Id, request.AttemptId);
        attempt.EnsureInProgress();

        var test = await FindRequiredTestWithDetailsAsync(attempt.TestId);
        var deadline = test.Schedule.CalculateEffectiveDeadline(attempt.StartedAtUtc);
        var now = _clock.UtcNow;

        if (now > deadline)
        {
            await AutoSubmitAttemptAsync(attempt, test, deadline);
            throw new AttemptExpiredException(attempt.Id);
        }

        var question = FindRequiredQuestion(test, request.QuestionId);
        EnsureOptionBelongsToQuestion(question, request.SelectedOptionId);

        var isNew = attempt.Answers.All(a => a.QuestionId != request.QuestionId);
        var saved = attempt.SaveOrUpdateAnswer(request.QuestionId, request.SelectedOptionId, now);

        if (isNew)
            await _attempts.AddAnswerAsync(saved);
        else
            await _attempts.UpdateAnswerAsync(saved);
    }

    public async Task<AttemptSummary> SubmitAttemptAsync(Guid studentId, Guid attemptId)
    {
        var student = await FindAuthorizedStudentAsync(studentId, "submit attempts");
        var attempt = await FindOwnedAttemptAsync(student.Id, attemptId);
        attempt.EnsureInProgress();

        var test = await FindRequiredTestWithDetailsAsync(attempt.TestId);
        var deadline = test.Schedule.CalculateEffectiveDeadline(attempt.StartedAtUtc);
        var now = _clock.UtcNow;

        if (now > deadline)
        {
            await AutoSubmitAttemptAsync(attempt, test, deadline);
            return BuildSummary(attempt, test);
        }

        var finalScore = CalculateScore(test, attempt);
        attempt.SubmitManually(finalScore, now);
        await _attempts.UpdateAsync(attempt);

        await _audit.RecordUserActionAsync(
            student.Id,
            new AuditEvent("ATTEMPT_SUBMITTED", nameof(TestAttempt), attempt.Id, $"TestId: {test.Id}, Score: {finalScore}"));

        return BuildSummary(attempt, test);
    }

    public async Task<IReadOnlyList<AttemptSummary>> GetStudentAttemptsAsync(Guid studentId)
    {
        var student = await FindAuthorizedStudentAsync(studentId, "view attempt history");
        var (attempts, _) = await LoadAndSyncAttemptsAsync(student.Id);

        return attempts
            .OrderByDescending(a => a.StartedAtUtc)
            .Select(a => BuildSummary(a, a.Test))
            .ToList();
    }

    public async Task<int> AutoSubmitExpiredAttemptsAsync(Guid studentId)
    {
        var student = await FindAuthorizedStudentAsync(studentId, "sync expired attempts");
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
            new AuditEvent("ATTEMPT_STARTED", nameof(TestAttempt), attempt.Id, $"TestId: {test.Id}"));

        var deadline = test.Schedule.CalculateEffectiveDeadline(now);
        return BuildSession(attempt, test, deadline);
    }

    private async Task<StudentAttemptSession> ResumeOrAutoSubmitAsync(TestAttempt existing, Test test)
    {
        if (existing.Status != AttemptStatus.InProgress)
            throw new DuplicateAttemptException(test.Id, existing.StudentId);

        var deadline = test.Schedule.CalculateEffectiveDeadline(existing.StartedAtUtc);
        if (_clock.UtcNow > deadline)
            await AutoSubmitAttemptAsync(existing, test, deadline);

        return BuildSession(existing, test, deadline);
    }

    private async Task<(IReadOnlyList<TestAttempt> Attempts, int FinalizedCount)> LoadAndSyncAttemptsAsync(
        Guid studentId)
    {
        var attempts = await _attempts.GetByStudentIdAsync(studentId);
        var now = _clock.UtcNow;
        var finalizedCount = 0;

        foreach (var attempt in attempts.Where(a => a.Status == AttemptStatus.InProgress))
        {
            var deadline = attempt.Test.Schedule.CalculateEffectiveDeadline(attempt.StartedAtUtc);
            if (now <= deadline)
                continue;

            await AutoSubmitAttemptAsync(attempt, attempt.Test, deadline);
            finalizedCount++;
        }

        return (attempts, finalizedCount);
    }

    private async Task AutoSubmitAttemptAsync(TestAttempt attempt, Test test, DateTime effectiveDeadlineUtc)
    {
        var finalScore = CalculateScore(test, attempt);
        var submittedAtUtc = effectiveDeadlineUtc >= attempt.StartedAtUtc
            ? effectiveDeadlineUtc
            : _clock.UtcNow;

        attempt.AutoSubmit(finalScore, submittedAtUtc);
        await _attempts.UpdateAsync(attempt);

        await _audit.RecordUserActionAsync(
            attempt.StudentId,
            new AuditEvent("ATTEMPT_AUTO_SUBMITTED", nameof(TestAttempt), attempt.Id, $"TestId: {test.Id}, Score: {finalScore}"));
    }

    private async Task<User> FindAuthorizedStudentAsync(Guid studentId, string action)
    {
        EnsureNotEmpty(studentId, "Student ID", nameof(studentId));

        var user = await _users.FindByIdAsync(studentId)
            ?? throw new UserNotFoundException(studentId);

        if (!user.IsActive)
            throw new AccountDeactivatedException();

        if (user.Role != UserRole.Student)
            throw new UnauthorizedRoleException(user.Role, action);

        return user;
    }

    private async Task<Test> FindRequiredTestWithDetailsAsync(Guid testId)
    {
        return await _tests.FindByIdWithDetailsAsync(testId)
            ?? throw new TestNotFoundException(testId);
    }

    private async Task<TestAttempt> FindOwnedAttemptAsync(Guid studentId, Guid attemptId)
    {
        EnsureNotEmpty(attemptId, "Attempt ID", nameof(attemptId));

        var attempt = await _attempts.FindByIdWithAnswersAsync(attemptId)
            ?? throw new AttemptNotFoundException(attemptId);

        attempt.EnsureOwnedBy(studentId);
        return attempt;
    }

    private static Question FindRequiredQuestion(Test test, Guid questionId)
    {
        return test.Questions.FirstOrDefault(q => q.Id == questionId)
            ?? throw new QuestionNotFoundException(questionId);
    }

    private static void EnsureOptionBelongsToQuestion(Question question, Guid? selectedOptionId)
    {
        if (!selectedOptionId.HasValue)
            return;

        var exists = question.Options.Any(o => o.Id == selectedOptionId.Value);
        if (!exists)
            throw new InvalidOptionException(selectedOptionId.Value, question.Id);
    }

    private static decimal CalculateScore(Test test, TestAttempt attempt)
    {
        var selectedByQuestion = attempt.Answers
            .Where(a => a.SelectedOptionId.HasValue)
            .ToDictionary(a => a.QuestionId, a => a.SelectedOptionId!.Value);

        decimal score = 0m;
        foreach (var question in test.Questions)
        {
            if (!selectedByQuestion.TryGetValue(question.Id, out var selectedOptionId))
                continue;

            if (question.Options.Any(o => o.Id == selectedOptionId && o.IsCorrect))
                score += question.Points;
        }

        return score;
    }

    private static StudentTestListingItem MapListingItem(Test test, DateTime nowUtc, TestAttempt? attempt)
    {
        var totalPoints = test.Questions.Sum(q => q.Points);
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
            totalPoints,
            attempt?.Status,
            attemptScore,
            attempt?.Id);
    }

    private static StudentAttemptSession BuildSession(TestAttempt attempt, Test test, DateTime effectiveDeadlineUtc)
    {
        var selectedByQuestion = attempt.Answers
            .ToDictionary(a => a.QuestionId, a => a.SelectedOptionId);

        var questions = test.Questions
            .OrderBy(q => q.Id)
            .Select(q => new StudentQuestionView(
                q.Id,
                q.Topic?.Name ?? "General",
                q.QuestionText,
                q.Points,
                q.Options
                    .OrderBy(o => o.Id)
                    .Select(o => new StudentOptionView(o.Id, o.OptionText))
                    .ToList(),
                selectedByQuestion.GetValueOrDefault(q.Id)))
            .ToList();

        return new StudentAttemptSession(
            attempt,
            test.Title,
            effectiveDeadlineUtc,
            test.Questions.Sum(q => q.Points),
            questions);
    }

    private static AttemptSummary BuildSummary(TestAttempt attempt, Test test)
    {
        var answeredCount = attempt.Answers.Count(a => a.SelectedOptionId.HasValue);

        return new AttemptSummary(
            attempt.Id,
            test.Id,
            test.Title,
            attempt.Status,
            attempt.Score,
            test.Questions.Sum(q => q.Points),
            attempt.StartedAtUtc,
            attempt.SubmittedAtUtc,
            answeredCount,
            test.Questions.Count);
    }

    private static void EnsureNotEmpty(Guid id, string label, string paramName)
    {
        if (id == Guid.Empty)
            throw new ArgumentException($"{label} cannot be empty.", paramName);
    }
}