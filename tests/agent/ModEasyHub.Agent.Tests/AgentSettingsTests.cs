namespace ModEasyHub.Agent.Tests;

public sealed class AgentSettingsTests
{
    private static AgentSettingsResult Read(string? key, string? endpoint, string? model) =>
        AgentSettings.FromEnvironment(name => name switch
        {
            "MODEASY_AI_KEY" => key,
            "MODEASY_AI_ENDPOINT" => endpoint,
            "MODEASY_AI_MODEL" => model,
            _ => null
        });

    [Fact]
    public void AllSet_ReturnsSettings()
    {
        var result = Read(" secret ", "https://ai.example/v1/", "flash");

        Assert.Equal(new AgentSettings("secret", new Uri("https://ai.example/v1/"), "flash"), result.Settings);
        Assert.Empty(result.MissingVariables);
    }

    [Fact]
    public void NoneSet_NamesTheThree()
    {
        var result = Read(null, "", "  ");

        Assert.Null(result.Settings);
        Assert.Equal(["MODEASY_AI_KEY", "MODEASY_AI_ENDPOINT", "MODEASY_AI_MODEL"], result.MissingVariables);
    }

    /// <summary>The key travels in every request, so plain http is only for a model in this computer.</summary>
    [Theory]
    [InlineData("not a url", false)]
    [InlineData("/v1", false)]
    [InlineData("file:///v1", false)]
    [InlineData("http://ai.example/v1", false)]
    [InlineData("http://localhost:11434/v1", true)]
    public void Endpoint_MustBeHttpsOrLocal(string endpoint, bool valid)
    {
        var result = Read("secret", endpoint, "flash");

        Assert.Equal(valid, result.Settings is not null);
        Assert.Equal(valid ? [] : ["MODEASY_AI_ENDPOINT"], result.MissingVariables);
    }

    [Fact]
    public void ToString_DoesNotShowTheKey() =>
        Assert.DoesNotContain("secret", Read("secret", "https://ai.example/", "flash").ToString());
}
