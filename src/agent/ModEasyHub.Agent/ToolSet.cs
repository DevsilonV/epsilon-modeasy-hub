using System.Text.Json;
using Microsoft.Extensions.AI;

namespace ModEasyHub.Agent;

/// <summary>What an agent can do. The model can only call these tools, which return text.</summary>
public sealed class ToolSet(params IEnumerable<AIFunction> tools)
{
    public IReadOnlyList<AIFunction> Tools { get; } = tools.ToList();

    /// <exception cref="ToolException">Unknown tool, invalid arguments, or the tool failed.</exception>
    public async Task<string> InvokeAsync(string name, IDictionary<string, object?>? arguments, CancellationToken ct)
    {
        var tool = Tools.FirstOrDefault(t => t.Name == name)
            ?? throw new ToolException($"there is no such tool. Available: {string.Join(", ", Tools.Select(t => t.Name))}.");
        try
        {
            // In another thread: tools read files, and the caller may be the interface.
            var result = await Task.Run(
                () => tool.InvokeAsync(new AIFunctionArguments(arguments), ct).AsTask(), ct).WaitAsync(ct);
            return result?.ToString() ?? "";
        }
        catch (Exception e) when (e is ArgumentException or JsonException)
        {
            throw new ToolException($"invalid arguments. They must follow this schema: {tool.JsonSchema}");
        }
        catch (Exception e) when (e is not (ToolException or OperationCanceledException))
        {
            // Without the message of the exception, which may contain a path.
            throw new ToolException("the tool failed: the data could not be read.");
        }
    }
}

/// <summary>A tool could not answer. The message is for the model.</summary>
public sealed class ToolException(string message) : Exception(message);
