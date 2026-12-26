using Microsoft.Extensions.AI;

namespace ModEasyHub.Agent.Tests.TestDoubles;

/// <summary>A model that gives the prepared answers, in order; the last one is repeated.</summary>
public sealed class FakeModel(params Func<CancellationToken, Task<ChatResponse>>[] answers) : IChatClient
{
    /// <summary>What was sent in each call: a copy, because the agent keeps adding messages.</summary>
    public List<(IReadOnlyList<ChatMessage> Messages, ChatOptions Options)> Requests { get; } = [];

    /// <summary>All the text that tools returned to the model.</summary>
    public string ToolResults => string.Join('\n', Requests[^1].Messages
        .SelectMany(m => m.Contents).OfType<FunctionResultContent>().Select(r => r.Result));

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        Requests.Add((messages.ToList(), options!));
        return answers[Math.Min(Requests.Count, answers.Length) - 1](cancellationToken);
    }

    public static Func<CancellationToken, Task<ChatResponse>> Says(string text) => Answer(new TextContent(text));

    public static Func<CancellationToken, Task<ChatResponse>> Calls(string tool, object? arguments = null) =>
        Answer(Call(tool, arguments));

    public static Func<CancellationToken, Task<ChatResponse>> Reports(params object[] findings) =>
        Calls("submit_report", new { findings });

    public static Func<CancellationToken, Task<ChatResponse>> Answer(params AIContent[] contents) => _ =>
        Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, contents))
        {
            Usage = new UsageDetails { InputTokenCount = 100, OutputTokenCount = 10 }
        });

    /// <summary>The arguments arrive as in reality: parsed from JSON.</summary>
    public static FunctionCallContent Call(string tool, object? arguments = null) => new(
        Guid.NewGuid().ToString(), tool,
        System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object?>>(
            System.Text.Json.JsonSerializer.Serialize(arguments ?? new { })));

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose() { }
}
