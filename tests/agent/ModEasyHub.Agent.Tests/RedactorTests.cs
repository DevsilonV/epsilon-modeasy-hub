namespace ModEasyHub.Agent.Tests;

public sealed class RedactorTests
{
    [Theory]
    [InlineData("at /home/ana/games/REPO", "at /home/<user>/games/REPO")]
    [InlineData(@"C:\Users\ana\AppData", @"C:\Users\<user>\AppData")]
    [InlineData(@"C:\Users\Ana Gil\AppData", @"C:\Users\<user>\AppData")]
    [InlineData("C:/Users/ana/AppData", "C:/Users/<user>/AppData")]
    [InlineData(@"c:\\users\\ana\\AppData", @"c:\\users\\<user>\\AppData")]
    [InlineData(@"Z:\home\ana\games", @"Z:\home\<user>\games")]
    [InlineData("/run/media/ana/disk/REPO", "/run/media/<user>/disk/REPO")]
    [InlineData("home is /home/ana", "home is /home/<user>")]
    [InlineData("/home/ana: not found", "/home/<user>: not found")]
    public void Paths_HideTheUser(string text, string expected) => Assert.Equal(expected, Redactor.Clean(text));

    [Theory]
    [InlineData("Steam - User ID: 76561190000000001", "Steam - User ID: <steam-id>")]
    [InlineData("Unity - Player ID: aB3xYz-9_k", "Unity - Player ID: <player-id>")]
    [InlineData("Unity - Installation ID: 0123da85-016b-ac14-88df-aca6a9d9a93f", "Unity - Installation ID: <installation-id>")]
    [InlineData("PlayerId=aB3xYz", "PlayerId=<player-id>")]
    public void Identifiers_AreHidden(string text, string expected) => Assert.Equal(expected, Redactor.Clean(text));

    [Fact]
    public void SeveralLines_AllAreCleaned_AndTheRestStays() =>
        Assert.Equal(
            "/home/<user>/a\n[Error] SteamManager.Awake 6000.3.28.4218392\n/home/<user>/b",
            Redactor.Clean("/home/ana/a\n[Error] SteamManager.Awake 6000.3.28.4218392\n/home/ana/b"));
}
