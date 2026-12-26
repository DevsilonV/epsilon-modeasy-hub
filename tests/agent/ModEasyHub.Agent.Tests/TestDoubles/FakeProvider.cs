using System.Net;
using System.Text;

namespace ModEasyHub.Agent.Tests.TestDoubles;

/// <summary>An AI provider without network: gives the prepared HTTP answers, in order; the last one is repeated.</summary>
public sealed class FakeProvider(params Func<HttpResponseMessage>[] answers) : HttpMessageHandler
{
    public List<string> Requests { get; } = [];

    public const string Report = """
        {"id":"1","object":"chat.completion","created":1,"model":"flash","choices":[{"index":0,"finish_reason":"tool_calls",
        "message":{"role":"assistant","content":null,"tool_calls":[{"id":"c9","type":"function",
        "function":{"name":"submit_report","arguments":"{\"findings\":[]}"}}]}}],
        "usage":{"prompt_tokens":5,"completion_tokens":2,"total_tokens":7}}
        """;

    public static Func<HttpResponseMessage> Json(HttpStatusCode status, string body, string? retryAfter = null) => () =>
    {
        var response = new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        if (retryAfter is not null)
            response.Headers.TryAddWithoutValidation("Retry-After", retryAfter);
        return response;
    };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Requests.Add(await request.Content!.ReadAsStringAsync(ct));
        return answers[Math.Min(Requests.Count, answers.Length) - 1]();
    }
}
