using Quizzer.Core.Entities;

namespace Quizzer.Core.Interfaces;

public interface ITestRepository
{
    Task<Test?> FindByIdAsync(Guid id);
    Task<Test?> FindByIdWithDetailsAsync(Guid id);
    Task<IReadOnlyList<Test>> GetByTeacherIdAsync(Guid teacherId, bool includeArchived = false);
    Task AddAsync(Test test);
    Task UpdateAsync(Test test);
    Task AddQuestionAsync(Question question);
    Task RemoveQuestionAsync(Question question);
}