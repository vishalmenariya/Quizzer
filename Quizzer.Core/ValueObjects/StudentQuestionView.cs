namespace Quizzer.Core.ValueObjects;

public sealed record StudentQuestionView(
    Guid Id,
    string TopicName,
    string QuestionText,
    decimal Points,
    IReadOnlyList<StudentOptionView> Options,
    Guid? SelectedOptionId);