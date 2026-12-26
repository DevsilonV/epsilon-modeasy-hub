using System.ClientModel;
using System.ClientModel.Primitives;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat;

namespace ModEasyHub.Agent;

/// <summary>Connects to any provider with an API compatible with OpenAI's.</summary>
public static class ModelClient
{
    public static IChatClient Create(AgentSettings settings) => Create(settings, new HttpClientHandler());

    /// <summary>Same as <see cref="Create(AgentSettings)"/> with another connection, so tests need no network.</summary>
    internal static IChatClient Create(AgentSettings settings, HttpMessageHandler handler)
    {
        var options = new OpenAIClientOptions
        {
            Endpoint = settings.Endpoint,
            // AgentRunner has its own time limit and retries: here they would add up.
            Transport = new HttpClientPipelineTransport(new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan }),
            NetworkTimeout = Timeout.InfiniteTimeSpan,
            RetryPolicy = new ClientRetryPolicy(0)
        };
        var client = new OpenAIClient(new ApiKeyCredential(settings.Key), options).GetChatClient(settings.Model);
        return new OriginalMessagesClient(client.AsIChatClient());
    }

    /// <summary>
    /// Makes the model's answers go back to it exactly as they came. Gemini adds a signature to its tool calls
    /// ("extra_content") that the library drops, and some of its models reject the conversation without it.
    /// </summary>
    private sealed class OriginalMessagesClient(IChatClient inner) : DelegatingChatClient(inner)
    {
        public override async Task<ChatResponse> GetResponseAsync(
            IEnumerable<Microsoft.Extensions.AI.ChatMessage> messages, ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            var response = await base.GetResponseAsync(messages, options, cancellationToken);
            if (response is { RawRepresentation: ChatCompletion completion, Messages: [var message] })
                message.RawRepresentation = new AssistantChatMessage(completion);
            return response;
        }
    }
}
