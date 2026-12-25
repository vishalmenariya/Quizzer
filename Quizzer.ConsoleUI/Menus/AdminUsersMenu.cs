using System.Globalization;
using Quizzer.ConsoleUI.Helpers;
using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.ConsoleUI.Menus;

public sealed class AdminUsersMenu
{
    private const string DateTimeFormat = "yyyy-MM-dd HH:mm";

    private readonly IAdminUserService _adminUserService;

    public AdminUsersMenu(IAdminUserService adminUserService)
    {
        _adminUserService = adminUserService;
    }

    public async Task ShowAsync(User admin)
    {
        while (true)
        {
            ConsolePrompt.PrintHeader($"MANAGE USERS & ROLES - {admin.Name}");
            Console.WriteLine("1. List All Users");
            Console.WriteLine("2. List Active Users");
            Console.WriteLine("3. Filter Users by Role");
            Console.WriteLine("4. Create User Account");
            Console.WriteLine("5. Change User Role");
            Console.WriteLine("6. Activate User");
            Console.WriteLine("7. Deactivate User");
            Console.WriteLine("0. Back");

            var choice = ConsolePrompt.ReadLine("Select an option");
            switch (choice)
            {
                case "1":
                    await RunSafeAsync(() => ListAllUsersAsync(admin));
                    break;
                case "2":
                    await RunSafeAsync(() => ListActiveUsersAsync(admin));
                    break;
                case "3":
                    await RunSafeAsync(() => FilterByRoleAsync(admin));
                    break;
                case "4":
                    await RunSafeAsync(() => CreateUserAsync(admin));
                    break;
                case "5":
                    await RunSafeAsync(() => ChangeRoleAsync(admin));
                    break;
                case "6":
                    await RunSafeAsync(() => ActivateUserAsync(admin));
                    break;
                case "7":
                    await RunSafeAsync(() => DeactivateUserAsync(admin));
                    break;
                case "0":
                    return;
                default:
                    ConsolePrompt.PrintError("Invalid option.");
                    break;
            }
        }
    }

    private async Task ListAllUsersAsync(User admin)
    {
        ConsolePrompt.PrintHeader("ALL USERS");
        var users = await _adminUserService.GetAllUsersAsync(admin.Id);
        PrintUsers(users, admin.Id);
    }

    private async Task ListActiveUsersAsync(User admin)
    {
        ConsolePrompt.PrintHeader("ACTIVE USERS");
        var users = await _adminUserService.GetActiveUsersAsync(admin.Id);
        PrintUsers(users, admin.Id);
    }

    private async Task FilterByRoleAsync(User admin)
    {
        ConsolePrompt.PrintCancelHint();
        var role = ReadRoleSelection("Select role to filter");
        if (!role.HasValue)
            return;

        ConsolePrompt.PrintHeader($"{role.Value.ToString().ToUpperInvariant()} USERS");
        var users = await _adminUserService.GetUsersByRoleAsync(admin.Id, role.Value);
        PrintUsers(users, admin.Id);
    }

    private async Task CreateUserAsync(User admin)
    {
        ConsolePrompt.PrintHeader("CREATE USER ACCOUNT");
        ConsolePrompt.PrintCancelHint();

        var name = ConsolePrompt.ReadValidated("Full name", v => InputValidator.ValidateName(v));
        var email = ConsolePrompt.ReadValidated("Email", v => InputValidator.ValidateAndNormalizeEmail(v));
        var password = ConsolePrompt.ReadNewPassword();
        var role = ReadRoleSelection("Assign role");
        if (!role.HasValue)
            return;

        var request = new RegisterUserRequest(name, email, password, role.Value);
        var created = await _adminUserService.CreateUserAsync(admin.Id, request);
        ConsolePrompt.PrintSuccess($"Created {created.Role} account for {created.Name} ({created.Email}).");
    }

    private async Task ChangeRoleAsync(User admin)
    {
        ConsolePrompt.PrintCancelHint();
        var target = await SelectUserAsync(admin, "SELECT USER TO CHANGE ROLE");
        if (target is null)
            return;

        var newRole = ReadRoleSelection($"New role for {target.Name} (current: {target.Role})");
        if (!newRole.HasValue)
            return;

        var confirm = ConsolePrompt.ReadLine($"Change {target.Email} from {target.Role} to {newRole.Value}? (y/n)");
        if (!confirm.Equals("y", StringComparison.OrdinalIgnoreCase))
        {
            ConsolePrompt.PrintInfo("Cancelled.");
            return;
        }

        var updated = await _adminUserService.ChangeUserRoleAsync(
            adminId: admin.Id,
            targetUserId: target.Id,
            newRole: newRole.Value);

        ConsolePrompt.PrintSuccess($"{updated.Email} is now {updated.Role}.");
    }

    private async Task ActivateUserAsync(User admin)
    {
        ConsolePrompt.PrintCancelHint();
        var target = await SelectUserAsync(admin, "SELECT USER TO ACTIVATE");
        if (target is null)
            return;

        await _adminUserService.ActivateUserAsync(adminId: admin.Id, targetUserId: target.Id);
        ConsolePrompt.PrintSuccess($"{target.Email} is now active.");
    }

    private async Task DeactivateUserAsync(User admin)
    {
        ConsolePrompt.PrintCancelHint();
        var target = await SelectUserAsync(admin, "SELECT USER TO DEACTIVATE");
        if (target is null)
            return;

        var confirm = ConsolePrompt.ReadLine($"Deactivate {target.Email}? They will be blocked from signing in. (y/n)");
        if (!confirm.Equals("y", StringComparison.OrdinalIgnoreCase))
        {
            ConsolePrompt.PrintInfo("Cancelled.");
            return;
        }

        await _adminUserService.DeactivateUserAsync(adminId: admin.Id, targetUserId: target.Id);
        ConsolePrompt.PrintSuccess($"{target.Email} has been deactivated.");
    }

    private async Task<AdminUserView?> SelectUserAsync(User admin, string header)
    {
        var users = await _adminUserService.GetAllUsersAsync(admin.Id);
        if (users.Count == 0)
        {
            ConsolePrompt.PrintInfo("No users found.");
            return null;
        }

        ConsolePrompt.PrintHeader(header);
        PrintUsers(users, admin.Id);
        var index = ReadIndexInRange("User number (0 to cancel)", 0, users.Count);
        return index == 0 ? null : users[index - 1];
    }

    private static UserRole? ReadRoleSelection(string prompt)
    {
        Console.WriteLine(prompt);
        Console.WriteLine("1. Student");
        Console.WriteLine("2. Teacher");
        Console.WriteLine("3. Admin");
        Console.WriteLine("0. Cancel");

        var choice = ReadIndexInRange("Role number", 0, 3);
        return choice switch
        {
            1 => UserRole.Student,
            2 => UserRole.Teacher,
            3 => UserRole.Admin,
            _ => null
        };
    }

    private static void PrintUsers(IReadOnlyList<AdminUserView> users, Guid currentAdminId)
    {
        if (users.Count == 0)
        {
            ConsolePrompt.PrintInfo("No matching users.");
            return;
        }

        for (var i = 0; i < users.Count; i++)
        {
            var u = users[i];
            var status = u.IsActive ? "Active" : "Inactive";
            var selfTag = u.Id == currentAdminId ? " <-- You" : string.Empty;
            var createdLocal = u.CreatedAtUtc.ToLocalTime().ToString(DateTimeFormat, CultureInfo.InvariantCulture);
            Console.WriteLine($"{i + 1}. {u.Name} | {u.Email} | {u.Role} | {status} | Joined: {createdLocal}{selfTag}");
        }
    }

    private static int ReadIndexInRange(string label, int min, int max)
    {
        while (true)
        {
            var raw = ConsolePrompt.ReadRequired(label);
            if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                && value >= min && value <= max)
            {
                return value;
            }

            ConsolePrompt.PrintError($"Enter a whole number between {min} and {max}.");
        }
    }

    private static async Task RunSafeAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (InputCancelledException)
        {
            ConsolePrompt.PrintInfo("Cancelled.");
            return;
        }
        catch (Exception ex) when (ex is DomainException or ArgumentException)
        {
            ConsolePrompt.PrintError(ex.Message);
        }

        ConsolePrompt.Pause();
    }
}