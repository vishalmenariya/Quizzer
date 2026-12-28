using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Quizzer.Core.Common;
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

    private static readonly string SystemInstructionText =
        "You are an expert academic assessment writer. Generate high-quality multiple-choice questions " +
        "as strict JSON matching the requested schema. Rules: each question must be clear and self-contained " +
        $"(max {QuestionDetails.MaxTextLength} characters), have exactly 4 unique plain-text options (max {OptionRules.MaxTextLength} characters each), " +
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
        var requestJson = BuildRequestJson(prompt);

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(requestJson, Encoding.UTF8, "application/json")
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
        var focusInstruction = prompt.FocusArea is not null
            ? $" Focus specifically on: {prompt.FocusArea}."
            : string.Empty;

        var userPrompt =
            $"Generate {prompt.Count} {prompt.Difficulty} difficulty multiple-choice questions " +
            $"on the topic \"{prompt.TopicName}\".{focusInstruction}";

        var requestBody = new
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
                responseSchema = BuildResponseSchema()
            }
        };

        return JsonSerializer.Serialize(requestBody);
    }

    private static object BuildResponseSchema() => new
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
    };

    private void EnsureSuccessStatus(HttpStatusCode statusCode, string responseBody)
    {
        var statusCodeValue = (int)statusCode;
        if (statusCodeValue is >= 200 and <= 299)
            return;

        var errorDetail = ExtractErrorMessage(responseBody);
        var errorDetailSuffix = errorDetail is null ? string.Empty : $" Details: {errorDetail}";

        var errorMessage = statusCode switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                $"Gemini rejected the API key. Verify GEMINI_API_KEY and API permissions.{errorDetailSuffix}",
            HttpStatusCode.NotFound =>
                $"Gemini model '{_options.Model}' was not found. Update Gemini:Model in appsettings.json.{errorDetailSuffix}",
            HttpStatusCode.TooManyRequests =>
                $"Gemini rate limit or quota exceeded. Wait a moment and try again.{errorDetailSuffix}",
            _ => $"Gemini API returned HTTP {statusCodeValue} ({statusCode}).{errorDetailSuffix}"
        };

        throw new AiGenerationFailedException(errorMessage);
    }

    private static string? ExtractErrorMessage(string responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
            return null;

        var trimmedBody = responseBody.Trim();
        if (trimmedBody == "{}")
            return null;

        try
        {
            using var errorDocument = JsonDocument.Parse(trimmedBody);
            if (errorDocument.RootElement.ValueKind == JsonValueKind.Object
                && errorDocument.RootElement.TryGetProperty("error", out var errorElement)
                && errorElement.ValueKind == JsonValueKind.Object
                && errorElement.TryGetProperty("message", out var messageProperty)
                && messageProperty.ValueKind == JsonValueKind.String)
            {
                var extractedMessage = messageProperty.GetString()?.Trim();
                if (!string.IsNullOrEmpty(extractedMessage))
                    return Truncate(extractedMessage, MaxErrorDetailLength);
            }
        }
        catch (JsonException)
        {
            // Non-JSON error body; fall through to raw preview.
        }

        return Truncate(trimmedBody, MaxErrorDetailLength);
    }

    private static string Truncate(string text, int maxLength) =>
        text.Length <= maxLength ? text : $"{text[..maxLength]}...";

    private static IReadOnlyList<GeneratedQuestionDraft> ParseDraftsFromResponse(string responseBody)
    {
        var envelope = DeserializeOrThrow<GeminiEnvelope>(
            responseBody,
            "Gemini returned a response that could not be parsed.");

        var responseText = envelope?.Candidates?
            .FirstOrDefault()?
            .Content?
            .Parts?
            .FirstOrDefault()?
            .Text;

        if (string.IsNullOrWhiteSpace(responseText))
            throw new AiGenerationFailedException("Gemini returned an empty or blocked response.");

        var questionJson = StripCodeFences(responseText);
        var generatedBatch = DeserializeOrThrow<GeneratedBatchPayload>(
            questionJson,
            "Gemini did not return valid question JSON.");

        if (generatedBatch?.Questions is null || generatedBatch.Questions.Count == 0)
            throw new AiGenerationFailedException("Gemini returned zero questions.");

        return generatedBatch.Questions
            .Select(rawQuestion => new GeneratedQuestionDraft(
                rawQuestion?.QuestionText ?? string.Empty,
                (rawQuestion?.Options ?? new List<RawOption>())
                    .Select(rawOption => new GeneratedOptionDraft(
                        rawOption?.Text ?? string.Empty,
                        rawOption?.IsCorrect ?? false))
                    .ToList()))
            .ToList();
    }

    private static T? DeserializeOrThrow<T>(string json, string errorMessage)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new AiGenerationFailedException(errorMessage, ex);
        }
    }

    private static string StripCodeFences(string modelText)
    {
        var cleanedText = modelText.Trim();
        if (!cleanedText.StartsWith("```", StringComparison.Ordinal))
            return cleanedText;

        var firstNewlineIndex = cleanedText.IndexOf('\n');
        if (firstNewlineIndex >= 0)
            cleanedText = cleanedText[(firstNewlineIndex + 1)..];

        if (cleanedText.EndsWith("```", StringComparison.Ordinal))
            cleanedText = cleanedText[..^3];

        return cleanedText.Trim();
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