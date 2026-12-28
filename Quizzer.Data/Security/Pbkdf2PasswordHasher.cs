using System.Security.Cryptography;
using Quizzer.Core.Interfaces;

namespace Quizzer.Data.Security;

public sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    private const int SaltSizeBytes = 16;
    private const int KeySizeBytes = 32;
    private const int Iterations = 100_000;
    private const char Delimiter = '.';

    public string Hash(string plainTextPassword)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plainTextPassword);

        var salt = RandomNumberGenerator.GetBytes(SaltSizeBytes);
        var derivedKey = DeriveKey(plainTextPassword, salt);

        return $"{Convert.ToBase64String(salt)}{Delimiter}{Convert.ToBase64String(derivedKey)}";
    }

    public bool Verify(string plainTextPassword, string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(plainTextPassword) || string.IsNullOrWhiteSpace(passwordHash))
            return false;

        var hashParts = passwordHash.Split(Delimiter);
        if (hashParts.Length != 2)
            return false;

        byte[] salt;
        byte[] storedKey;
        try
        {
            salt = Convert.FromBase64String(hashParts[0]);
            storedKey = Convert.FromBase64String(hashParts[1]);
        }
        catch (FormatException)
        {
            return false;
        }

        if (salt.Length == 0 || storedKey.Length == 0)
            return false;

        var candidateKey = DeriveKey(plainTextPassword, salt);
        return CryptographicOperations.FixedTimeEquals(storedKey, candidateKey);
    }

    private static byte[] DeriveKey(string password, byte[] salt)
    {
        return Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            KeySizeBytes);
    }
}