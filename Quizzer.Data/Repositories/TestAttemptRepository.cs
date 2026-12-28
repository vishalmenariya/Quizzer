using Microsoft.EntityFrameworkCore;
using Quizzer.Core.Entities;
using Quizzer.Core.Interfaces;

namespace Quizzer.Data.Repositories;

public sealed class TestAttemptRepository : ITestAttemptRepository
{
    private readonly AppDbContext _db;

    public TestAttemptRepository(AppDbContext db)
    {
        _db = db;
    }

    public Task<TestAttempt?> FindByIdWithAnswersAsync(Guid id)
    {
        return _db.TestAttempts
            .Include(a => a.Answers)
            .FirstOrDefaultAsync(a => a.Id == id);
    }

    public Task<TestAttempt?> FindByTestAndStudentAsync(Guid testId, Guid studentId)
    {
        return _db.TestAttempts
            .Include(a => a.Answers)
            .FirstOrDefaultAsync(a => a.TestId == testId && a.StudentId == studentId);
    }

    public async Task<IReadOnlyList<TestAttempt>> GetByStudentIdAsync(Guid studentId)
    {
        return await _db.TestAttempts
            .AsSplitQuery()
            .Include(a => a.Answers)
            .Include(a => a.Test)
                .ThenInclude(t => t.Questions)
                    .ThenInclude(q => q.Options)
            .Where(a => a.StudentId == studentId)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<TestAttempt>> GetByTestIdAsync(Guid testId)
    {
        return await _db.TestAttempts
            .AsSplitQuery()
            .Include(a => a.Answers)
            .Include(a => a.Student)
            .Where(a => a.TestId == testId)
            .ToListAsync();
    }

    public Task AddAsync(TestAttempt attempt) => _db.SaveAddedAsync(attempt);

    public Task UpdateAsync(TestAttempt attempt) => _db.SaveUpdatedAsync(attempt);

    public Task AddAnswerAsync(StudentAnswer answer) => _db.SaveAddedAsync(answer);

    public Task UpdateAnswerAsync(StudentAnswer answer) => _db.SaveUpdatedAsync(answer);
}