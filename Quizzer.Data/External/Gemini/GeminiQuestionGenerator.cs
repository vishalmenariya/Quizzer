using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Data.External.Gemini;

public sealed class GeminiQuestionGenerator : IAiQuestionGenerator
{
    private const int MaxErrorDetailLength = 300;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private const string SystemInstructionText =
        "You are an expert academic assessment writer. Generate high-quality multiple-choice questions " +
        "as strict JSON matching the requested schema. Rules: each question must be clear and self-contained " +
        "(max 1000 characters), have exactly 4 unique plain-text options (max 500 characters each), " +
        "and have exactly one option with isCorrect set to true. Do not prefix options with A/B/C/D or numbers.";

    private readonly HttpClient _httpClient;
    private readonly GeminiOptions _options;

    public GeminiQuestionGenerator(HttpClient httpClient, GeminiOptions options)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(options);

        _httpClient = httpClient;
        _options = options;
    }

    public async Task<IReadOnlyList<GeneratedQuestionDraft>> GenerateAsync(
        AiPromptSpec prompt,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        EnsureConfigured();

        var endpoint = BuildEndpointUri();
        var payload = BuildRequestJson(prompt);

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json")
        };
        request.Headers.Add("x-goog-api-key", _options.ApiKey);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));

        try
        {
            using var response = await _httpClient.SendAsync(request, timeoutCts.Token);
            var responseBody = await response.Content.ReadAsStringAsync(timeoutCts.Token);

            EnsureSuccessStatus(response.StatusCode, responseBody);
            return ParseDraftsFromResponse(responseBody);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AiGenerationFailedException(
                $"Gemini request timed out after {_options.TimeoutSeconds} seconds.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new AiGenerationFailedException(
                $"Could not reach Gemini API: {ex.Message}", ex);
        }
    }

    private void EnsureConfigured()
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
            throw new AiGenerationFailedException(
                "Gemini API key is not configured. Set the GEMINI_API_KEY environment variable and restart the app.");

        if (string.IsNullOrWhiteSpace(_options.Model))
            throw new AiGenerationFailedException("Gemini model name is not configured in appsettings.json.");

        if (!Uri.TryCreate(_options.BaseUrl, UriKind.Absolute, out _))
            throw new AiGenerationFailedException("Gemini BaseUrl in appsettings.json is invalid.");

        if (_options.TimeoutSeconds <= 0)
            throw new AiGenerationFailedException("Gemini TimeoutSeconds must be greater than zero.");
    }

    private Uri BuildEndpointUri()
    {
        var baseUrl = _options.BaseUrl.TrimEnd('/');
        var model = Uri.EscapeDataString(_options.Model.Trim());
        return new Uri($"{baseUrl}/v1beta/models/{model}:generateContent");
    }

    private static string BuildRequestJson(AiPromptSpec prompt)
    {
        var focusLine = prompt.FocusArea is not null
            ? $" Focus specifically on: {prompt.FocusArea}."
            : string.Empty;

        var userPrompt =
            $"Generate {prompt.Count} {prompt.Difficulty} difficulty multiple-choice questions " +
            $"on the topic \"{prompt.TopicName}\".{focusLine}";

        var body = new
        {
            systemInstruction = new
            {
                parts = new[] { new { text = SystemInstructionText } }
            },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = userPrompt } }
                }
            },
            generationConfig = new
            {
                temperature = 0.4,
                responseMimeType = "application/json",
                responseSchema = new
                {
                    type = "OBJECT",
                    properties = new
                    {
                        questions = new
                        {
                            type = "ARRAY",
                            items = new
                            {
                                type = "OBJECT",
                                properties = new
                                {
                                    questionText = new { type = "STRING" },
                                    options = new
                                    {
                                        type = "ARRAY",
                                        items = new
                                        {
                                            type = "OBJECT",
                                            properties = new
                                            {
                                                text = new { type = "STRING" },
                                                isCorrect = new { type = "BOOLEAN" }
                                            },
                                            required = new[] { "text", "isCorrect" }
                                        }
                                    }
                                },
                                required = new[] { "questionText", "options" }
                            }
                        }
                    },
                    required = new[] { "questions" }
                }
            }
        };

        return JsonSerializer.Serialize(body);
    }

    private void EnsureSuccessStatus(HttpStatusCode statusCode, string responseBody)
    {
        var code = (int)statusCode;
        if (code is >= 200 and <= 299)
            return;

        var detail = ExtractErrorMessage(responseBody);
        var suffix = detail is null ? string.Empty : $" Details: {detail}";

        var message = statusCode switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                $"Gemini rejected the API key. Verify GEMINI_API_KEY and API permissions.{suffix}",
            HttpStatusCode.NotFound =>
                $"Gemini model '{_options.Model}' was not found. Update Gemini:Model in appsettings.json.{suffix}",
            HttpStatusCode.TooManyRequests =>
                $"Gemini rate limit or quota exceeded. Wait a moment and try again.{suffix}",
            _ => $"Gemini API returned HTTP {code} ({statusCode}).{suffix}"
        };

        throw new AiGenerationFailedException(message);
    }

    private static string? ExtractErrorMessage(string responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
            return null;

        var trimmed = responseBody.Trim();
        if (trimmed == "{}")
            return null;

        try
        {
            using var doc = JsonDocument.Parse(trimmed);
            if (doc.RootElement.TryGetProperty("error", out var errorObj)
                && errorObj.TryGetProperty("message", out var messageProp)
                && messageProp.ValueKind == JsonValueKind.String)
            {
                return Truncate(messageProp.GetString()!.Trim(), MaxErrorDetailLength);
            }
        }
        catch (JsonException)
        {
            // Non-JSON error body; fall through to raw preview.
        }

        return Truncate(trimmed, MaxErrorDetailLength);
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : $"{value[..maxLength]}...";

    private static IReadOnlyList<GeneratedQuestionDraft> ParseDraftsFromResponse(string responseBody)
    {
        GeminiEnvelope? envelope;
        try
        {
            envelope = JsonSerializer.Deserialize<GeminiEnvelope>(responseBody, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new AiGenerationFailedException("Gemini returned a response that could not be parsed.", ex);
        }

        var text = envelope?.Candidates?
            .FirstOrDefault()?
            .Content?
            .Parts?
            .FirstOrDefault()?
            .Text;

        if (string.IsNullOrWhiteSpace(text))
            throw new AiGenerationFailedException("Gemini returned an empty or blocked response.");

        var json = StripCodeFences(text);
        GeneratedBatchPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<GeneratedBatchPayload>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new AiGenerationFailedException("Gemini did not return valid question JSON.", ex);
        }

        if (payload?.Questions is null || payload.Questions.Count == 0)
            throw new AiGenerationFailedException("Gemini returned zero questions.");

        return payload.Questions
            .Select(q => new GeneratedQuestionDraft(
                q?.QuestionText ?? string.Empty,
                (q?.Options ?? new List<RawOption>())
                    .Select(o => new GeneratedOptionDraft(o?.Text ?? string.Empty, o?.IsCorrect ?? false))
                    .ToList()))
            .ToList();
    }

    private static string StripCodeFences(string raw)
    {
        var trimmed = raw.Trim();
        if (!trimmed.StartsWith("```", StringComparison.Ordinal))
            return trimmed;

        var firstNewline = trimmed.IndexOf('\n');
        if (firstNewline >= 0)
            trimmed = trimmed[(firstNewline + 1)..];

        if (trimmed.EndsWith("```", StringComparison.Ordinal))
            trimmed = trimmed[..^3];

        return trimmed.Trim();
    }

    private sealed class GeminiEnvelope
    {
        [JsonPropertyName("candidates")]
        public List<GeminiCandidate>? Candidates { get; init; }
    }

    private sealed class GeminiCandidate
    {
        [JsonPropertyName("content")]
        public GeminiContent? Content { get; init; }
    }

    private sealed class GeminiContent
    {
        [JsonPropertyName("parts")]
        public List<GeminiPart>? Parts { get; init; }
    }

    private sealed class GeminiPart
    {
        [JsonPropertyName("text")]
        public string? Text { get; init; }
    }

    private sealed class GeneratedBatchPayload
    {
        [JsonPropertyName("questions")]
        public List<RawQuestion>? Questions { get; init; }
    }

    private sealed class RawQuestion
    {
        [JsonPropertyName("questionText")]
        public string? QuestionText { get; init; }

        [JsonPropertyName("options")]
        public List<RawOption>? Options { get; init; }
    }

    private sealed class RawOption
    {
        [JsonPropertyName("text")]
        public string? Text { get; init; }

        [JsonPropertyName("isCorrect")]
        public bool? IsCorrect { get; init; }
    }
}