using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Services;
using Quizzer.Core.ValueObjects;
using Quizzer.Tests.TestDoubles;

namespace Quizzer.Tests.Services;

public sealed class ResultServiceTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 24, 8, 0, 0, DateTimeKind.Utc);

    private readonly InMemoryTestRepository _tests = new();
    private readonly InMemoryUserRepository _users = new();
    private readonly InMemoryTestAttemptRepository _attempts;
    private readonly SpyAuditService _audit = new();
    private readonly FakeClock _clock = new(NowUtc);
    private readonly StudentTestService _studentService;
    private readonly ResultService _resultService;

    public ResultServiceTests()
    {
        _attempts = new InMemoryTestAttemptRepository(_tests, _users);
        _studentService = new StudentTestService(_tests, _attempts, _users, _audit, _clock);
        _resultService = new ResultService(_tests, _attempts, _users, _audit, _clock);
    }

    [Fact]
    public async Task GetStudentAttemptResultAsync_WhileTestIsLive_HidesCorrectAnswersAndReview()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var (test, csharpQuestion, _) = await SeedTwoTopicTestAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var session = await _studentService.StartOrResumeAttemptAsync(student.Id, test.Id);
        await SaveCorrectAnswerAsync(student, session, csharpQuestion);
        await _studentService.SubmitAttemptAsync(student.Id, session.Attempt.Id);

        var result = await _resultService.GetStudentAttemptResultAsync(student.Id, session.Attempt.Id);

        Assert.False(result.AreAnswersRevealed);
        Assert.Null(result.Review);
        Assert.Equal(2m, result.Summary.Score);
        Assert.Equal(40m, result.Percentage);
        Assert.Equal(NowUtc.AddHours(2), result.AnswersUnlockAtUtc);
    }

    [Fact]
    public async Task GetStudentAttemptResultAsync_AfterTestEnds_ReturnsFullBreakdownAndTopicAccuracy()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var (test, csharpQuestion, _) = await SeedTwoTopicTestAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var session = await _studentService.StartOrResumeAttemptAsync(student.Id, test.Id);
        await SaveCorrectAnswerAsync(student, session, csharpQuestion);
        await _studentService.SubmitAttemptAsync(student.Id, session.Attempt.Id);

        // Advance past EndTimeUtc (NowUtc + 2h).
        _clock.AdvanceBy(TimeSpan.FromHours(2));
        var result = await _resultService.GetStudentAttemptResultAsync(student.Id, session.Attempt.Id);

        Assert.True(result.AreAnswersRevealed);
        Assert.NotNull(result.Review);
        Assert.Equal(1, result.Review.CorrectCount);
        Assert.Equal(0, result.Review.IncorrectCount);
        Assert.Equal(1, result.Review.SkippedCount);
        Assert.Equal("SQL", result.Review.TopicBreakdown[0].TopicName);
        Assert.Equal(0m, result.Review.TopicBreakdown[0].AccuracyPercentage);
        Assert.Equal("C#", result.Review.TopicBreakdown[1].TopicName);
        Assert.Equal(100m, result.Review.TopicBreakdown[1].AccuracyPercentage);
    }

    [Fact]
    public async Task GetStudentAttemptResultAsync_InProgressWithinDeadline_ThrowsResultNotAvailableException()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var (test, _, _) = await SeedTwoTopicTestAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var session = await _studentService.StartOrResumeAttemptAsync(student.Id, test.Id);

        await Assert.ThrowsAsync<ResultNotAvailableException>(() =>
            _resultService.GetStudentAttemptResultAsync(student.Id, session.Attempt.Id));
    }

    [Fact]
    public async Task GetStudentAttemptResultAsync_OverdueAttempt_AutoSubmitsAndReturnsResult()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var (test, csharpQuestion, _) = await SeedTwoTopicTestAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var session = await _studentService.StartOrResumeAttemptAsync(student.Id, test.Id);
        await SaveCorrectAnswerAsync(student, session, csharpQuestion);

        _clock.AdvanceBy(TimeSpan.FromMinutes(35));
        var result = await _resultService.GetStudentAttemptResultAsync(student.Id, session.Attempt.Id);

        Assert.Equal(AttemptStatus.AutoSubmitted, result.Summary.Status);
        Assert.Equal(2m, result.Summary.Score);
    }

    [Fact]
    public async Task GetStudentAttemptResultAsync_ByDifferentStudent_ThrowsUnauthorizedAttemptAccessException()
    {
        var (teacher, student1) = await SeedTeacherAndStudentAsync();
        var student2 = await TestDataFactory.SeedUserAsync(_users, "Student Two", "s2@quizzer.com", UserRole.Student, _clock.UtcNow);
        var (test, _, _) = await SeedTwoTopicTestAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var session = await _studentService.StartOrResumeAttemptAsync(student1.Id, test.Id);
        await _studentService.SubmitAttemptAsync(student1.Id, session.Attempt.Id);

        await Assert.ThrowsAsync<UnauthorizedAttemptAccessException>(() =>
            _resultService.GetStudentAttemptResultAsync(student2.Id, session.Attempt.Id));
    }

    [Fact]
    public async Task GetCompletedTestsForLeaderboardAsync_ReturnsOnlyEndedTestsAndSyncsOverdueAttempt()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var (test, csharpQuestion, _) = await SeedTwoTopicTestAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var session = await _studentService.StartOrResumeAttemptAsync(student.Id, test.Id);
        await SaveCorrectAnswerAsync(student, session, csharpQuestion);

        Assert.Empty(await _resultService.GetCompletedTestsForLeaderboardAsync(student.Id));

        _clock.AdvanceBy(TimeSpan.FromHours(2));
        var completed = await _resultService.GetCompletedTestsForLeaderboardAsync(student.Id);

        var item = Assert.Single(completed);
        Assert.Equal(AttemptStatus.AutoSubmitted, item.StudentAttemptStatus);
        Assert.Equal(2m, item.StudentScore);
    }

    [Fact]
    public async Task GetLeaderboardAsync_StudentBeforeTestEnds_ThrowsLeaderboardLockedException()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var (test, _, _) = await SeedTwoTopicTestAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        await Assert.ThrowsAsync<LeaderboardLockedException>(() =>
            _resultService.GetLeaderboardAsync(student.Id, test.Id));
    }

    [Fact]
    public async Task GetLeaderboardAsync_AfterTestEnds_RanksByScoreDescThenSubmissionTimeAsc()
    {
        var (teacher, student1) = await SeedTeacherAndStudentAsync();
        var student2 = await TestDataFactory.SeedUserAsync(_users, "Bob", "bob@quizzer.com", UserRole.Student, _clock.UtcNow);
        var student3 = await TestDataFactory.SeedUserAsync(_users, "Carol", "carol@quizzer.com", UserRole.Student, _clock.UtcNow);
        var (test, csharpQuestion, sqlQuestion) = await SeedTwoTopicTestAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        // student1 scores 2, submits at +5m
        var attempt1 = await _studentService.StartOrResumeAttemptAsync(student1.Id, test.Id);
        await SaveCorrectAnswerAsync(student1, attempt1, csharpQuestion);
        _clock.AdvanceBy(TimeSpan.FromMinutes(5));
        await _studentService.SubmitAttemptAsync(student1.Id, attempt1.Attempt.Id);

        // student2 scores 5, submits at +10m
        var attempt2 = await _studentService.StartOrResumeAttemptAsync(student2.Id, test.Id);
        await SaveCorrectAnswerAsync(student2, attempt2, csharpQuestion);
        await SaveCorrectAnswerAsync(student2, attempt2, sqlQuestion);
        _clock.AdvanceBy(TimeSpan.FromMinutes(5));
        await _studentService.SubmitAttemptAsync(student2.Id, attempt2.Attempt.Id);

        // student3 also scores 2, submits later at +12m
        var attempt3 = await _studentService.StartOrResumeAttemptAsync(student3.Id, test.Id);
        await SaveCorrectAnswerAsync(student3, attempt3, csharpQuestion);
        _clock.AdvanceBy(TimeSpan.FromMinutes(2));
        await _studentService.SubmitAttemptAsync(student3.Id, attempt3.Attempt.Id);

        _clock.AdvanceBy(TimeSpan.FromHours(2));
        var leaderboard = await _resultService.GetLeaderboardAsync(student1.Id, test.Id);

        Assert.Equal(3, leaderboard.Entries.Count);
        Assert.Equal("Bob", leaderboard.Entries[0].StudentName);
        Assert.Equal(1, leaderboard.Entries[0].Rank);
        Assert.Equal("Student One", leaderboard.Entries[1].StudentName);
        Assert.Equal(2, leaderboard.Entries[1].Rank);
        Assert.Equal("Carol", leaderboard.Entries[2].StudentName);
        Assert.Equal(3, leaderboard.Entries[2].Rank);
    }

    [Fact]
    public async Task GetLeaderboardAsync_ExactScoreAndSubmissionTimeTie_SharesRank()
    {
        var (teacher, student1) = await SeedTeacherAndStudentAsync();
        var student2 = await TestDataFactory.SeedUserAsync(_users, "Bob", "bob@quizzer.com", UserRole.Student, _clock.UtcNow);
        var (test, csharpQuestion, _) = await SeedTwoTopicTestAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var attempt1 = await _studentService.StartOrResumeAttemptAsync(student1.Id, test.Id);
        var attempt2 = await _studentService.StartOrResumeAttemptAsync(student2.Id, test.Id);
        await SaveCorrectAnswerAsync(student1, attempt1, csharpQuestion);
        await SaveCorrectAnswerAsync(student2, attempt2, csharpQuestion);

        _clock.AdvanceBy(TimeSpan.FromMinutes(5));
        await _studentService.SubmitAttemptAsync(student1.Id, attempt1.Attempt.Id);
        await _studentService.SubmitAttemptAsync(student2.Id, attempt2.Attempt.Id);

        _clock.AdvanceBy(TimeSpan.FromHours(2));
        var leaderboard = await _resultService.GetLeaderboardAsync(student1.Id, test.Id);

        Assert.Equal(1, leaderboard.Entries[0].Rank);
        Assert.Equal(1, leaderboard.Entries[1].Rank);
    }

    [Fact]
    public async Task GetLeaderboardAsync_SyncsOverdueInProgressAttemptIntoRankings()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var (test, csharpQuestion, _) = await SeedTwoTopicTestAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var session = await _studentService.StartOrResumeAttemptAsync(student.Id, test.Id);
        await SaveCorrectAnswerAsync(student, session, csharpQuestion);

        // Never submitted manually; move past window end.
        _clock.AdvanceBy(TimeSpan.FromHours(2));
        var leaderboard = await _resultService.GetLeaderboardAsync(student.Id, test.Id);

        var entry = Assert.Single(leaderboard.Entries);
        Assert.Equal(AttemptStatus.AutoSubmitted, entry.Status);
        Assert.Equal(2m, entry.Score);
    }

    [Fact]
    public async Task GetLeaderboardAsync_TeacherOwnerDuringLiveTest_Succeeds()
    {
        var (teacher, _) = await SeedTeacherAndStudentAsync();
        var (test, _, _) = await SeedTwoTopicTestAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var leaderboard = await _resultService.GetLeaderboardAsync(teacher.Id, test.Id);

        Assert.Equal(TestStatus.Live, leaderboard.Status);
        Assert.Empty(leaderboard.Entries);
    }

    [Fact]
    public async Task GetLeaderboardAsync_DifferentTeacher_ThrowsUnauthorizedTestAccessException()
    {
        var (owner, _) = await SeedTeacherAndStudentAsync();
        var otherTeacher = await TestDataFactory.SeedUserAsync(_users, "Other Teacher", "other@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var (test, _, _) = await SeedTwoTopicTestAsync(owner);

        await Assert.ThrowsAsync<UnauthorizedTestAccessException>(() =>
            _resultService.GetLeaderboardAsync(otherTeacher.Id, test.Id));
    }

    [Fact]
    public async Task GetLeaderboardAsync_DeactivatedActor_ThrowsAccountDeactivatedException()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var (test, _, _) = await SeedTwoTopicTestAsync(teacher);
        student.Deactivate();

        await Assert.ThrowsAsync<AccountDeactivatedException>(() =>
            _resultService.GetLeaderboardAsync(student.Id, test.Id));
    }

    [Fact]
    public async Task GetTeacherTestReportAsync_ComputesStatsAndSortsWeakestTopicFirst()
    {
        var (teacher, student1) = await SeedTeacherAndStudentAsync();
        var student2 = await TestDataFactory.SeedUserAsync(_users, "Bob", "bob@quizzer.com", UserRole.Student, _clock.UtcNow);
        var (test, csharpQuestion, sqlQuestion) = await SeedTwoTopicTestAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        // student1 gets both right (5 pts).
        var attempt1 = await _studentService.StartOrResumeAttemptAsync(student1.Id, test.Id);
        await SaveCorrectAnswerAsync(student1, attempt1, csharpQuestion);
        await SaveCorrectAnswerAsync(student1, attempt1, sqlQuestion);
        _clock.AdvanceBy(TimeSpan.FromMinutes(10));
        await _studentService.SubmitAttemptAsync(student1.Id, attempt1.Attempt.Id);

        // student2 gets C# right and skips SQL (2 pts).
        var attempt2 = await _studentService.StartOrResumeAttemptAsync(student2.Id, test.Id);
        await SaveCorrectAnswerAsync(student2, attempt2, csharpQuestion);
        _clock.AdvanceBy(TimeSpan.FromMinutes(6));
        await _studentService.SubmitAttemptAsync(student2.Id, attempt2.Attempt.Id);

        var report = await _resultService.GetTeacherTestReportAsync(teacher.Id, test.Id);

        Assert.Equal(2, report.Counts.TotalAttempts);
        Assert.Equal(2, report.Counts.SubmittedCount);
        Assert.NotNull(report.ScoreStats);
        Assert.Equal(3.5m, report.ScoreStats.AverageScore);
        Assert.Equal(70m, report.ScoreStats.AveragePercentage);
        Assert.Equal(5m, report.ScoreStats.HighestScore);
        Assert.Equal(2m, report.ScoreStats.LowestScore);

        Assert.Equal("SQL", report.TopicAccuracies[0].TopicName);
        Assert.Equal(50m, report.TopicAccuracies[0].AccuracyPercentage);
        Assert.Equal(1, report.TopicAccuracies[0].SkippedCount);
        Assert.Equal("C#", report.TopicAccuracies[1].TopicName);
        Assert.Equal(100m, report.TopicAccuracies[1].AccuracyPercentage);
    }

    [Fact]
    public async Task GetTeacherTestReportAsync_ZeroFinalizedAttempts_ReturnsNullScoreStats()
    {
        var (teacher, _) = await SeedTeacherAndStudentAsync();
        var (test, _, _) = await SeedTwoTopicTestAsync(teacher);

        var report = await _resultService.GetTeacherTestReportAsync(teacher.Id, test.Id);

        Assert.Null(report.ScoreStats);
        Assert.Equal(0, report.Counts.TotalAttempts);
        Assert.All(report.TopicAccuracies, topicAccuracy => Assert.Equal(0m, topicAccuracy.AccuracyPercentage));
    }

    [Fact]
    public async Task GetTeacherTestReportAsync_ByAdminDuringLiveTest_Succeeds()
    {
        var (teacher, _) = await SeedTeacherAndStudentAsync();
        var admin = await TestDataFactory.SeedUserAsync(_users, "Admin", "admin@quizzer.com", UserRole.Admin, _clock.UtcNow);
        var (test, _, _) = await SeedTwoTopicTestAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var report = await _resultService.GetTeacherTestReportAsync(admin.Id, test.Id);

        Assert.Equal(TestStatus.Live, report.Status);
    }

    private Task SaveCorrectAnswerAsync(User student, StudentAttemptSession session, Question question)
    {
        var correctOptionId = question.Options.First(option => option.IsCorrect).Id;
        return _studentService.SaveAnswerAsync(
            student.Id,
            new SaveAnswerRequest(session.Attempt.Id, question.Id, correctOptionId));
    }

    private async Task<(User Teacher, User Student)> SeedTeacherAndStudentAsync()
    {
        var teacher = await TestDataFactory.SeedUserAsync(_users, "Teacher One", "t@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var student = await TestDataFactory.SeedUserAsync(_users, "Student One", "s1@quizzer.com", UserRole.Student, _clock.UtcNow);
        return (teacher, student);
    }

    private async Task<(Test Test, Question CSharpQuestion, Question SqlQuestion)> SeedTwoTopicTestAsync(User teacher)
    {
        var csharp = new Topic("C#", _clock.UtcNow);
        var sql = new Topic("SQL", _clock.UtcNow);
        var test = TestDataFactory.CreateScheduledTest(teacher.Id, "Backend Assessment", NowUtc);

        var csharpQuestion = TestDataFactory.CreateManualQuestion(test.Id, csharp.Id, "C# question?", 2m, "Correct C#", "Wrong C#");
        NavigationHydrator.Set(csharpQuestion, nameof(Question.Topic), csharp);

        var sqlQuestion = TestDataFactory.CreateManualQuestion(test.Id, sql.Id, "SQL question?", 3m, "Correct SQL", "Wrong SQL");
        NavigationHydrator.Set(sqlQuestion, nameof(Question.Topic), sql);

        test.AddQuestion(csharpQuestion, teacher, _clock.UtcNow);
        test.AddQuestion(sqlQuestion, teacher, _clock.UtcNow);
        await _tests.AddAsync(test);
        return (test, csharpQuestion, sqlQuestion);
    }
}