using Quizzer.Core.Exceptions;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Tests.Domain;

public sealed class TimeWindowTests
{
    private readonly DateTime _baseTime = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Constructor_EndTimeBeforeStartTime_ThrowsInvalidTestScheduleException()
    {
        var start = _baseTime.AddHours(2);
        var end = _baseTime.AddHours(1);

        Assert.Throws<InvalidTestScheduleException>(() => new TimeWindow(start, end));
    }

    [Fact]
    public void Constructor_EndTimeEqualToStartTime_ThrowsInvalidTestScheduleException()
    {
        Assert.Throws<InvalidTestScheduleException>(() => new TimeWindow(_baseTime, _baseTime));
    }
}