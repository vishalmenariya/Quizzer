using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Quizzer.ConsoleUI.DependencyInjection;
using Quizzer.Data.Seeding;

namespace Quizzer.ConsoleUI;

internal sealed class Program
{
    private static async Task Main(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
            .Build();

        var services = new ServiceCollection()
            .AddQuizzerServices(configuration);

        using var serviceProvider = services.BuildServiceProvider();
        using var scope = serviceProvider.CreateScope();

        var seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();
        await seeder.SeedDefaultAdminAsync();

        var app = scope.ServiceProvider.GetRequiredService<QuizzerApp>();
        await app.RunAsync();
    }
}