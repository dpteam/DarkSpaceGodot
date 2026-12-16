using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты честной подписи «Продолжить»: без сохранения кнопка недоступна и
/// явно сообщает об этом, с сохранением поясняет точку старта и состав данных.
/// </summary>
public sealed class MenuContinueLabelTests
{
    [Fact]
    public void WithoutSave_IsDisabledAndHonest()
    {
        Assert.False(MenuContinueLabel.IsEnabled(false));
        Assert.Equal(MenuContinueLabel.WithoutSave, MenuContinueLabel.ButtonText(false));
        Assert.Contains("нет сейва", MenuContinueLabel.ButtonText(false));
        Assert.Contains("не найден", MenuContinueLabel.Tooltip(false));
    }

    [Fact]
    public void WithSave_IsEnabledAndMentionsStationCheckpoint()
    {
        Assert.True(MenuContinueLabel.IsEnabled(true));
        Assert.Equal(MenuContinueLabel.WithSave, MenuContinueLabel.ButtonText(true));
        Assert.Contains("со станции", MenuContinueLabel.ButtonText(true));
        Assert.Contains("рюкзак", MenuContinueLabel.Tooltip(true));
        Assert.Contains("кредиты", MenuContinueLabel.Tooltip(true));
        Assert.Contains("не восстанавливаются", MenuContinueLabel.Tooltip(true));
    }

    [Fact]
    public void LabelsAndTooltips_DifferBetweenStates()
    {
        Assert.NotEqual(MenuContinueLabel.ButtonText(false), MenuContinueLabel.ButtonText(true));
        Assert.NotEqual(MenuContinueLabel.Tooltip(false), MenuContinueLabel.Tooltip(true));
        Assert.False(string.IsNullOrWhiteSpace(MenuContinueLabel.WithSave));
        Assert.False(string.IsNullOrWhiteSpace(MenuContinueLabel.WithoutSave));
    }
}
