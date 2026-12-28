namespace Quizzer.Core.Common;

public static class Guard
{
    public static void AgainstEmpty(Guid id, string label, string paramName)
    {
        if (id == Guid.Empty)
            throw new ArgumentException($"{label} cannot be empty.", paramName);
    }

    public static void AgainstInvalidEnum<TEnum>(TEnum value, string message, string paramName)
        where TEnum : struct, Enum
    {
        if (!Enum.IsDefined(value))
            throw new ArgumentOutOfRangeException(paramName, message);
    }

    public static void AgainstOutOfRange(int value, int min, int max, string label, string paramName)
    {
        if (value < min || value > max)
            throw new ArgumentOutOfRangeException(paramName, $"{label} must be between {min} and {max}.");
    }
}