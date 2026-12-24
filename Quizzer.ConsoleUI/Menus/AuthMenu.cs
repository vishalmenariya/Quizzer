using Quizzer.ConsoleUI.Helpers;
using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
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
            ConsolePrompt.PrintHeader("QUIZZER - WELCOME");
            Console.WriteLine("1. Login");
            Console.WriteLine("2. Register (Student)");
            Console.WriteLine("0. Exit");

            var choice = ConsolePrompt.ReadLine("Select an option");
            switch (choice)
            {
                case "1":
                    var loggedInUser = await TryAuthenticateAsync(LoginAsync);
                    if (loggedInUser is not null)
                        return loggedInUser;
                    break;

                case "2":
                    var registeredUser = await TryAuthenticateAsync(RegisterAsync);
                    if (registeredUser is not null)
                        return registeredUser;
                    break;

                case "0":
                    return null;

                default:
                    ConsolePrompt.PrintError("Invalid option. Choose 0, 1, or 2.");
                    break;
            }
        }
    }

    private async Task<User> LoginAsync()
    {
        ConsolePrompt.PrintHeader("LOGIN");
        ConsolePrompt.PrintCancelHint();

        var email = ConsolePrompt.ReadValidated("Email", v => InputValidator.ValidateAndNormalizeEmail(v));
        var password = ConsolePrompt.ReadPassword("Password");

        var user = await _authService.LoginAsync(new LoginCredentials(email, password));
        ConsolePrompt.PrintSuccess($"Welcome back, {user.Name} ({user.Role})!");
        return user;
    }

    private async Task<User> RegisterAsync()
    {
        ConsolePrompt.PrintHeader("REGISTER");
        ConsolePrompt.PrintCancelHint();

        var name = ConsolePrompt.ReadValidated("Full name", v => InputValidator.ValidateName(v));
        var email = ConsolePrompt.ReadValidated("Email", v => InputValidator.ValidateAndNormalizeEmail(v));
        var password = ConsolePrompt.ReadNewPassword();

        var request = new RegisterUserRequest(name, email, password, UserRole.Student);
        var user = await _authService.RegisterAsync(request);
        ConsolePrompt.PrintSuccess($"Account created! Signed in as {user.Name} ({user.Role}).");
        return user;
    }

    private static async Task<User?> TryAuthenticateAsync(Func<Task<User>> action)
    {
        try
        {
            return await action();
        }
        catch (InputCancelledException)
        {
            ConsolePrompt.PrintInfo("Cancelled.");
            return null;
        }
        catch (Exception ex) when (ex is DomainException or ArgumentException)
        {
            ConsolePrompt.PrintError(ex.Message);
            ConsolePrompt.Pause();
            return null;
        }
    }
}