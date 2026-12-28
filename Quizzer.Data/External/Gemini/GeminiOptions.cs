namespace Quizzer.Data.External.Gemini;

public sealed class GeminiOptions
{
    public const string SectionName = "Gemini";
    public const int DefaultTimeoutSeconds = 60;
    public const string DefaultModel = "gemini-3.1-flash-lite";
    public const string DefaultBaseUrl = "https://generativelanguage.googleapis.com";

    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = DefaultModel;
    public string BaseUrl { get; set; } = DefaultBaseUrl;
    public int TimeoutSeconds { get; set; } = DefaultTimeoutSeconds;
}