using Quizzer.Core.Common;

namespace Quizzer.Tests.TestDoubles;

public sealed class FakeClock : IClock
{
    public DateTime UtcNow { get; private set; }

    public FakeClock(DateTime initialUtc)
    {
        UtcNow = initialUtc;
    }

    public void AdvanceBy(TimeSpan duration)
    {
        UtcNow = UtcNow.Add(duration);
    }
}