using Quizzer.Core.Entities;

namespace Quizzer.Core.Interfaces;

public interface ITestAttemptRepository
{
    Task<TestAttempt?> FindByIdWithAnswersAsync(Guid id);
    Task<TestAttempt?> FindByTestAndStudentAsync(Guid testId, Guid studentId);
    Task<IReadOnlyList<TestAttempt>> GetByStudentIdAsync(Guid studentId);
    Task<IReadOnlyList<TestAttempt>> GetByTestIdAsync(Guid testId);
    Task AddAsync(TestAttempt attempt);
    Task UpdateAsync(TestAttempt attempt);
    Task AddAnswerAsync(StudentAnswer answer);
    Task UpdateAnswerAsync(StudentAnswer answer);
}