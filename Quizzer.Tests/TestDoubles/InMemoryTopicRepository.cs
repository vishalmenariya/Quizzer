using Quizzer.Core.Entities;
using Quizzer.Core.Interfaces;

namespace Quizzer.Tests.TestDoubles;

public sealed class InMemoryTopicRepository : ITopicRepository
{
    private readonly List<Topic> _topics = new();

    public Task<Topic?> FindByIdAsync(Guid id) =>
        Task.FromResult(_topics.FirstOrDefault(t => t.Id == id));

    public Task<bool> ExistsByNormalizedNameAsync(string normalizedName) =>
        Task.FromResult(_topics.Any(t => t.NormalizedName == normalizedName));

    public Task<IReadOnlyList<Topic>> GetAllAsync() =>
        Task.FromResult<IReadOnlyList<Topic>>(_topics.OrderBy(t => t.Name).ToList());

    public Task AddAsync(Topic topic)
    {
        _topics.Add(topic);
        return Task.CompletedTask;
    }
}