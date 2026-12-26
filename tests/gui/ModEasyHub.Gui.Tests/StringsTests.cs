using System.Reflection;
using ModEasyHub.Gui.Resources;

namespace ModEasyHub.Gui.Tests;

public sealed class StringsTests
{
    [Fact]
    public void EveryStringKey_IsNonEmpty()
    {
        var props = typeof(Strings).GetProperties(BindingFlags.Public | BindingFlags.Static)
                                   .Where(p => p.PropertyType == typeof(string))
                                   .ToList();

        Assert.Equal(119, props.Count);
        foreach (var p in props)
            Assert.False(string.IsNullOrWhiteSpace((string?)p.GetValue(null)), p.Name);
    }

    [Fact]
    public void AddGameButton_IsExactEnglishText() => Assert.Equal("+ Add game", Strings.AddGameButton);
}
