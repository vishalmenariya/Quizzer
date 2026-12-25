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

    public async Task AddAsync(Test test)
    {
        ArgumentNullException.ThrowIfNull(test);

        _db.Tests.Add(test);
        await _db.SaveChangesAsync();
    }

    public async Task UpdateAsync(Test test)
    {
        ArgumentNullException.ThrowIfNull(test);

        if (_db.Entry(test).State == EntityState.Detached)
            _db.Tests.Update(test);

        await _db.SaveChangesAsync();
    }

    public async Task AddQuestionAsync(Question question)
    {
        ArgumentNullException.ThrowIfNull(question);

        _db.Questions.Add(question);
        await _db.SaveChangesAsync();
    }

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