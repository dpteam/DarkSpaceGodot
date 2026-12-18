using DarkSpace.Core.Audio;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Регрессии разбора битых и «невозможных» значений в настройках: огромные числа не должны
/// превращаться в минимум (переполнение при приведении к int), а секция экрана — теряться.
/// </summary>
public sealed class SettingsCorruptionTests
{
    /// <summary>
    /// Огромный <c>windowWidth</c> раньше переполнял приведение double→int и превращался в
    /// минимальное окно 320×240 вместо максимального 7680×4320.
    /// </summary>
    [Theory]
    [InlineData("1e12")]
    [InlineData("999999999999999999999")]
    [InlineData("\"1e12\"")]
    [InlineData("\"999999999999999999999\"")]
    public void Display_HugeWindowSize_ClampsToMaximumNotMinimum(string rawNumber)
    {
        string json = "{\"display\":{\"windowWidth\":" + rawNumber + ",\"windowHeight\":" + rawNumber + "}}";

        DisplaySettings settings = DisplaySettingsMigration.FromSettingsJson(json);

        Assert.Equal(DisplayResolutions.MaxWidth, settings.WindowWidth);
        Assert.Equal(DisplayResolutions.MaxHeight, settings.WindowHeight);
    }

    /// <summary>Огромный масштаб интерфейса зажимается в верхнюю границу (200 %), а не в нижнюю.</summary>
    [Theory]
    [InlineData("1e12")]
    [InlineData("\"1e12\"")]
    public void Display_HugeUiScale_ClampsToMaximum(string rawNumber)
    {
        DisplaySettings settings = DisplaySettingsMigration.FromSettingsJson("{\"display\":{\"uiScale\":" + rawNumber + "}}");

        Assert.Equal(DisplaySettings.MaxUiScale, settings.UiScale);
        Assert.Equal(2f, settings.ContentScaleFactor);
    }

    /// <summary>Отрицательные и нулевые значения по-прежнему уходят в минимум — это не изменилось.</summary>
    [Fact]
    public void Display_NegativeSizes_ClampToMinimum()
    {
        DisplaySettings settings = DisplaySettingsMigration.FromSettingsJson(
            "{\"display\":{\"windowWidth\":-1e12,\"windowHeight\":0,\"uiScale\":-5}}");

        Assert.Equal(DisplayResolutions.MinWidth, settings.WindowWidth);
        Assert.Equal(DisplayResolutions.MinHeight, settings.WindowHeight);
        Assert.Equal(DisplaySettings.MinUiScale, settings.UiScale);
    }

    /// <summary>
    /// Битое число экрана не должно обнулять пользовательский выбор окна: даже когда общий разбор
    /// файла падает (int-поле не влезает), спасённая секция <c>display</c> зажимается в максимум,
    /// а не в минимум.
    /// </summary>
    [Fact]
    public void GameSettings_HugeDisplayNumbers_SalvageDisplayAtMaximum()
    {
        GameSettings.TryFromJson(
            "{\"masterVolume\":0.25,\"display\":{\"windowWidth\":1e12,\"windowHeight\":1e12}}",
            out GameSettings settings);

        Assert.Equal(DisplayResolutions.MaxWidth, settings.Display.WindowWidth);
        Assert.Equal(DisplayResolutions.MaxHeight, settings.Display.WindowHeight);
    }

    /// <summary>Битые значения enum не ломают запуск: неизвестный режим заменяется безопасным.</summary>
    [Fact]
    public void Display_UnknownEnums_FallBackToDefaults()
    {
        DisplaySettings settings = DisplaySettingsMigration.FromSettingsJson(
            "{\"display\":{\"windowMode\":-3,\"scaleMode\":99,\"stretchAxis\":42,\"stretchMode\":-7}}");

        Assert.Equal(DisplayWindowMode.Windowed, settings.WindowMode);
        Assert.Equal(DisplayScaleMode.Custom, settings.ScaleMode);
        Assert.Equal(DisplayStretchAxis.Auto, settings.StretchAxis);
        Assert.Equal(DisplayStretchMode.CanvasItems, settings.StretchMode);
    }
}