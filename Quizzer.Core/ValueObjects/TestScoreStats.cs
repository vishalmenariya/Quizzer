namespace Quizzer.Core.ValueObjects;

public sealed record TestScoreStats(
    decimal AverageScore,
    decimal AveragePercentage,
    decimal HighestScore,
    decimal LowestScore,
    TimeSpan AverageTimeTaken);