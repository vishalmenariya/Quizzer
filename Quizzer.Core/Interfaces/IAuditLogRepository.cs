using Quizzer.Core.Entities;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Interfaces;

public interface IAuditLogRepository
{
    Task AddAsync(AuditLog log);
    Task<IReadOnlyList<AuditLog>> GetRecentAsync(int count);
    Task<IReadOnlyList<AuditLog>> QueryAsync(AuditLogFilter filter);
}