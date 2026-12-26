using System.Net;
using Microsoft.Extensions.AI;
using ModEasyHub.Agent.Tests.TestDoubles;
using static ModEasyHub.Agent.Tests.TestDoubles.FakeProvider;

namespace ModEasyHub.Agent.Tests;

/// <summary>The agent with the real OpenAI-compatible client and a fake server.</summary>
public sealed class ModelClientTests
{
    private const string Key = "sk-secret-123";

    private static async Task<AgentResult> Run(FakeProvider provider, IProgress<AgentProgress>? progress = null)
    {
        var client = ModelClient.Create(new AgentSettings(Key, new Uri("https://ai.example/v1/"), "flash"), provider);
        var tools = new ToolSet(AIFunctionFactory.Create(() => "Hi", "read_log"));
        return await new AgentRunner(client).RunAsync(
            new AgentDefinition("I", "G", TimeSpan.FromSeconds(30)), tools, progress, default);
    }

    [Fact]
    public async Task Report_IsRead()
    {
        var provider = new FakeProvider(Json(HttpStatusCode.OK, Report));

        var result = await Run(provider);

        Assert.NotNull(result.Report);
        Assert.Equal(new AgentUsage(1, 5, 2), result.Usage);
        Assert.Contains("\"flash\"", Assert.Single(provider.Requests));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "bad key", AgentError.KeyRejected)]
    [InlineData(HttpStatusCode.Forbidden, "bad key", AgentError.KeyRejected)]
    [InlineData(HttpStatusCode.BadRequest, "API key not valid. Please pass a valid API key.", AgentError.KeyRejected)] // Gemini.
    [InlineData(HttpStatusCode.BadRequest, "bad schema", AgentError.ProviderError)]
    [InlineData(HttpStatusCode.NotFound, "no such model", AgentError.ProviderError)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "overloaded", AgentError.ProviderError)]
    public async Task ErrorStatus_IsExplained_WithoutTheKey(HttpStatusCode status, string message, AgentError expected)
    {
        var provider = new FakeProvider(Json(status, $$$"""{"error":{"message":"{{{message}}} ({{{Key}}})"}}"""));

        var result = await Run(provider);

        Assert.Equal(expected, result.Error);
        Assert.Single(provider.Requests);
        Assert.DoesNotContain(Key, result.ToString());
    }

    [Fact]
    public async Task AnswerThatIsNotJson_IsAProviderError() =>
        Assert.Equal(AgentError.ProviderError, (await Run(new FakeProvider(Json(HttpStatusCode.OK, "<html>")))).Error);

    [Theory]
    [InlineData("0", "{}")]
    [InlineData(null, """[{"error":{"details":[{"retryDelay":"0.01s"}]}}]""")] // Gemini says it in the body.
    public async Task RateLimit_IsRetriedOnce(string? retryAfter, string body)
    {
        var provider = new FakeProvider(Json(HttpStatusCode.TooManyRequests, body, retryAfter), Json(HttpStatusCode.OK, Report));

        Assert.NotNull((await Run(provider)).Report);
        Assert.Equal(2, provider.Requests.Count);
    }

    [Theory]
    [InlineData("0", 2)] // Again after waiting.
    [InlineData("3600", 1)] // It does not fit in the time left: no point in waiting.
    public async Task RateLimit_ThatDoesNotEnd_IsAnError(string retryAfter, int requests)
    {
        var provider = new FakeProvider(Json(HttpStatusCode.TooManyRequests, "{}", retryAfter));

        Assert.Equal(AgentError.RateLimited, (await Run(provider)).Error);
        Assert.Equal(requests, provider.Requests.Count);
    }

    [Fact]
    public async Task RateLimit_TellsHowLongItWaits_AndWhenItGoesOn()
    {
        var progress = new Recorder();

        await Run(new FakeProvider(Json(HttpStatusCode.TooManyRequests, "{}", "0.01"), Json(HttpStatusCode.OK, Report)), progress);

        Assert.Equal([new AgentProgress(Wait: TimeSpan.FromSeconds(0.01)), new AgentProgress()], progress.Reports);
    }

    /// <summary>It gives up at once, so there is no wait to tell.</summary>
    [Fact]
    public async Task RateLimit_ThatIsTooLong_DoesNotSayThatItWaits()
    {
        var progress = new Recorder();

        await Run(new FakeProvider(Json(HttpStatusCode.TooManyRequests, "{}", "3600")), progress);

        Assert.Empty(progress.Reports);
    }

    private sealed class Recorder : IProgress<AgentProgress>
    {
        public List<AgentProgress> Reports { get; } = [];

        public void Report(AgentProgress value) => Reports.Add(value);
    }

    /// <summary>Gemini adds a signature to its tool calls and rejects the next request if it does not come back.</summary>
    [Fact]
    public async Task ExtraDataOfAToolCall_IsSentBack()
    {
        const string call = """
            {"id":"1","object":"chat.completion","created":1,"model":"flash","choices":[{"index":0,"finish_reason":"tool_calls",
            "message":{"role":"assistant","content":null,"tool_calls":[{"id":"c1","type":"function",
            "extra_content":{"google":{"thought_signature":"SIGNATURE"}},
            "function":{"name":"read_log","arguments":"{}"}}]}}]}
            """;
        var provider = new FakeProvider(Json(HttpStatusCode.OK, call), Json(HttpStatusCode.OK, Report));

        Assert.NotNull((await Run(provider)).Report);
        Assert.Contains("SIGNATURE", provider.Requests[1]);
        Assert.Contains("\"tool_call_id\":\"c1\"", provider.Requests[1]);
    }
}
