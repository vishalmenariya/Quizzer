using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Quizzer.ConsoleUI.Menus;
using Quizzer.Core.Common;
using Quizzer.Core.Interfaces;
using Quizzer.Core.Services;
using Quizzer.Data;
using Quizzer.Data.External.Gemini;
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

        var geminiOptions = BuildGeminiOptions(configuration);
        services.AddSingleton(geminiOptions);
        services.AddSingleton(_ => new HttpClient(new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(15)
        })
        {
            Timeout = Timeout.InfiniteTimeSpan
        });
        services.AddSingleton<IAiQuestionGenerator, GeminiQuestionGenerator>();

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IAuditLogRepository, AuditLogRepository>();
        services.AddScoped<ITestAttemptRepository, TestAttemptRepository>();
        services.AddScoped<ITopicRepository, TopicRepository>();
        services.AddScoped<ITestRepository, TestRepository>();

        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ITeacherTestService, TeacherTestService>();
        services.AddScoped<IStudentTestService, StudentTestService>();
        services.AddScoped<IResultService, ResultService>();
        services.AddScoped<IAdminUserService, AdminUserService>();
        services.AddScoped<IAdminOversightService, AdminOversightService>();
        services.AddScoped<IAiQuestionService, AiQuestionService>();

        services.AddScoped<DatabaseSeeder>();
        services.AddScoped<AuthMenu>();
        services.AddScoped<ProfileMenu>();
        services.AddScoped<StudentMenu>();
        services.AddScoped<TeacherMenu>();
        services.AddScoped<AdminMenu>();
        services.AddScoped<QuizzerApp>();
        services.AddScoped<TeacherTestMenu>();
        services.AddScoped<TeacherReportsMenu>();
        services.AddScoped<TeacherAiQuestionsMenu>();
        services.AddScoped<StudentTestMenu>();
        services.AddScoped<StudentResultsMenu>();
        services.AddScoped<AdminUsersMenu>();
        services.AddScoped<AdminAuditMenu>();

        return services;
    }

    private static GeminiOptions BuildGeminiOptions(IConfiguration configuration)
    {
        var section = configuration.GetSection(GeminiOptions.SectionName);
        var envApiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        var apiKey = !string.IsNullOrWhiteSpace(envApiKey)
            ? envApiKey.Trim()
            : (section["ApiKey"] ?? string.Empty).Trim();

        var timeoutRaw = section["TimeoutSeconds"];
        var timeoutSeconds = int.TryParse(timeoutRaw, out var parsed) && parsed > 0
            ? parsed
            : GeminiOptions.DefaultTimeoutSeconds;

        return new GeminiOptions
        {
            ApiKey = apiKey,
            Model = section["Model"]?.Trim() ?? GeminiOptions.DefaultModel,
            BaseUrl = section["BaseUrl"]?.Trim() ?? GeminiOptions.DefaultBaseUrl,
            TimeoutSeconds = timeoutSeconds
        };
    }
}