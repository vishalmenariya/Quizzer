using Quizzer.ConsoleUI.Helpers;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.ConsoleUI.Menus;

public sealed class AuthMenu
{
    private readonly IAuthService _authService;

    public AuthMenu(IAuthService authService)
    {
        _authService = authService;
    }

    public async Task<User?> ShowAsync()
    {
        while (true)
        {
            ConsoleOutput.PrintHeader("QUIZZER - WELCOME");
            Console.WriteLine("1. Login");
            Console.WriteLine("2. Register (Student)");
            Console.WriteLine("0. Exit");

            var choice = ConsoleInput.ReadLine("Select an option");
            if (choice == "0")
                return null;

            var action = ResolveAction(choice);
            if (action is null)
            {
                ConsoleOutput.PrintError("Invalid option. Choose 0, 1, or 2.");
                continue;
            }

            var user = await MenuRunner.TryRunAsync(action);
            if (user is not null)
                return user;
        }
    }

    private Func<Task<User?>>? ResolveAction(string choice) => choice switch
    {
        "1" => LoginAsync,
        "2" => RegisterAsync,
        _ => null
    };

    private async Task<User?> LoginAsync()
    {
        ConsoleOutput.PrintFormHeader("LOGIN");

        var email = ConsolePrompt.ReadEmail();
        var password = ConsoleInput.ReadPassword("Password");

        var user = await _authService.LoginAsync(new LoginCredentials(email, password));
        ConsoleOutput.PrintSuccess($"Welcome back, {user.Name} ({user.Role})!");
        return user;
    }

    private async Task<User?> RegisterAsync()
    {
        ConsoleOutput.PrintFormHeader("REGISTER");

        var name = ConsolePrompt.ReadName();
        var email = ConsolePrompt.ReadEmail();
        var password = ConsolePrompt.ReadNewPassword();

        var request = new RegisterUserRequest(name, email, password, UserRole.Student);
        var user = await _authService.RegisterAsync(request);
        ConsoleOutput.PrintSuccess($"Account created! Signed in as {user.Name} ({user.Role}).");
        return user;
    }
}