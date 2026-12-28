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
        Task.FromResult(_attempts.FirstOrDefault(attempt => attempt.Id == id));

    public Task<TestAttempt?> FindByTestAndStudentAsync(Guid testId, Guid studentId) =>
        Task.FromResult(_attempts.FirstOrDefault(attempt => attempt.TestId == testId && attempt.StudentId == studentId));

    public async Task<IReadOnlyList<TestAttempt>> GetByStudentIdAsync(Guid studentId)
    {
        var matchingAttempts = _attempts.Where(attempt => attempt.StudentId == studentId).ToList();
        await NavigationHydrator.SetAsync(
            matchingAttempts,
            nameof(TestAttempt.Test),
            attempt => (Guid?)attempt.TestId,
            id => _tests.FindByIdWithDetailsAsync(id));

        return matchingAttempts;
    }

    public async Task<IReadOnlyList<TestAttempt>> GetByTestIdAsync(Guid testId)
    {
        var matchingAttempts = _attempts.Where(attempt => attempt.TestId == testId).ToList();
        if (_users is not null)
        {
            await NavigationHydrator.SetAsync(
                matchingAttempts,
                nameof(TestAttempt.Student),
                attempt => (Guid?)attempt.StudentId,
                id => _users.FindByIdAsync(id));
        }

        return matchingAttempts;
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