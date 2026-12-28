using Quizzer.Core.Entities;

namespace Quizzer.Core.Interfaces;

public interface ITestRepository
{
    Task<Test?> FindByIdAsync(Guid id);
    Task<Test?> FindByIdWithDetailsAsync(Guid id);
    Task<IReadOnlyList<Test>> GetAllAsync();
    Task<IReadOnlyList<Test>> GetActiveByTeacherIdAsync(Guid teacherId);
    Task<IReadOnlyList<Test>> GetAllByTeacherIdAsync(Guid teacherId);
    Task<IReadOnlyList<Test>> GetAvailableForStudentsAsync();
    Task AddAsync(Test test);
    Task UpdateAsync(Test test);
    Task AddQuestionAsync(Question question);
    Task AddQuestionsAsync(IReadOnlyCollection<Question> questions);
    Task RemoveQuestionAsync(Question question);
}