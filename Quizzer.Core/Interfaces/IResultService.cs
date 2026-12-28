using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Interfaces;

public interface IResultService
{
    Task<AttemptResultView> GetStudentAttemptResultAsync(Guid studentId, Guid attemptId);
    Task<IReadOnlyList<CompletedTestListingItem>> GetCompletedTestsForLeaderboardAsync(Guid studentId);
    Task<LeaderboardView> GetLeaderboardAsync(Guid actorId, Guid testId);
    Task<TeacherTestReport> GetTeacherTestReportAsync(Guid actorId, Guid testId);
}