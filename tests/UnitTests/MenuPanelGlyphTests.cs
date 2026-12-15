using DarkSpace.Core.Input;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты глифов новых панелей меню (H9): шаблоны, которые используют «Что нового»,
/// «Сходка недели» и «Настройки», подставляют клавиатурные и геймпадные глифы
/// (A/✕, B/○, D-pad, LB/RB) через <see cref="PromptFormatter.Format"/>.
/// </summary>
public sealed class MenuPanelGlyphTests
{
    [Fact]
    public void WhatsNewHints_KeyboardAndGamepad()
    {
        const string scrollTemplate = "{up}/{down} — прокрутка · {page_up}/{page_down} — страница · {back} — назад";
        string keyboard = PromptFormatter.Format(scrollTemplate, InputDeviceKind.KeyboardMouse);
        Assert.Contains("[↑]/[↓]", keyboard);
        Assert.Contains("[PgUp]/[PgDn]", keyboard);
        Assert.Contains("[Esc]", keyboard);

        string xbox = PromptFormatter.Format("{pad_v} — прокрутка · {tab_prev}/{tab_next} — страница · {back} — назад", InputDeviceKind.GamepadXbox);
        Assert.Contains("(D-pad)", xbox);
        Assert.Contains("(LB)/(RB)", xbox);
        Assert.Contains("(B)", xbox);

        string playStation = PromptFormatter.Format("{pad_v} — прокрутка · {tab_prev}/{tab_next} — страница · {back} — назад", InputDeviceKind.GamepadPlayStation);
        Assert.Contains("D-pad", playStation);
        Assert.Contains("L1/R1", playStation);
        Assert.Contains("○", playStation);
    }

    [Fact]
    public void CloseHints_UseBackGlyphForAllDevices()
    {
        const string closeTemplate = "мышь: кнопка ЗАКРЫТЬ · {back} — назад";

        Assert.Contains("[Esc]", PromptFormatter.Format(closeTemplate, InputDeviceKind.KeyboardMouse));
        Assert.Contains("(B)", PromptFormatter.Format(closeTemplate, InputDeviceKind.GamepadXbox));
        Assert.Contains("○", PromptFormatter.Format(closeTemplate, InputDeviceKind.GamepadPlayStation));
        Assert.Contains("B", PromptFormatter.Format(closeTemplate, InputDeviceKind.GamepadGeneric, asciiOnly: true));
    }

    [Fact]
    public void SettingsHints_ConfirmSwitchAndTabs()
    {
        const string valueTemplate = "{left}/{right} — изменить значение · {confirm} — переключить";
        string keyboard = PromptFormatter.Format(valueTemplate, InputDeviceKind.KeyboardMouse);
        Assert.Contains("[←]/[→]", keyboard);
        Assert.Contains("[Enter]", keyboard);

        string xbox = PromptFormatter.Format(valueTemplate, InputDeviceKind.GamepadXbox);
        Assert.Contains("(D←)/(D→)", xbox);
        Assert.Contains("(A)", xbox);

        string playStation = PromptFormatter.Format(valueTemplate, InputDeviceKind.GamepadPlayStation);
        Assert.Contains("D←/D→", playStation);
        Assert.Contains("✕", playStation);

        string footer = PromptFormatter.SettingsFooterHint(InputDeviceKind.GamepadXbox);
        Assert.Contains("(LB)/(RB)", footer);
        Assert.Contains("(A)", footer);
        Assert.Contains("(B)", footer);
    }

    [Fact]
    public void AsciiFallback_AvoidsPsGlyphs()
    {
        string ascii = PromptFormatter.Format("{back} — назад · {confirm}", InputDeviceKind.GamepadPlayStation, asciiOnly: true);
        Assert.DoesNotContain("○", ascii);
        Assert.DoesNotContain("✕", ascii);
        Assert.Contains("[B]", ascii);
        Assert.Contains("[A]", ascii);
    }
}
