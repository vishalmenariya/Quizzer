using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Interfaces;

public interface IAuditService
{
    Task RecordUserActionAsync(Guid actorId, AuditEvent auditEvent);
    Task RecordSystemActionAsync(AuditEvent auditEvent);
}