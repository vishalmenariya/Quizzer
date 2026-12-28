namespace Quizzer.Core.Exceptions;

public sealed class DuplicateTopicException : DomainException
{
    public DuplicateTopicException(string topicName)
        : base($"A topic named '{topicName}' already exists.")
    {
    }
}