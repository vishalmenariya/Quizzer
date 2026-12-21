using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Services;

public sealed class AuditService : IAuditService
{
    private readonly IAuditLogRepository _repository;
    private readonly IClock _clock;

    public AuditService(IAuditLogRepository repository, IClock clock)
    {
        _repository = repository;
        _clock = clock;
    }

    public async Task RecordUserActionAsync(Guid actorId, AuditEvent auditEvent)
    {
        var log = AuditLog.ForUser(actorId, auditEvent, _clock.UtcNow);
        await _repository.AddAsync(log);
    }

    public async Task RecordSystemActionAsync(AuditEvent auditEvent)
    {
        var log = AuditLog.ForSystem(auditEvent, _clock.UtcNow);
        await _repository.AddAsync(log);
    }
}