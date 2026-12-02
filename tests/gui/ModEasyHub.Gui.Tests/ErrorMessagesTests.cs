using ModEasyHub.Core.Games;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Tests;

public sealed class ErrorMessagesTests
{
    [Theory]
    [InlineData(GameLibraryError.NotExeFile, "Please select an .exe file.")]
    [InlineData(GameLibraryError.FileNotFound, "The selected file does not exist.")]
    [InlineData(GameLibraryError.AlreadyAdded, "This game is already added.")]
    [InlineData(GameLibraryError.GameNotInList, "This game is no longer in the list.")]
    [InlineData(GameLibraryError.SaveFailed, "The games list could not be saved. Your changes may be lost if the app closes.")]
    [InlineData(GameLibraryError.LoadFailed, "The games list could not be loaded. Your saved games have not been changed.")]
    public void For_MapsEveryError(GameLibraryError error, string text)
    {
        Assert.Equal(text, ErrorMessages.For(error));
    }

    [Fact]
    public void For_CoversEveryEnumValue()
    {
        foreach (var error in Enum.GetValues<GameLibraryError>())
            Assert.False(string.IsNullOrWhiteSpace(ErrorMessages.For(error)), error.ToString());
    }
}
