using ModEasyHub.Gui.Services;

namespace ModEasyHub.Gui.Tests.TestDoubles;

public sealed class FakeDialogService : IDialogService
{
    public string? PathToPick { get; set; }

    public int PickCalls { get; private set; }

    /// <summary>Si se asigna, PickExeAsync espera a que se complete (para probar la reentrada).</summary>
    public TaskCompletionSource<string?>? PickGate { get; set; }

    public List<(string Title, string Message)> Messages { get; } = [];

    public Task ShowMessageAsync(string title, string message)
    {
        Messages.Add((title, message));
        return Task.CompletedTask;
    }

    public Task<string?> PickExeAsync()
    {
        PickCalls++;
        return PickGate?.Task ?? Task.FromResult(PathToPick);
    }
}
