using Quizzer.Core.Entities;
using Quizzer.Core.Interfaces;

namespace Quizzer.Tests.TestDoubles;

public sealed class InMemoryTestRepository : ITestRepository
{
    private readonly List<Test> _tests = new();

    public Task<Test?> FindByIdAsync(Guid id) =>
        Task.FromResult(_tests.FirstOrDefault(t => t.Id == id));

    public Task<Test?> FindByIdWithDetailsAsync(Guid id) =>
        Task.FromResult(_tests.FirstOrDefault(t => t.Id == id));

    public Task<IReadOnlyList<Test>> GetActiveByTeacherIdAsync(Guid teacherId) =>
        QueryByTeacher(teacherId, includeArchived: false);

    public Task<IReadOnlyList<Test>> GetAllByTeacherIdAsync(Guid teacherId) =>
        QueryByTeacher(teacherId, includeArchived: true);

    public Task<IReadOnlyList<Test>> GetAvailableForStudentsAsync()
    {
        var results = _tests
            .Where(t => !t.IsArchived && t.Questions.Count > 0)
            .OrderBy(t => t.Schedule.StartTimeUtc)
            .ToList();

        return Task.FromResult<IReadOnlyList<Test>>(results);
    }

    public Task AddAsync(Test test)
    {
        _tests.Add(test);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Test test) => Task.CompletedTask;

    // Test.AddQuestion and Test.RemoveQuestion already mutate the in-memory collection.
    public Task AddQuestionAsync(Question question) => Task.CompletedTask;

    public Task RemoveQuestionAsync(Question question) => Task.CompletedTask;

    private Task<IReadOnlyList<Test>> QueryByTeacher(Guid teacherId, bool includeArchived)
    {
        var results = _tests
            .Where(t => t.CreatedByTeacherId == teacherId && (includeArchived || !t.IsArchived))
            .OrderByDescending(t => t.Schedule.StartTimeUtc)
            .ToList();

        return Task.FromResult<IReadOnlyList<Test>>(results);
    }
}