using Quizzer.Core.Entities;
using Quizzer.Core.Interfaces;

namespace Quizzer.Tests.TestDoubles;

public sealed class InMemoryTestAttemptRepository : ITestAttemptRepository
{
    private readonly List<TestAttempt> _attempts = new();
    private readonly InMemoryTestRepository _tests;
    private readonly InMemoryUserRepository? _users;

    public InMemoryTestAttemptRepository(
        InMemoryTestRepository tests,
        InMemoryUserRepository? users = null)
    {
        _tests = tests;
        _users = users;
    }

    public Task<TestAttempt?> FindByIdWithAnswersAsync(Guid id) =>
        Task.FromResult(_attempts.FirstOrDefault(a => a.Id == id));

    public Task<TestAttempt?> FindByTestAndStudentAsync(Guid testId, Guid studentId) =>
        Task.FromResult(_attempts.FirstOrDefault(a => a.TestId == testId && a.StudentId == studentId));

    public async Task<IReadOnlyList<TestAttempt>> GetByStudentIdAsync(Guid studentId)
    {
        var results = _attempts.Where(a => a.StudentId == studentId).ToList();
        await NavigationHydrator.SetAsync(
            results,
            nameof(TestAttempt.Test),
            a => (Guid?)a.TestId,
            id => _tests.FindByIdWithDetailsAsync(id));

        return results;
    }

    public async Task<IReadOnlyList<TestAttempt>> GetByTestIdAsync(Guid testId)
    {
        var results = _attempts.Where(a => a.TestId == testId).ToList();
        if (_users is not null)
        {
            await NavigationHydrator.SetAsync(
                results,
                nameof(TestAttempt.Student),
                a => (Guid?)a.StudentId,
                id => _users.FindByIdAsync(id));
        }

        return results;
    }

    public Task AddAsync(TestAttempt attempt)
    {
        _attempts.Add(attempt);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(TestAttempt attempt) => Task.CompletedTask;

    public Task AddAnswerAsync(StudentAnswer answer) => Task.CompletedTask;

    public Task UpdateAnswerAsync(StudentAnswer answer) => Task.CompletedTask;
}