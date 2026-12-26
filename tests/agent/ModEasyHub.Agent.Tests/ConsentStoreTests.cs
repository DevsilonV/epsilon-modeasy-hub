using ModEasyHub.Core.Tests.TestDoubles;

namespace ModEasyHub.Agent.Tests;

public sealed class ConsentStoreTests : IDisposable
{
    private static readonly Uri Provider = new("https://ai.example/v1/");

    private readonly TempDir _dir = new();

    public void Dispose() => _dir.Dispose();

    private ConsentStore Store => new(_dir.File("data/ai-consent.json"));

    [Fact]
    public void NeverAsked_IsNull() => Assert.Null(Store.Read(Provider));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Answer_IsRemembered(bool accepted)
    {
        Store.Save(Provider, accepted);

        Assert.Equal(accepted, Store.Read(new Uri("https://ai.example/v2/")));
    }

    /// <summary>The user agreed to send the data to one company, not to any.</summary>
    [Fact]
    public void AnotherProvider_MustBeAskedAgain()
    {
        Store.Save(Provider, true);

        Assert.Null(Store.Read(new Uri("https://other.example/v1/")));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("{}")]
    public void DamagedFile_IsAsIfNeverAsked(string content)
    {
        Directory.CreateDirectory(_dir.File("data"));
        File.WriteAllText(_dir.File("data/ai-consent.json"), content);

        Assert.Null(Store.Read(Provider));
    }

    /// <summary>The worst that happens is being asked again.</summary>
    [Fact]
    public void CannotSave_DoesNotThrow()
    {
        File.WriteAllText(_dir.File("data"), "a file where the folder should be");

        Store.Save(Provider, true);

        Assert.Null(Store.Read(Provider));
    }
}
