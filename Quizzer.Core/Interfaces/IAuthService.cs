using Quizzer.Core.Entities;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Interfaces;

public interface IAuthService
{
    Task<User> RegisterAsync(RegisterUserRequest request);
    Task<User> LoginAsync(LoginCredentials credentials);
    Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request);
    Task UpdateProfileNameAsync(Guid userId, string newName);
}