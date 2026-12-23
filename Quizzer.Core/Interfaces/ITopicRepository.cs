using Quizzer.Core.Entities;

namespace Quizzer.Core.Interfaces;

public interface ITopicRepository
{
    Task<Topic?> FindByIdAsync(Guid id);
    Task<bool> ExistsByNormalizedNameAsync(string normalizedName);
    Task<IReadOnlyList<Topic>> GetAllAsync();
    Task AddAsync(Topic topic);
}