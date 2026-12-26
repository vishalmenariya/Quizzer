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
        var (test, qCsharp, qSql) = await SeedTwoTopicTestAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var session = await _studentService.StartOrResumeAttemptAsync(student.Id, test.Id);
        await _studentService.SaveAnswerAsync(
            student.Id,
            new SaveAnswerRequest(session.Attempt.Id, qCsharp.Id, qCsharp.Options.First(o => o.IsCorrect).Id));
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
        var (test, qCsharp, _) = await SeedTwoTopicTestAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var session = await _studentService.StartOrResumeAttemptAsync(student.Id, test.Id);
        await _studentService.SaveAnswerAsync(
            student.Id,
            new SaveAnswerRequest(session.Attempt.Id, qCsharp.Id, qCsharp.Options.First(o => o.IsCorrect).Id));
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
        var (test, qCsharp, _) = await SeedTwoTopicTestAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var session = await _studentService.StartOrResumeAttemptAsync(student.Id, test.Id);
        await _studentService.SaveAnswerAsync(
            student.Id,
            new SaveAnswerRequest(session.Attempt.Id, qCsharp.Id, qCsharp.Options.First(o => o.IsCorrect).Id));

        _clock.AdvanceBy(TimeSpan.FromMinutes(35));
        var result = await _resultService.GetStudentAttemptResultAsync(student.Id, session.Attempt.Id);

        Assert.Equal(AttemptStatus.AutoSubmitted, result.Summary.Status);
        Assert.Equal(2m, result.Summary.Score);
    }

    [Fact]
    public async Task GetStudentAttemptResultAsync_ByDifferentStudent_ThrowsUnauthorizedAttemptAccessException()
    {
        var (teacher, student1) = await SeedTeacherAndStudentAsync();
        var student2 = await SeedUserAsync("Student Two", "s2@quizzer.com", UserRole.Student);
        var (test, _, _) = await SeedTwoTopicTestAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var session = await _studentService.StartOrResumeAttemptAsync(student1.Id, test.Id);
        await _studentService.SubmitAttemptAsync(student1.Id, session.Attempt.Id);

        await Assert.ThrowsAsync<UnauthorizedAttemptAccessException>(() =>
            _resultService.GetStudentAttemptResultAsync(student2.Id, session.Attempt.Id));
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
        var (teacher, s1) = await SeedTeacherAndStudentAsync();
        var s2 = await SeedUserAsync("Bob", "bob@quizzer.com", UserRole.Student);
        var s3 = await SeedUserAsync("Carol", "carol@quizzer.com", UserRole.Student);
        var (test, qCsharp, qSql) = await SeedTwoTopicTestAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        // s1 scores 2, submits at +5m
        var a1 = await _studentService.StartOrResumeAttemptAsync(s1.Id, test.Id);
        await _studentService.SaveAnswerAsync(s1.Id, new SaveAnswerRequest(a1.Attempt.Id, qCsharp.Id, qCsharp.Options.First(o => o.IsCorrect).Id));
        _clock.AdvanceBy(TimeSpan.FromMinutes(5));
        await _studentService.SubmitAttemptAsync(s1.Id, a1.Attempt.Id);

        // s2 scores 5, submits at +10m
        var a2 = await _studentService.StartOrResumeAttemptAsync(s2.Id, test.Id);
        await _studentService.SaveAnswerAsync(s2.Id, new SaveAnswerRequest(a2.Attempt.Id, qCsharp.Id, qCsharp.Options.First(o => o.IsCorrect).Id));
        await _studentService.SaveAnswerAsync(s2.Id, new SaveAnswerRequest(a2.Attempt.Id, qSql.Id, qSql.Options.First(o => o.IsCorrect).Id));
        _clock.AdvanceBy(TimeSpan.FromMinutes(5));
        await _studentService.SubmitAttemptAsync(s2.Id, a2.Attempt.Id);

        // s3 also scores 2, submits later at +12m
        var a3 = await _studentService.StartOrResumeAttemptAsync(s3.Id, test.Id);
        await _studentService.SaveAnswerAsync(s3.Id, new SaveAnswerRequest(a3.Attempt.Id, qCsharp.Id, qCsharp.Options.First(o => o.IsCorrect).Id));
        _clock.AdvanceBy(TimeSpan.FromMinutes(2));
        await _studentService.SubmitAttemptAsync(s3.Id, a3.Attempt.Id);

        _clock.AdvanceBy(TimeSpan.FromHours(2));
        var leaderboard = await _resultService.GetLeaderboardAsync(s1.Id, test.Id);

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
        var (teacher, s1) = await SeedTeacherAndStudentAsync();
        var s2 = await SeedUserAsync("Bob", "bob@quizzer.com", UserRole.Student);
        var (test, qCsharp, _) = await SeedTwoTopicTestAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var a1 = await _studentService.StartOrResumeAttemptAsync(s1.Id, test.Id);
        var a2 = await _studentService.StartOrResumeAttemptAsync(s2.Id, test.Id);
        await _studentService.SaveAnswerAsync(s1.Id, new SaveAnswerRequest(a1.Attempt.Id, qCsharp.Id, qCsharp.Options.First(o => o.IsCorrect).Id));
        await _studentService.SaveAnswerAsync(s2.Id, new SaveAnswerRequest(a2.Attempt.Id, qCsharp.Id, qCsharp.Options.First(o => o.IsCorrect).Id));

        _clock.AdvanceBy(TimeSpan.FromMinutes(5));
        await _studentService.SubmitAttemptAsync(s1.Id, a1.Attempt.Id);
        await _studentService.SubmitAttemptAsync(s2.Id, a2.Attempt.Id);

        _clock.AdvanceBy(TimeSpan.FromHours(2));
        var leaderboard = await _resultService.GetLeaderboardAsync(s1.Id, test.Id);

        Assert.Equal(1, leaderboard.Entries[0].Rank);
        Assert.Equal(1, leaderboard.Entries[1].Rank);
    }

    [Fact]
    public async Task GetLeaderboardAsync_SyncsOverdueInProgressAttemptIntoRankings()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var (test, qCsharp, _) = await SeedTwoTopicTestAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var session = await _studentService.StartOrResumeAttemptAsync(student.Id, test.Id);
        await _studentService.SaveAnswerAsync(
            student.Id,
            new SaveAnswerRequest(session.Attempt.Id, qCsharp.Id, qCsharp.Options.First(o => o.IsCorrect).Id));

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
        var otherTeacher = await SeedUserAsync("Other Teacher", "other@quizzer.com", UserRole.Teacher);
        var (test, _, _) = await SeedTwoTopicTestAsync(owner);

        await Assert.ThrowsAsync<UnauthorizedTestAccessException>(() =>
            _resultService.GetLeaderboardAsync(otherTeacher.Id, test.Id));
    }

    [Fact]
    public async Task GetTeacherTestReportAsync_ComputesStatsAndSortsWeakestTopicFirst()
    {
        var (teacher, s1) = await SeedTeacherAndStudentAsync();
        var s2 = await SeedUserAsync("Bob", "bob@quizzer.com", UserRole.Student);
        var (test, qCsharp, qSql) = await SeedTwoTopicTestAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        // s1 gets both right (5 pts).
        var a1 = await _studentService.StartOrResumeAttemptAsync(s1.Id, test.Id);
        await _studentService.SaveAnswerAsync(s1.Id, new SaveAnswerRequest(a1.Attempt.Id, qCsharp.Id, qCsharp.Options.First(o => o.IsCorrect).Id));
        await _studentService.SaveAnswerAsync(s1.Id, new SaveAnswerRequest(a1.Attempt.Id, qSql.Id, qSql.Options.First(o => o.IsCorrect).Id));
        _clock.AdvanceBy(TimeSpan.FromMinutes(10));
        await _studentService.SubmitAttemptAsync(s1.Id, a1.Attempt.Id);

        // s2 gets C# right and skips SQL (2 pts).
        var a2 = await _studentService.StartOrResumeAttemptAsync(s2.Id, test.Id);
        await _studentService.SaveAnswerAsync(s2.Id, new SaveAnswerRequest(a2.Attempt.Id, qCsharp.Id, qCsharp.Options.First(o => o.IsCorrect).Id));
        _clock.AdvanceBy(TimeSpan.FromMinutes(6));
        await _studentService.SubmitAttemptAsync(s2.Id, a2.Attempt.Id);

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
        Assert.All(report.TopicAccuracies, t => Assert.Equal(0m, t.AccuracyPercentage));
    }

    private async Task<(User Teacher, User Student)> SeedTeacherAndStudentAsync()
    {
        var teacher = await SeedUserAsync("Teacher One", "t@quizzer.com", UserRole.Teacher);
        var student = await SeedUserAsync("Student One", "s1@quizzer.com", UserRole.Student);
        return (teacher, student);
    }

    private async Task<User> SeedUserAsync(string name, string email, UserRole role)
    {
        var user = new User(new UserRegistration(name, email, "HASH:Pass@1", role), _clock.UtcNow);
        await _users.AddAsync(user);
        return user;
    }

    private async Task<(Test Test, Question CSharpQuestion, Question SqlQuestion)> SeedTwoTopicTestAsync(User teacher)
    {
        var csharp = new Topic("C#", _clock.UtcNow);
        var sql = new Topic("SQL", _clock.UtcNow);
        var schedule = new TestSchedule(new TimeWindow(NowUtc.AddHours(1), NowUtc.AddHours(2)), 30, _clock.UtcNow);
        var test = new Test(new TestMetadata("Backend Assessment"), teacher.Id, schedule, _clock.UtcNow);

        var qCsharp = Question.CreateManual(test.Id, new QuestionDetails(csharp.Id, "C# question?", 2m));
        qCsharp.AddOption(Option.CreateCorrect(qCsharp.Id, "Correct C#"));
        qCsharp.AddOption(Option.CreateIncorrect(qCsharp.Id, "Wrong C#"));
        SetTopicNavigation(qCsharp, csharp);

        var qSql = Question.CreateManual(test.Id, new QuestionDetails(sql.Id, "SQL question?", 3m));
        qSql.AddOption(Option.CreateCorrect(qSql.Id, "Correct SQL"));
        qSql.AddOption(Option.CreateIncorrect(qSql.Id, "Wrong SQL"));
        SetTopicNavigation(qSql, sql);

        test.AddQuestion(qCsharp, teacher, _clock.UtcNow);
        test.AddQuestion(qSql, teacher, _clock.UtcNow);
        await _tests.AddAsync(test);
        return (test, qCsharp, qSql);
    }

    private static void SetTopicNavigation(Question question, Topic topic)
    {
        typeof(Question).GetProperty(nameof(Question.Topic))!.SetValue(question, topic);
    }

    [Fact]
    public async Task GetTeacherTestReportAsync_ByAdminDuringLiveTest_Succeeds()
    {
        var (teacher, _) = await SeedTeacherAndStudentAsync();
        var admin = await SeedUserAsync("Admin", "admin@quizzer.com", UserRole.Admin);
        var (test, _, _) = await SeedTwoTopicTestAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var report = await _resultService.GetTeacherTestReportAsync(admin.Id, test.Id);

        Assert.Equal(TestStatus.Live, report.Status);
    }

    [Fact]
    public async Task GetCompletedTestsForLeaderboardAsync_ReturnsOnlyEndedTestsAndSyncsOverdueAttempt()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var (test, qCsharp, _) = await SeedTwoTopicTestAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var session = await _studentService.StartOrResumeAttemptAsync(student.Id, test.Id);
        await _studentService.SaveAnswerAsync(
            student.Id,
            new SaveAnswerRequest(session.Attempt.Id, qCsharp.Id, qCsharp.Options.First(o => o.IsCorrect).Id));

        Assert.Empty(await _resultService.GetCompletedTestsForLeaderboardAsync(student.Id));

        _clock.AdvanceBy(TimeSpan.FromHours(2));
        var completed = await _resultService.GetCompletedTestsForLeaderboardAsync(student.Id);

        var item = Assert.Single(completed);
        Assert.Equal(AttemptStatus.AutoSubmitted, item.StudentAttemptStatus);
        Assert.Equal(2m, item.StudentScore);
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
}