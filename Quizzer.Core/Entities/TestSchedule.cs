using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;

namespace Quizzer.Core.Entities;

public sealed class TestSchedule
{
    public DateTime StartTimeUtc { get; private set; }
    public DateTime EndTimeUtc { get; private set; }
    public int DurationMinutes { get; private set; }

    private TestSchedule()
    {
    }

    public TestSchedule(DateTime startTimeUtc, DateTime endTimeUtc, int durationMinutes, DateTime currentUtc)
    {
        EnsureValidWindow(startTimeUtc, endTimeUtc, durationMinutes, currentUtc);

        StartTimeUtc = startTimeUtc;
        EndTimeUtc = endTimeUtc;
        DurationMinutes = durationMinutes;
    }

    public TestStatus DetermineStatusAt(DateTime currentUtc)
    {
        if (currentUtc < StartTimeUtc)
            return TestStatus.Scheduled;

        if (currentUtc <= EndTimeUtc)
            return TestStatus.Live;

        return TestStatus.Completed;
    }

    public bool HasStarted(DateTime currentUtc) => currentUtc >= StartTimeUtc;

    public bool HasEnded(DateTime currentUtc) => currentUtc > EndTimeUtc;

    public DateTime CalculateEffectiveDeadline(DateTime attemptStartedUtc)
    {
        var durationDeadline = attemptStartedUtc.AddMinutes(DurationMinutes);
        return durationDeadline < EndTimeUtc ? durationDeadline : EndTimeUtc;
    }

    private static void EnsureValidWindow(
        DateTime startUtc,
        DateTime endUtc,
        int durationMinutes,
        DateTime currentUtc)
    {
        if (startUtc <= currentUtc)
            throw new InvalidTestScheduleException("Test start time must be in the future.");

        if (endUtc <= startUtc)
            throw new InvalidTestScheduleException("Test end time must be after start time.");

        if (durationMinutes <= 0)
            throw new InvalidTestScheduleException("Test duration must be greater than zero.");

        if ((endUtc - startUtc).TotalMinutes < durationMinutes)
            throw new InvalidTestScheduleException("Test window cannot be shorter than the duration.");
    }
}