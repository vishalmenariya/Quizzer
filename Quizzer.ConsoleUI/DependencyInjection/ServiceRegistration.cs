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
        return services
            .AddDatabase(configuration)
            .AddInfrastructure()
            .AddGeminiClient(configuration)
            .AddRepositories()
            .AddApplicationServices()
            .AddConsoleUi();
    }

    private static IServiceCollection AddDatabase(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Connection string 'DefaultConnection' is missing in appsettings.json.");

        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlServer(connectionString));
        services.AddScoped<DatabaseSeeder>();

        return services;
    }

    private static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        return services;
    }

    private static IServiceCollection AddGeminiClient(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton(BuildGeminiOptions(configuration));
        services.AddSingleton(_ => new HttpClient(new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(15)
        })
        {
            Timeout = Timeout.InfiniteTimeSpan
        });
        services.AddSingleton<IAiQuestionGenerator, GeminiQuestionGenerator>();

        return services;
    }

    private static IServiceCollection AddRepositories(this IServiceCollection services)
    {
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IAuditLogRepository, AuditLogRepository>();
        services.AddScoped<ITestAttemptRepository, TestAttemptRepository>();
        services.AddScoped<ITopicRepository, TopicRepository>();
        services.AddScoped<ITestRepository, TestRepository>();

        return services;
    }

    private static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ITeacherTestService, TeacherTestService>();
        services.AddScoped<IStudentTestService, StudentTestService>();
        services.AddScoped<IResultService, ResultService>();
        services.AddScoped<IAdminUserService, AdminUserService>();
        services.AddScoped<IAdminOversightService, AdminOversightService>();
        services.AddScoped<IAiQuestionService, AiQuestionService>();

        return services;
    }

    private static IServiceCollection AddConsoleUi(this IServiceCollection services)
    {
        services.AddScoped<QuizzerApp>();
        services.AddScoped<AuthMenu>();
        services.AddScoped<ProfileMenu>();
        services.AddScoped<StudentMenu>();
        services.AddScoped<StudentTestMenu>();
        services.AddScoped<StudentResultsMenu>();
        services.AddScoped<TeacherMenu>();
        services.AddScoped<TeacherTestMenu>();
        services.AddScoped<TeacherReportsMenu>();
        services.AddScoped<TeacherAiQuestionsMenu>();
        services.AddScoped<AdminMenu>();
        services.AddScoped<AdminUsersMenu>();
        services.AddScoped<AdminAuditMenu>();

        return services;
    }

    private static GeminiOptions BuildGeminiOptions(IConfiguration configuration)
    {
        var geminiSection = configuration.GetSection(GeminiOptions.SectionName);

        return new GeminiOptions
        {
            ApiKey = ResolveGeminiApiKey(geminiSection),
            Model = geminiSection["Model"]?.Trim() ?? GeminiOptions.DefaultModel,
            BaseUrl = geminiSection["BaseUrl"]?.Trim() ?? GeminiOptions.DefaultBaseUrl,
            TimeoutSeconds = ParseTimeoutSeconds(geminiSection)
        };
    }

    private static string ResolveGeminiApiKey(IConfigurationSection geminiSection)
    {
        var envApiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        return !string.IsNullOrWhiteSpace(envApiKey)
            ? envApiKey.Trim()
            : (geminiSection["ApiKey"] ?? string.Empty).Trim();
    }

    private static int ParseTimeoutSeconds(IConfigurationSection geminiSection)
    {
        var configuredTimeout = geminiSection["TimeoutSeconds"];
        return int.TryParse(configuredTimeout, out var parsedTimeoutSeconds) && parsedTimeoutSeconds > 0
            ? parsedTimeoutSeconds
            : GeminiOptions.DefaultTimeoutSeconds;
    }
}