using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Interfaces;

public interface IStudentTestService
{
    Task<IReadOnlyList<StudentTestListingItem>> GetAvailableTestsAsync(Guid studentId);
    Task<StudentAttemptSession> StartOrResumeAttemptAsync(Guid studentId, Guid testId);
    Task SaveAnswerAsync(Guid studentId, SaveAnswerRequest request);
    Task<AttemptSummary> SubmitAttemptAsync(Guid studentId, Guid attemptId);
    Task<IReadOnlyList<AttemptSummary>> GetStudentAttemptsAsync(Guid studentId);
    Task<int> AutoSubmitExpiredAttemptsAsync(Guid studentId);
}