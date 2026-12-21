using Quizzer.ConsoleUI.Menus;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;

namespace Quizzer.ConsoleUI;

public sealed class QuizzerApp
{
    private readonly AuthMenu _authMenu;
    private readonly StudentMenu _studentMenu;
    private readonly TeacherMenu _teacherMenu;
    private readonly AdminMenu _adminMenu;

    // 4 DI-injected collaborators wired by the container (one per distinct menu flow).
    public QuizzerApp(
        AuthMenu authMenu,
        StudentMenu studentMenu,
        TeacherMenu teacherMenu,
        AdminMenu adminMenu)
    {
        _authMenu = authMenu;
        _studentMenu = studentMenu;
        _teacherMenu = teacherMenu;
        _adminMenu = adminMenu;
    }

    public async Task RunAsync()
    {
        while (true)
        {
            var currentUser = await _authMenu.ShowAsync();
            if (currentUser is null)
                return;

            await ShowRoleMenuAsync(currentUser);
        }
    }

    private Task ShowRoleMenuAsync(User user) => user.Role switch
    {
        UserRole.Student => _studentMenu.ShowAsync(user),
        UserRole.Teacher => _teacherMenu.ShowAsync(user),
        UserRole.Admin => _adminMenu.ShowAsync(user),
        _ => throw new InvalidOperationException($"Unsupported user role: {user.Role}")
    };
}