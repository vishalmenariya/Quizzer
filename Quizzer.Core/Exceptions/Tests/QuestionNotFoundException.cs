namespace Quizzer.Core.Exceptions;

public sealed class QuestionNotFoundException : DomainException
{
    public QuestionNotFoundException(Guid questionId)
        : base($"Question with ID '{questionId}' was not found.")
    {
    }
}