using Quizzer.Core.Common;

namespace Quizzer.Core.ValueObjects;

public sealed record TestMetadata
{
    public string Title { get; }
    public string Description { get; }

    public TestMetadata(string title, string description = "")
    {
        Title = InputValidator.ValidateTestTitle(title);
        Description = InputValidator.ValidateTestDescription(description);
    }
}