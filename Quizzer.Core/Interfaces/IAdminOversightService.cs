using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Interfaces;

public interface IAdminOversightService
{
    Task<IReadOnlyList<AdminTestListingItem>> GetAllTestsAsync(Guid adminId);
    Task<IReadOnlyList<AuditLogEntryView>> GetRecentAuditLogsAsync(Guid adminId, int count);
    Task<IReadOnlyList<AuditLogEntryView>> QueryAuditLogsAsync(Guid adminId, AuditLogFilter filter);
}