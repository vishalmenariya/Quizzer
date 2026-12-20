namespace Quizzer.Core.ValueObjects;

public sealed record TestMetadata
{
    public string Title { get; }
    public string Description { get; }

    public TestMetadata(string title, string description = "")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        Title = title.Trim();
        Description = (description ?? string.Empty).Trim();
    }
}