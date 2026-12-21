namespace Quizzer.Core.Exceptions;

public sealed class LeaderboardLockedException : DomainException
{
    public LeaderboardLockedException(DateTime unlocksAtUtc)
        : base($"Leaderboard is locked until the test ends at {unlocksAtUtc:u}.")
    {
    }
}