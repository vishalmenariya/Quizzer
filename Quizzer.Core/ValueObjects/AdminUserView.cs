using Quizzer.Core.Enums;

namespace Quizzer.Core.ValueObjects;

public sealed record AdminUserView(
    Guid Id,
    string Name,
    string Email,
    UserRole Role,
    bool IsActive,
    DateTime CreatedAtUtc);