using Quizzer.Core.Interfaces;

namespace Quizzer.Tests.TestDoubles;

public sealed class FakePasswordHasher : IPasswordHasher
{
    private const string Prefix = "HASH:";

    public string Hash(string plainTextPassword) => $"{Prefix}{plainTextPassword}";

    public bool Verify(string plainTextPassword, string passwordHash) =>
        passwordHash == Hash(plainTextPassword);
}