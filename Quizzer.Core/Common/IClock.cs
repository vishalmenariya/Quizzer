namespace Quizzer.Core.Common;

public interface IClock
{
    DateTime UtcNow { get; }
}