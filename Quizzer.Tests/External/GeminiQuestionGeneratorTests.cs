using System.Net;
using System.Text;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
using Quizzer.Core.ValueObjects;
using Quizzer.Data.External.Gemini;

namespace Quizzer.Tests.External;

public sealed class GeminiQuestionGeneratorTests
{
    private static readonly AiPromptSpec SamplePrompt = new("C#", QuestionDifficulty.Medium, 1);

    [Fact]
    public async Task GenerateAsync_ValidResponse_SendsKeyInHeaderAndParsesDrafts()
    {
        var innerJson = """
        {
          "questions": [
            {
              "questionText": "Which keyword prevents class inheritance in C#?",
              "options": [
                { "text": "sealed", "isCorrect": true },
                { "text": "virtual", "isCorrect": false },
                { "text": "override", "isCorrect": false },
                { "text": "protected", "isCorrect": false }
              ]
            }
          ]
        }
        """;

        var handler = new StubHttpMessageHandler((_, _) => CreateJsonResponse(HttpStatusCode.OK, WrapGeminiResponse(innerJson)));
        var generator = CreateGenerator(handler, apiKey: "test-secret-key");

        var drafts = await generator.GenerateAsync(SamplePrompt);

        var draft = Assert.Single(drafts);
        Assert.Equal("Which keyword prevents class inheritance in C#?", draft.QuestionText);
        Assert.Equal(4, draft.Options.Count);
        Assert.Single(draft.Options, option => option.IsCorrect && option.Text == "sealed");

        Assert.NotNull(handler.LastRequest);
        Assert.DoesNotContain("test-secret-key", handler.LastRequest.RequestUri?.ToString() ?? string.Empty);
        Assert.Equal("test-secret-key", handler.LastRequest.Headers.GetValues("x-goog-api-key").Single());
    }

    [Fact]
    public async Task GenerateAsync_MarkdownFencedJson_StripsFencesAndParses()
    {
        var fenced = "```json\n{\"questions\":[{\"questionText\":\"Q1?\",\"options\":[{\"text\":\"A\",\"isCorrect\":true},{\"text\":\"B\",\"isCorrect\":false}]}]}\n```";
        var handler = new StubHttpMessageHandler((_, _) => CreateJsonResponse(HttpStatusCode.OK, WrapGeminiResponse(fenced)));
        var generator = CreateGenerator(handler);

        var drafts = await generator.GenerateAsync(SamplePrompt);

        Assert.Single(drafts);
        Assert.Equal("Q1?", drafts[0].QuestionText);
    }

    [Fact]
    public async Task GenerateAsync_MissingApiKey_ThrowsBeforeCallingHttp()
    {
        var handler = new StubHttpMessageHandler((_, _) => CreateJsonResponse(HttpStatusCode.OK, "{}"));
        var generator = CreateGenerator(handler, apiKey: "");

        await Assert.ThrowsAsync<AiGenerationFailedException>(() => generator.GenerateAsync(SamplePrompt));
        Assert.Null(handler.LastRequest);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "API key")]
    [InlineData(HttpStatusCode.Forbidden, "API key")]
    [InlineData(HttpStatusCode.NotFound, "not found")]
    [InlineData(HttpStatusCode.TooManyRequests, "rate limit")]
    public async Task GenerateAsync_ErrorStatus_ThrowsDescriptiveException(HttpStatusCode status, string expectedText)
    {
        var handler = new StubHttpMessageHandler((_, _) => CreateJsonResponse(status, "{}"));
        var generator = CreateGenerator(handler);

        var exception = await Assert.ThrowsAsync<AiGenerationFailedException>(() => generator.GenerateAsync(SamplePrompt));
        Assert.Contains(expectedText, exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GenerateAsync_ErrorStatusWithJsonMessage_IncludesProviderDetail()
    {
        var errorBody = """{"error":{"code":404,"message":"Model retired. Use gemini-3.5-flash-lite."}}""";
        var handler = new StubHttpMessageHandler((_, _) => CreateJsonResponse(HttpStatusCode.NotFound, errorBody));
        var generator = CreateGenerator(handler);

        var exception = await Assert.ThrowsAsync<AiGenerationFailedException>(() => generator.GenerateAsync(SamplePrompt));
        Assert.Contains("Model retired", exception.Message);
    }

    [Fact]
    public async Task GenerateAsync_Timeout_ThrowsAiGenerationFailedException()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            throw new OperationCanceledException("Simulated timeout"));
        var generator = CreateGenerator(handler);

        var exception = await Assert.ThrowsAsync<AiGenerationFailedException>(() => generator.GenerateAsync(SamplePrompt));
        Assert.Contains("timed out", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GenerateAsync_NetworkFailure_ThrowsAiGenerationFailedException()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            throw new HttpRequestException("Host unreachable"));
        var generator = CreateGenerator(handler);

        var exception = await Assert.ThrowsAsync<AiGenerationFailedException>(() => generator.GenerateAsync(SamplePrompt));
        Assert.Contains("Could not reach Gemini API", exception.Message);
    }

    [Fact]
    public async Task GenerateAsync_InvalidOuterJson_ThrowsAiGenerationFailedException()
    {
        var handler = new StubHttpMessageHandler((_, _) => CreateJsonResponse(HttpStatusCode.OK, "not-json"));
        var generator = CreateGenerator(handler);

        await Assert.ThrowsAsync<AiGenerationFailedException>(() => generator.GenerateAsync(SamplePrompt));
    }

    [Fact]
    public async Task GenerateAsync_InvalidInnerJson_ThrowsAiGenerationFailedException()
    {
        var handler = new StubHttpMessageHandler((_, _) => CreateJsonResponse(HttpStatusCode.OK, WrapGeminiResponse("{broken")));
        var generator = CreateGenerator(handler);

        await Assert.ThrowsAsync<AiGenerationFailedException>(() => generator.GenerateAsync(SamplePrompt));
    }

    [Fact]
    public async Task GenerateAsync_EmptyQuestionsArray_ThrowsAiGenerationFailedException()
    {
        var handler = new StubHttpMessageHandler((_, _) => CreateJsonResponse(HttpStatusCode.OK, WrapGeminiResponse("{\"questions\":[]}")));
        var generator = CreateGenerator(handler);

        await Assert.ThrowsAsync<AiGenerationFailedException>(() => generator.GenerateAsync(SamplePrompt));
    }

    [Fact]
    public async Task GenerateAsync_EmptyCandidates_ThrowsAiGenerationFailedException()
    {
        var handler = new StubHttpMessageHandler((_, _) => CreateJsonResponse(HttpStatusCode.OK, "{\"candidates\":[]}"));
        var generator = CreateGenerator(handler);

        await Assert.ThrowsAsync<AiGenerationFailedException>(() => generator.GenerateAsync(SamplePrompt));
    }

    private static GeminiQuestionGenerator CreateGenerator(StubHttpMessageHandler handler, string apiKey = "dummy-key")
    {
        var httpClient = new HttpClient(handler);
        var options = new GeminiOptions
        {
            ApiKey = apiKey,
            Model = "gemini-3.1-flash-lite",
            BaseUrl = "https://generativelanguage.googleapis.com",
            TimeoutSeconds = 10
        };

        return new GeminiQuestionGenerator(httpClient, options);
    }

    private static HttpResponseMessage CreateJsonResponse(HttpStatusCode statusCode, string body) =>
        new(statusCode)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };

    private static string WrapGeminiResponse(string modelText)
    {
        var escapedModelText = System.Text.Json.JsonSerializer.Serialize(modelText);
        return $$"""
        {
          "candidates": [
            {
              "content": {
                "parts": [
                  { "text": {{escapedModelText}} }
                ]
              }
            }
          ]
        }
        """;
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> _responder;

        public HttpRequestMessage? LastRequest { get; private set; }

        public StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> responder)
        {
            _responder = responder;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.FromResult(_responder(request, cancellationToken));
        }
    }
}