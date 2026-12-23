using Microsoft.EntityFrameworkCore;
using Quizzer.Core.Entities;
using Quizzer.Core.Interfaces;

namespace Quizzer.Data.Repositories;

public sealed class TopicRepository : ITopicRepository
{
    private readonly AppDbContext _db;

    public TopicRepository(AppDbContext db)
    {
        _db = db;
    }

    public Task<Topic?> FindByIdAsync(Guid id)
    {
        return _db.Topics.FirstOrDefaultAsync(t => t.Id == id);
    }

    public Task<bool> ExistsByNormalizedNameAsync(string normalizedName)
    {
        return _db.Topics.AnyAsync(t => t.NormalizedName == normalizedName);
    }

    public async Task<IReadOnlyList<Topic>> GetAllAsync()
    {
        return await _db.Topics
            .AsNoTracking()
            .OrderBy(t => t.Name)
            .ToListAsync();
    }

    public async Task AddAsync(Topic topic)
    {
        ArgumentNullException.ThrowIfNull(topic);

        _db.Topics.Add(topic);
        await _db.SaveChangesAsync();
    }
}