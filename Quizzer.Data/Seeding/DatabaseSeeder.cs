using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Data.Seeding;

public sealed class DatabaseSeeder
{
    public const string DefaultAdminEmail = "admin@quizzer.local";
    private const string FallbackDevAdminPassword = "Admin@123";

    private readonly IUserRepository _users;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAuditService _audit;
    private readonly IClock _clock;

    public DatabaseSeeder(
        IUserRepository users,
        IPasswordHasher passwordHasher,
        IAuditService audit,
        IClock clock)
    {
        _users = users;
        _passwordHasher = passwordHasher;
        _audit = audit;
        _clock = clock;
    }

    public async Task SeedDefaultAdminAsync()
    {
        var normalizedEmail = User.NormalizeEmail(DefaultAdminEmail);
        if (await _users.ExistsByEmailAsync(normalizedEmail))
            return;

        var configuredPassword = Environment.GetEnvironmentVariable("QUIZZER_ADMIN_PASSWORD");
        var seedPassword = string.IsNullOrWhiteSpace(configuredPassword)
            ? FallbackDevAdminPassword
            : InputValidator.ValidatePassword(configuredPassword, "QUIZZER_ADMIN_PASSWORD");

        var passwordHash = _passwordHasher.Hash(seedPassword);
        var registration = new UserRegistration("System Admin", DefaultAdminEmail, passwordHash, UserRole.Admin);
        var admin = new User(registration, _clock.UtcNow);

        await _users.AddAsync(admin);

        var auditEvent = new AuditEvent(AuditActions.AdminSeeded, nameof(User), admin.Id, "Default admin account created.");
        await _audit.RecordSystemActionAsync(auditEvent);
    }
}