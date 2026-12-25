using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Quizzer.ConsoleUI.Menus;
using Quizzer.Core.Common;
using Quizzer.Core.Interfaces;
using Quizzer.Core.Services;
using Quizzer.Data;
using Quizzer.Data.Repositories;
using Quizzer.Data.Security;
using Quizzer.Data.Seeding;

namespace Quizzer.ConsoleUI.DependencyInjection;

public static class ServiceRegistration
{
    public static IServiceCollection AddQuizzerServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Connection string 'DefaultConnection' is missing in appsettings.json.");

        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlServer(connectionString));

        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IAuditLogRepository, AuditLogRepository>();
        services.AddScoped<ITestAttemptRepository, TestAttemptRepository>();
        services.AddScoped<ITopicRepository, TopicRepository>();
        services.AddScoped<ITestRepository, TestRepository>();
        services.AddScoped<IResultService, ResultService>();
        services.AddScoped<IAdminUserService, AdminUserService>();
        services.AddScoped<IAdminOversightService, AdminOversightService>();

        services.AddScoped<DatabaseSeeder>();
        services.AddScoped<AuthMenu>();
        services.AddScoped<ProfileMenu>();
        services.AddScoped<StudentMenu>();
        services.AddScoped<TeacherMenu>();
        services.AddScoped<AdminMenu>();
        services.AddScoped<QuizzerApp>();
        services.AddScoped<TeacherTestMenu>();
        services.AddScoped<StudentTestMenu>();
        services.AddScoped<StudentResultsMenu>();
        services.AddScoped<TeacherReportsMenu>();
        services.AddScoped<AdminUsersMenu>();
        services.AddScoped<AdminAuditMenu>();

        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ITeacherTestService, TeacherTestService>();
        services.AddScoped<IStudentTestService, StudentTestService>();

        return services;
    }
}