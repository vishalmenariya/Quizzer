using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Services;

public sealed class AdminOversightService : IAdminOversightService
{
    private readonly IUserRepository _users;
    private readonly ITestRepository _tests;
    private readonly IAuditLogRepository _auditLogs;
    private readonly IClock _clock;

    public AdminOversightService(
        IUserRepository users,
        ITestRepository tests,
        IAuditLogRepository auditLogs,
        IClock clock)
    {
        _users = users;
        _tests = tests;
        _auditLogs = auditLogs;
        _clock = clock;
    }

    public async Task<IReadOnlyList<AdminTestListingItem>> GetAllTestsAsync(Guid adminId)
    {
        await FindAuthorizedAdminAsync(adminId, "view all tests");
        var tests = await _tests.GetAllAsync();
        var now = _clock.UtcNow;

        return tests
            .Select(t => new AdminTestListingItem(
                t.Id,
                t.Title,
                t.CreatedByTeacher?.Name ?? "Unknown Teacher",
                t.GetStatus(now),
                t.IsArchived,
                t.Schedule.StartTimeUtc,
                t.Schedule.EndTimeUtc,
                t.Questions.Count))
            .ToList();
    }

    public async Task<IReadOnlyList<AuditLogEntryView>> GetRecentAuditLogsAsync(Guid adminId, int count)
    {
        await FindAuthorizedAdminAsync(adminId, "view audit logs");
        if (count is < 1 or > AuditLogFilter.MaxLimit)
            throw new ArgumentOutOfRangeException(nameof(count), $"Count must be between 1 and {AuditLogFilter.MaxLimit}.");

        var logs = await _auditLogs.GetRecentAsync(count);
        return logs.Select(MapToEntryView).ToList();
    }

    public async Task<IReadOnlyList<AuditLogEntryView>> QueryAuditLogsAsync(Guid adminId, AuditLogFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);

        await FindAuthorizedAdminAsync(adminId, "query audit logs");
        filter.EnsureValid();

        var logs = await _auditLogs.QueryAsync(filter);
        return logs.Select(MapToEntryView).ToList();
    }

    private async Task<User> FindAuthorizedAdminAsync(Guid adminId, string action)
    {
        if (adminId == Guid.Empty)
            throw new ArgumentException("Admin ID cannot be empty.", nameof(adminId));

        var admin = await _users.FindByIdAsync(adminId)
            ?? throw new UserNotFoundException(adminId);

        if (!admin.IsActive)
            throw new AccountDeactivatedException();

        if (admin.Role != UserRole.Admin)
            throw new UnauthorizedRoleException(admin.Role, action);

        return admin;
    }

    private static AuditLogEntryView MapToEntryView(AuditLog log)
    {
        var actorLabel = log.Actor is not null
            ? $"{log.Actor.Name} ({log.Actor.Email})"
            : "SYSTEM";

        return new AuditLogEntryView(
            log.Id,
            log.TimestampUtc,
            actorLabel,
            log.Action,
            log.EntityType,
            log.EntityId,
            log.Details);
    }
}