using Microsoft.EntityFrameworkCore;
using Quizzer.Core.Entities;
using Quizzer.Core.Interfaces;

namespace Quizzer.Data.Repositories;

public sealed class TestRepository : ITestRepository
{
    private readonly AppDbContext _db;

    public TestRepository(AppDbContext db)
    {
        _db = db;
    }

    public Task<Test?> FindByIdAsync(Guid id)
    {
        return _db.Tests.FirstOrDefaultAsync(t => t.Id == id);
    }

    public Task<Test?> FindByIdWithDetailsAsync(Guid id)
    {
        return _db.Tests
            .Include(t => t.Questions)
                .ThenInclude(q => q.Options)
            .Include(t => t.Questions)
                .ThenInclude(q => q.Topic)
            .FirstOrDefaultAsync(t => t.Id == id);
    }

    public async Task<IReadOnlyList<Test>> GetAllAsync()
    {
        return await _db.Tests
            .AsNoTracking()
            .Include(t => t.CreatedByTeacher)
            .Include(t => t.Questions)
            .OrderByDescending(t => t.Schedule.StartTimeUtc)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<Test>> GetActiveByTeacherIdAsync(Guid teacherId)
    {
        return await QueryByTeacherId(teacherId)
            .Where(t => !t.IsArchived)
            .OrderByDescending(t => t.Schedule.StartTimeUtc)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<Test>> GetAllByTeacherIdAsync(Guid teacherId)
    {
        return await QueryByTeacherId(teacherId)
            .OrderByDescending(t => t.Schedule.StartTimeUtc)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<Test>> GetAvailableForStudentsAsync()
    {
        return await _db.Tests
            .AsNoTracking()
            .Include(t => t.Questions)
            .Where(t => !t.IsArchived && t.Questions.Any())
            .OrderBy(t => t.Schedule.StartTimeUtc)
            .ToListAsync();
    }

    public Task AddAsync(Test test) => _db.SaveAddedAsync(test);

    public Task UpdateAsync(Test test) => _db.SaveUpdatedAsync(test);

    public Task AddQuestionAsync(Question question) => _db.SaveAddedAsync(question);

    public async Task AddQuestionsAsync(IReadOnlyCollection<Question> questions)
    {
        ArgumentNullException.ThrowIfNull(questions);

        if (questions.Count == 0)
            return;

        _db.Questions.AddRange(questions);
        await _db.SaveChangesAsync();
    }

    public async Task RemoveQuestionAsync(Question question)
    {
        ArgumentNullException.ThrowIfNull(question);

        _db.Questions.Remove(question);
        await _db.SaveChangesAsync();
    }

    private IQueryable<Test> QueryByTeacherId(Guid teacherId)
    {
        return _db.Tests
            .AsNoTracking()
            .Include(t => t.Questions)
            .Where(t => t.CreatedByTeacherId == teacherId);
    }
}