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

    public async Task AddAsync(TestAttempt attempt)
    {
        ArgumentNullException.ThrowIfNull(attempt);

        _db.TestAttempts.Add(attempt);
        await _db.SaveChangesAsync();
    }

    public async Task UpdateAsync(TestAttempt attempt)
    {
        ArgumentNullException.ThrowIfNull(attempt);

        if (_db.Entry(attempt).State == EntityState.Detached)
            _db.TestAttempts.Update(attempt);

        await _db.SaveChangesAsync();
    }

    public async Task AddAnswerAsync(StudentAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(answer);

        _db.StudentAnswers.Add(answer);
        await _db.SaveChangesAsync();
    }

    public async Task UpdateAnswerAsync(StudentAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(answer);

        if (_db.Entry(answer).State == EntityState.Detached)
            _db.StudentAnswers.Update(answer);

        await _db.SaveChangesAsync();
    }
}