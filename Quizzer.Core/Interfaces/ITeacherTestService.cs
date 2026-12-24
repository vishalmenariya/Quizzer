using Quizzer.Core.Entities;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Interfaces;

public interface ITeacherTestService
{
    Task<Topic> CreateTopicAsync(Guid actorId, string name);
    Task<IReadOnlyList<Topic>> GetTopicsAsync();
    Task<Test> CreateTestAsync(Guid actorId, CreateTestRequest request);
    Task<IReadOnlyList<Test>> GetActiveTestsByTeacherAsync(Guid teacherId);
    Task<IReadOnlyList<Test>> GetAllTestsByTeacherAsync(Guid teacherId);
    Task<Test> GetTestDetailsAsync(Guid actorId, Guid testId);
    Task UpdateTestMetadataAsync(Guid actorId, UpdateTestMetadataRequest request);
    Task RescheduleTestAsync(Guid actorId, RescheduleTestRequest request);
    Task ArchiveTestAsync(Guid actorId, Guid testId);
    Task<Question> AddManualQuestionAsync(Guid actorId, AddManualQuestionRequest request);
    Task UpdateQuestionDetailsAsync(Guid actorId, UpdateQuestionRequest request);
    Task RemoveQuestionAsync(Guid actorId, RemoveQuestionRequest request);
}