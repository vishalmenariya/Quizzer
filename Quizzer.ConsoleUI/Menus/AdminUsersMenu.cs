using Quizzer.ConsoleUI.Helpers;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.ConsoleUI.Menus;

public sealed class AdminUsersMenu
{
    private readonly IAdminUserService _adminUserService;

    public AdminUsersMenu(IAdminUserService adminUserService)
    {
        _adminUserService = adminUserService;
    }

    public async Task ShowAsync(User admin)
    {
        while (true)
        {
            ConsoleOutput.PrintHeader($"MANAGE USERS & ROLES - {admin.Name}");
            Console.WriteLine("1. List All Users");
            Console.WriteLine("2. List Active Users");
            Console.WriteLine("3. Filter Users by Role");
            Console.WriteLine("4. Create User Account");
            Console.WriteLine("5. Change User Role");
            Console.WriteLine("6. Activate User");
            Console.WriteLine("7. Deactivate User");
            Console.WriteLine("0. Back");

            var choice = ConsoleInput.ReadLine("Select an option");
            switch (choice)
            {
                case "1":
                    await MenuRunner.RunSafeAsync(() => ListAllUsersAsync(admin));
                    break;
                case "2":
                    await MenuRunner.RunSafeAsync(() => ListActiveUsersAsync(admin));
                    break;
                case "3":
                    await MenuRunner.RunSafeAsync(() => FilterByRoleAsync(admin));
                    break;
                case "4":
                    await MenuRunner.RunSafeAsync(() => CreateUserAsync(admin));
                    break;
                case "5":
                    await MenuRunner.RunSafeAsync(() => ChangeRoleAsync(admin));
                    break;
                case "6":
                    await MenuRunner.RunSafeAsync(() => ActivateUserAsync(admin));
                    break;
                case "7":
                    await MenuRunner.RunSafeAsync(() => DeactivateUserAsync(admin));
                    break;
                case "0":
                    return;
                default:
                    ConsoleOutput.PrintError("Invalid option.");
                    break;
            }
        }
    }

    private async Task ListAllUsersAsync(User admin)
    {
        ConsoleOutput.PrintHeader("ALL USERS");
        var users = await _adminUserService.GetAllUsersAsync(admin.Id);
        PrintUsers(users, admin.Id);
    }

    private async Task ListActiveUsersAsync(User admin)
    {
        ConsoleOutput.PrintHeader("ACTIVE USERS");
        var users = await _adminUserService.GetActiveUsersAsync(admin.Id);
        PrintUsers(users, admin.Id);
    }

    private async Task FilterByRoleAsync(User admin)
    {
        ConsoleOutput.PrintFormHeader("FILTER USERS BY ROLE");
        var role = ReadRoleSelection("Select role to filter");
        if (!role.HasValue)
            return;

        ConsoleOutput.PrintHeader($"{role.Value.ToString().ToUpperInvariant()} USERS");
        var users = await _adminUserService.GetUsersByRoleAsync(admin.Id, role.Value);
        PrintUsers(users, admin.Id);
    }

    private async Task CreateUserAsync(User admin)
    {
        ConsoleOutput.PrintFormHeader("CREATE USER ACCOUNT");

        var name = ConsolePrompt.ReadName();
        var email = ConsolePrompt.ReadEmail();
        var password = ConsolePrompt.ReadNewPassword();
        var role = ReadRoleSelection("Assign role");
        if (!role.HasValue)
            return;

        var request = new RegisterUserRequest(name, email, password, role.Value);
        var createdUser = await _adminUserService.CreateUserAsync(admin.Id, request);
        ConsoleOutput.PrintSuccess($"Created {createdUser.Role} account for {createdUser.Name} ({createdUser.Email}).");
    }

    private async Task ChangeRoleAsync(User admin)
    {
        var targetUser = await SelectUserAsync(admin, "SELECT USER TO CHANGE ROLE");
        if (targetUser is null)
            return;

        var newRole = ReadRoleSelection($"New role for {targetUser.Name} (current: {targetUser.Role})");
        if (!newRole.HasValue)
            return;

        if (!ConsolePrompt.ConfirmAction($"Change {targetUser.Email} from {targetUser.Role} to {newRole.Value}?"))
            return;

        var updatedUser = await _adminUserService.ChangeUserRoleAsync(
            adminId: admin.Id,
            targetUserId: targetUser.Id,
            newRole: newRole.Value);

        ConsoleOutput.PrintSuccess($"{updatedUser.Email} is now {updatedUser.Role}.");
    }

    private async Task ActivateUserAsync(User admin)
    {
        var targetUser = await SelectUserAsync(admin, "SELECT USER TO ACTIVATE");
        if (targetUser is null)
            return;

        await _adminUserService.ActivateUserAsync(adminId: admin.Id, targetUserId: targetUser.Id);
        ConsoleOutput.PrintSuccess($"{targetUser.Email} is now active.");
    }

    private async Task DeactivateUserAsync(User admin)
    {
        var targetUser = await SelectUserAsync(admin, "SELECT USER TO DEACTIVATE");
        if (targetUser is null)
            return;

        if (!ConsolePrompt.ConfirmAction($"Deactivate {targetUser.Email}? They will be blocked from signing in."))
            return;

        await _adminUserService.DeactivateUserAsync(adminId: admin.Id, targetUserId: targetUser.Id);
        ConsoleOutput.PrintSuccess($"{targetUser.Email} has been deactivated.");
    }

    private async Task<AdminUserView?> SelectUserAsync(User admin, string header)
    {
        var users = await _adminUserService.GetAllUsersAsync(admin.Id);
        if (users.Count == 0)
        {
            ConsoleOutput.PrintInfo("No users found.");
            return null;
        }

        ConsoleOutput.PrintFormHeader(header);
        return ConsolePrompt.SelectOrCancel(
            users,
            "User",
            (user, rowNumber) => PrintUserRow(user, rowNumber, admin.Id));
    }

    private static UserRole? ReadRoleSelection(string prompt)
    {
        Console.WriteLine(prompt);
        Console.WriteLine("1. Student");
        Console.WriteLine("2. Teacher");
        Console.WriteLine("3. Admin");
        Console.WriteLine("0. Cancel");

        var selectedNumber = ConsolePrompt.ReadIndexInRange("Role number", 0, 3);
        return selectedNumber switch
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
            ConsoleOutput.PrintInfo("No matching users.");
            return;
        }

        for (var i = 0; i < users.Count; i++)
            PrintUserRow(users[i], i + 1, currentAdminId);
    }

    private static void PrintUserRow(AdminUserView user, int number, Guid currentAdminId)
    {
        var activeStatus = user.IsActive ? "Active" : "Inactive";
        var selfTag = user.Id == currentAdminId ? " <-- You" : string.Empty;
        var createdAtLocal = ConsoleFormat.FormatLocalDateTime(user.CreatedAtUtc);
        Console.WriteLine($"{number}. {user.Name} | {user.Email} | {user.Role} | {activeStatus} | Joined: {createdAtLocal}{selfTag}");
    }
}