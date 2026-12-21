using Quizzer.Data.Security;

namespace Quizzer.Tests.Security;

public sealed class Pbkdf2PasswordHasherTests
{
    private readonly Pbkdf2PasswordHasher _hasher = new();

    [Fact]
    public void Hash_SamePasswordTwice_ProducesDifferentSaltedHashes()
    {
        var first = _hasher.Hash("StrongPass@1");
        var second = _hasher.Hash("StrongPass@1");

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Verify_CorrectPassword_ReturnsTrue()
    {
        var hash = _hasher.Hash("StrongPass@1");

        var isMatch = _hasher.Verify("StrongPass@1", hash);

        Assert.True(isMatch);
    }

    [Fact]
    public void Verify_WrongPassword_ReturnsFalse()
    {
        var hash = _hasher.Hash("StrongPass@1");

        var isMatch = _hasher.Verify("WrongPass@1", hash);

        Assert.False(isMatch);
    }

    [Theory]
    [InlineData("not-a-valid-hash")]
    [InlineData("bad.hash")]
    [InlineData(".")]
    public void Verify_MalformedHash_ReturnsFalse(string malformedHash)
    {
        var isMatch = _hasher.Verify("StrongPass@1", malformedHash);

        Assert.False(isMatch);
    }
}