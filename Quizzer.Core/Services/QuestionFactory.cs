using Quizzer.Core.Entities;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Services;

internal static class QuestionFactory
{
    public static void AddOptions(Question question, IEnumerable<OptionInput> options)
    {
        foreach (var input in options)
        {
            var option = input.IsCorrect
                ? Option.CreateCorrect(question.Id, input.Text)
                : Option.CreateIncorrect(question.Id, input.Text);

            question.AddOption(option);
        }
    }
}