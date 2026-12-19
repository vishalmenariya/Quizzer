using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
using Quizzer.Tests.TestDoubles;

namespace Quizzer.Tests.Domain;

public sealed class TestScheduleTests
{
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc));

    [Fact]
    public void Constructor_StartTimeInPast_ThrowsInvalidTestScheduleException()
    {
        var pastStart = _clock.UtcNow.AddMinutes(-5);
        var end = _clock.UtcNow.AddHours(1);

        Assert.Throws<InvalidTestScheduleException>(() =>
            new TestSchedule(pastStart, end, durationMinutes: 30, _clock.UtcNow));
    }

    [Fact]
    public void Constructor_EndTimeBeforeStartTime_ThrowsInvalidTestScheduleException()
    {
        var start = _clock.UtcNow.AddHours(2);
        var end = _clock.UtcNow.AddHours(1);

        Assert.Throws<InvalidTestScheduleException>(() =>
            new TestSchedule(start, end, durationMinutes: 30, _clock.UtcNow));
    }

    [Fact]
    public void Constructor_WindowShorterThanDuration_ThrowsInvalidTestScheduleException()
    {
        var start = _clock.UtcNow.AddHours(1);
        var end = start.AddMinutes(20);

        Assert.Throws<InvalidTestScheduleException>(() =>
            new TestSchedule(start, end, durationMinutes: 30, _clock.UtcNow));
    }

    [Fact]
    public void DetermineStatusAt_BeforeStart_ReturnsScheduled()
    {
        var schedule = CreateUpcomingSchedule();

        var status = schedule.DetermineStatusAt(_clock.UtcNow);

        Assert.Equal(TestStatus.Scheduled, status);
    }

    [Fact]
    public void DetermineStatusAt_WithinWindow_ReturnsLive()
    {
        var schedule = CreateUpcomingSchedule();
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var status = schedule.DetermineStatusAt(_clock.UtcNow);

        Assert.Equal(TestStatus.Live, status);
    }

    [Fact]
    public void DetermineStatusAt_AfterEnd_ReturnsCompleted()
    {
        var schedule = CreateUpcomingSchedule();
        _clock.AdvanceBy(TimeSpan.FromHours(3));

        var status = schedule.DetermineStatusAt(_clock.UtcNow);

        Assert.Equal(TestStatus.Completed, status);
    }

    [Fact]
    public void CalculateEffectiveDeadline_WhenDurationFitsInWindow_ReturnsDurationDeadline()
    {
        var schedule = CreateUpcomingSchedule();
        var attemptStartedAt = schedule.StartTimeUtc.AddMinutes(10);

        var deadline = schedule.CalculateEffectiveDeadline(attemptStartedAt);

        Assert.Equal(attemptStartedAt.AddMinutes(30), deadline);
    }

    [Fact]
    public void CalculateEffectiveDeadline_WhenDurationExceedsWindow_CapsAtEndTime()
    {
        var schedule = CreateUpcomingSchedule();
        var attemptStartedAt = schedule.EndTimeUtc.AddMinutes(-10);

        var deadline = schedule.CalculateEffectiveDeadline(attemptStartedAt);

        Assert.Equal(schedule.EndTimeUtc, deadline);
    }

    private TestSchedule CreateUpcomingSchedule()
    {
        var start = _clock.UtcNow.AddHours(1);
        var end = start.AddHours(1);
        return new TestSchedule(start, end, durationMinutes: 30, _clock.UtcNow);
    }
}