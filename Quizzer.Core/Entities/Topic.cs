using Quizzer.Core.Common;

namespace Quizzer.Core.Entities;

public sealed class Topic
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string NormalizedName { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }

    private Topic()
    {
    }

    public Topic(string name, DateTime createdAtUtc)
    {
        Id = Guid.NewGuid();
        Name = InputValidator.ValidateTopicName(name);
        NormalizedName = Name.ToUpperInvariant();
        CreatedAtUtc = createdAtUtc;
    }

    public static string Normalize(string name)
    {
        return InputValidator.ValidateTopicName(name).ToUpperInvariant();
    }
}