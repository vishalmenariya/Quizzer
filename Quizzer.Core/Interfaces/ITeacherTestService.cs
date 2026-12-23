using Quizzer.Core.Entities;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Interfaces;

public interface ITeacherTestService
{
    Task<Topic> CreateTopicAsync(string name, Guid actorId);
    Task<IReadOnlyList<Topic>> GetTopicsAsync();
    Task<Test> CreateTestAsync(CreateTestRequest request);
    Task<IReadOnlyList<Test>> GetTestsByTeacherAsync(Guid teacherId, bool includeArchived = false);
    Task<Test> GetTestDetailsAsync(Guid testId, Guid actorId);
    Task UpdateTestMetadataAsync(UpdateTestMetadataRequest request);
    Task RescheduleTestAsync(RescheduleTestRequest request);
    Task ArchiveTestAsync(Guid testId, Guid actorId);
    Task<Question> AddManualQuestionAsync(AddManualQuestionRequest request);
    Task UpdateQuestionDetailsAsync(UpdateQuestionRequest request);
    Task RemoveQuestionAsync(RemoveQuestionRequest request);
}