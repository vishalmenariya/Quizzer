namespace Quizzer.Core.Exceptions;

public sealed class TopicNotFoundException : DomainException
{
    public TopicNotFoundException(Guid topicId)
        : base($"Topic with ID '{topicId}' was not found.")
    {
    }
}