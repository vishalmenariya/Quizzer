using Quizzer.Core.Exceptions;

namespace Quizzer.Core.ValueObjects;

public sealed record TimeWindow
{
    public DateTime StartUtc { get; }
    public DateTime EndUtc { get; }
    public double TotalMinutes => (EndUtc - StartUtc).TotalMinutes;

    public TimeWindow(DateTime startUtc, DateTime endUtc)
    {
        if (endUtc <= startUtc)
            throw new InvalidTestScheduleException("Test end time must be after start time.");

        StartUtc = startUtc;
        EndUtc = endUtc;
    }
}