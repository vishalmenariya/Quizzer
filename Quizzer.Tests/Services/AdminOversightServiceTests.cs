using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Services;
using Quizzer.Core.ValueObjects;
using Quizzer.Tests.TestDoubles;

namespace Quizzer.Tests.Services;

public sealed class AdminOversightServiceTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 25, 8, 0, 0, DateTimeKind.Utc);

    private readonly InMemoryUserRepository _users = new();
    private readonly InMemoryTestRepository _tests;
    private readonly InMemoryAuditLogRepository _auditLogs;
    private readonly FakeClock _clock = new(NowUtc);
    private readonly AdminOversightService _service;

    public AdminOversightServiceTests()
    {
        _tests = new InMemoryTestRepository(_users);
        _auditLogs = new InMemoryAuditLogRepository(_users);
        _service = new AdminOversightService(_users, _tests, _auditLogs, _clock);
    }

    [Fact]
    public async Task GetAllTestsAsync_IncludesTestsAcrossTeachersWithCreatorNames()
    {
        var admin = await TestDataFactory.SeedUserAsync(_users, "Admin", "admin@quizzer.com", UserRole.Admin, _clock.UtcNow);
        var teacher1 = await TestDataFactory.SeedUserAsync(_users, "Alice", "alice@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var teacher2 = await TestDataFactory.SeedUserAsync(_users, "Bob", "bob@quizzer.com", UserRole.Teacher, _clock.UtcNow);

        var csharpTest = TestDataFactory.CreateScheduledTest(teacher1.Id, "C# Test", NowUtc);
        var sqlTest = TestDataFactory.CreateScheduledTest(
            teacher2.Id,
            "SQL Test",
            NowUtc,
            schedule: TestDataFactory.CreateFutureSchedule(NowUtc, startInHours: 3));
        sqlTest.Archive(teacher2, NowUtc);

        await _tests.AddAsync(csharpTest);
        await _tests.AddAsync(sqlTest);

        var results = await _service.GetAllTestsAsync(admin.Id);

        Assert.Equal(2, results.Count);
        Assert.Contains(results, testListing => testListing.Title == "C# Test" && testListing.TeacherName == "Alice" && !testListing.IsArchived);
        Assert.Contains(results, testListing => testListing.Title == "SQL Test" && testListing.TeacherName == "Bob" && testListing.IsArchived);
    }

    [Fact]
    public async Task GetAllTestsAsync_ByStudent_ThrowsUnauthorizedRoleException()
    {
        var student = await TestDataFactory.SeedUserAsync(_users, "Student", "s@quizzer.com", UserRole.Student, _clock.UtcNow);

        await Assert.ThrowsAsync<UnauthorizedRoleException>(() =>
            _service.GetAllTestsAsync(student.Id));
    }

    [Fact]
    public async Task GetAllTestsAsync_DeactivatedAdmin_ThrowsAccountDeactivatedException()
    {
        var admin = await TestDataFactory.SeedUserAsync(_users, "Admin", "admin@quizzer.com", UserRole.Admin, _clock.UtcNow);
        admin.Deactivate();

        await Assert.ThrowsAsync<AccountDeactivatedException>(() =>
            _service.GetAllTestsAsync(admin.Id));
    }

    [Fact]
    public async Task GetRecentAuditLogsAsync_OrdersNewestFirstAndFormatsActorLabels()
    {
        var admin = await TestDataFactory.SeedUserAsync(_users, "Admin", "admin@quizzer.com", UserRole.Admin, _clock.UtcNow);
        await _auditLogs.AddAsync(AuditLog.ForSystem(
            new AuditEvent(AuditActions.AttemptAutoSubmitted, nameof(TestAttempt), Guid.NewGuid()),
            NowUtc.AddMinutes(-10)));
        await _auditLogs.AddAsync(AuditLog.ForUser(
            admin.Id,
            new AuditEvent(AuditActions.UserRoleChanged, nameof(User), Guid.NewGuid(), "Student -> Teacher"),
            NowUtc.AddMinutes(-2)));

        var logs = await _service.GetRecentAuditLogsAsync(admin.Id, 10);

        Assert.Equal(2, logs.Count);
        Assert.Equal(AuditActions.UserRoleChanged, logs[0].Action);
        Assert.Equal("Admin (admin@quizzer.com)", logs[0].ActorLabel);
        Assert.Equal("SYSTEM", logs[1].ActorLabel);
    }

    [Fact]
    public async Task QueryAuditLogsAsync_FiltersByActorActionAndDateWindow()
    {
        var admin = await TestDataFactory.SeedUserAsync(_users, "Admin", "admin@quizzer.com", UserRole.Admin, _clock.UtcNow);
        var teacher = await TestDataFactory.SeedUserAsync(_users, "Teacher", "t@quizzer.com", UserRole.Teacher, _clock.UtcNow);

        await _auditLogs.AddAsync(AuditLog.ForUser(
            teacher.Id,
            new AuditEvent(AuditActions.TestCreated, nameof(Test), Guid.NewGuid()),
            NowUtc.AddHours(-5)));
        await _auditLogs.AddAsync(AuditLog.ForUser(
            teacher.Id,
            new AuditEvent(AuditActions.TestCreated, nameof(Test), Guid.NewGuid()),
            NowUtc.AddHours(-1)));
        await _auditLogs.AddAsync(AuditLog.ForUser(
            admin.Id,
            new AuditEvent(AuditActions.UserActivated, nameof(User), Guid.NewGuid()),
            NowUtc.AddHours(-1)));

        var filter = new AuditLogFilter
        {
            ActorId = teacher.Id,
            Action = AuditActions.TestCreated,
            FromUtc = NowUtc.AddHours(-2),
            ToUtc = NowUtc
        };

        var logs = await _service.QueryAuditLogsAsync(admin.Id, filter);

        var entry = Assert.Single(logs);
        Assert.Equal(AuditActions.TestCreated, entry.Action);
        Assert.Contains("t@quizzer.com", entry.ActorLabel);
    }

    [Fact]
    public async Task QueryAuditLogsAsync_FiltersByEntityType()
    {
        var admin = await TestDataFactory.SeedUserAsync(_users, "Admin", "admin@quizzer.com", UserRole.Admin, _clock.UtcNow);
        await _auditLogs.AddAsync(AuditLog.ForUser(
            admin.Id,
            new AuditEvent(AuditActions.TopicCreated, nameof(Topic), Guid.NewGuid()),
            NowUtc));
        await _auditLogs.AddAsync(AuditLog.ForUser(
            admin.Id,
            new AuditEvent(AuditActions.TestCreated, nameof(Test), Guid.NewGuid()),
            NowUtc));

        var logs = await _service.QueryAuditLogsAsync(admin.Id, new AuditLogFilter { EntityType = nameof(Topic) });

        Assert.Single(logs);
        Assert.Equal(nameof(Topic), logs[0].EntityType);
    }

    [Fact]
    public async Task QueryAuditLogsAsync_InvertedDateRange_ThrowsArgumentException()
    {
        var admin = await TestDataFactory.SeedUserAsync(_users, "Admin", "admin@quizzer.com", UserRole.Admin, _clock.UtcNow);
        var filter = new AuditLogFilter { FromUtc = NowUtc, ToUtc = NowUtc.AddHours(-1) };

        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.QueryAuditLogsAsync(admin.Id, filter));
    }

    [Fact]
    public async Task GetRecentAuditLogsAsync_LimitAboveMax_ThrowsArgumentOutOfRangeException()
    {
        var admin = await TestDataFactory.SeedUserAsync(_users, "Admin", "admin@quizzer.com", UserRole.Admin, _clock.UtcNow);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            _service.GetRecentAuditLogsAsync(admin.Id, AuditLogFilter.MaxLimit + 1));
    }
}