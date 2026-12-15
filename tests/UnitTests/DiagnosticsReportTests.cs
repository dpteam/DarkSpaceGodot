using System;
using System.Globalization;
using System.Threading;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты безопасного сборщика текста диагностики: состав полей, инвариантная культура,
/// очистка путей/токенов/переводов строк и отсутствие личных данных.
/// </summary>
public sealed class DiagnosticsReportTests
{
    private static DiagnosticsInput CreateSampleInput()
    {
        var settings = new GameSettings
        {
            MasterVolume = 0.5f,
            MusicVolume = 0.25f,
            AmbienceVolume = 0.75f,
            EffectsVolume = 1f,
            UiVolume = 0f,
            Muted = true,
            SpacePlasma = false,
        };
        settings.Controls.FlightProfile = FlightProfile.Frontier6DOF;
        settings.Controls.HintLayout = HintLayout.Xbox;
        settings.Controls.MouseSensitivity = 1.25f;
        settings.Controls.StickDeadzone = 0.12f;
        settings.Controls.StickExponent = 1.8f;
        settings.Controls.InvertFlightY = true;
        settings.Controls.VibrationEnabled = false;

        return new DiagnosticsInput
        {
            GameVersion = "0.2.1-Alpha2",
            OsName = "Windows",
            OsVersion = "10.0.26100",
            GodotVersion = "4.7.2.stable.mono",
            DisplayDriver = "windows",
            Renderer = "forward_plus",
            Gpu = "NVIDIA · GeForce RTX",
            LogicalWidth = 640,
            LogicalHeight = 480,
            WindowWidth = 1280,
            WindowHeight = 960,
            LowSpec = true,
            NetworkActive = false,
            Settings = settings,
            ActivePresetTitle = "Стандарт",
        };
    }

    [Fact]
    public void Build_ContainsEnvironmentAndSettings()
    {
        string report = DiagnosticsReport.Build(CreateSampleInput());

        Assert.Contains("Dark Space — диагностика", report);
        Assert.Contains("Версия игры: 0.2.1-Alpha2", report);
        Assert.Contains("ОС: Windows 10.0.26100", report);
        Assert.Contains("Godot: 4.7.2.stable.mono", report);
        Assert.Contains("Драйвер окна: windows · рендер: forward_plus", report);
        Assert.Contains("GPU: NVIDIA · GeForce RTX", report);
        Assert.Contains("Разрешение: 640×480 · окно: 1280×960 · LowSpec: да", report);
        Assert.Contains("Сеть: офлайн", report);
        Assert.Contains("Звук: пресет Стандарт", report);
        Assert.Contains("мастер 50%", report);
        Assert.Contains("музыка 25%", report);
        Assert.Contains("эмбиент 75%", report);
        Assert.Contains("эффекты 100%", report);
        Assert.Contains("интерфейс 0%", report);
        Assert.Contains("Mute да · SpacePlasma нет", report);
        Assert.Contains("профиль Frontier6DOF", report);
        Assert.Contains("подсказки Xbox", report);
        Assert.Contains("мышь 1.25", report);
        Assert.Contains("мёртвая зона 0.12", report);
        Assert.Contains("экспонента 1.80", report);
        Assert.Contains("инверсия тангажа да", report);
        Assert.Contains("вибрация нет", report);
        Assert.DoesNotContain("\r", report);
    }

    [Fact]
    public void Build_IsCultureInvariant()
    {
        CultureInfo previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("ru-RU");
            string report = DiagnosticsReport.Build(CreateSampleInput());
            Assert.Contains("мышь 1.25", report);
            Assert.Contains("мёртвая зона 0.12", report);
            Assert.Contains("экспонента 1.80", report);
            Assert.DoesNotContain("1,25", report);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Build_HandlesNonFiniteAndOutOfRangeSettings()
    {
        DiagnosticsInput input = CreateSampleInput() with { GameVersion = "  ", ActivePresetTitle = null };
        input.Settings.MasterVolume = float.NaN;
        input.Settings.MusicVolume = 9f;
        input.Settings.AmbienceVolume = -4f;
        input.Settings.Controls.MouseSensitivity = float.NaN;

        string report = DiagnosticsReport.Build(input);

        Assert.Contains($"Версия игры: {WhatsNewCatalog.DefaultVersion}", report);
        Assert.Contains("пресет вручную", report);
        Assert.Contains("мастер 0%", report);
        Assert.Contains("музыка 100%", report);
        Assert.Contains("эмбиент 0%", report);
        Assert.Contains("мышь 0.00", report);
    }

    [Fact]
    public void Build_NetworkActive_DoesNotLeakRoomDetails()
    {
        DiagnosticsInput input = CreateSampleInput() with { NetworkActive = true };

        string report = DiagnosticsReport.Build(input);
        Assert.Contains("Сеть: активна (без кода комнаты)", report);
        Assert.DoesNotContain("token", report, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Build_NullSettingsDoesNotThrow()
    {
        DiagnosticsInput input = CreateSampleInput() with { Settings = null! };
        string report = DiagnosticsReport.Build(input);
        Assert.Contains("Dark Space — диагностика", report);
    }

    [Fact]
    public void Sanitize_RemovesUserNamesFromPaths()
    {
        Assert.DoesNotContain("Alice", DiagnosticsReport.Sanitize(@"C:\Users\Alice\AppData\Local\Dark Space\save.json"));
        Assert.DoesNotContain("bob", DiagnosticsReport.Sanitize("/home/bob/.local/share/darkspace/log.txt"));
        Assert.DoesNotContain("carol", DiagnosticsReport.Sanitize("/Users/carol/Library/Logs/darkspace.txt"));
        Assert.Contains("…", DiagnosticsReport.Sanitize(@"C:\Users\Alice\AppData\save.json"));
        Assert.DoesNotContain(@"C:\Users\Alice", DiagnosticsReport.Sanitize(@"C:\Users\Alice\AppData\save.json"));
    }

    [Fact]
    public void Sanitize_RedactsTokensAndRoomCodes()
    {
        Assert.DoesNotContain("abc123", DiagnosticsReport.Sanitize("token=abc123"));
        Assert.DoesNotContain("hunter2", DiagnosticsReport.Sanitize("password: hunter2"));
        Assert.DoesNotContain("ABCD", DiagnosticsReport.Sanitize("room code: ABCD"));
        Assert.DoesNotContain("QWER", DiagnosticsReport.Sanitize("код комнаты: QWER"));
        Assert.Contains("[скрыто]", DiagnosticsReport.Sanitize("token=abc123"));
    }

    [Fact]
    public void Sanitize_FlattensControlCharactersAndLimitsLength()
    {
        string flattened = DiagnosticsReport.Sanitize("Windows\n10\r\n\u0001Test");
        Assert.DoesNotContain('\n', flattened);
        Assert.DoesNotContain('\r', flattened);
        Assert.DoesNotContain('\u0001', flattened);
        Assert.Contains("Windows", flattened);

        Assert.Equal("—", DiagnosticsReport.Sanitize(null));
        Assert.Equal("—", DiagnosticsReport.Sanitize("   "));

        string longValue = new('x', DiagnosticsReport.MaxFieldLength + 50);
        string sanitized = DiagnosticsReport.Sanitize(longValue);
        Assert.Equal(DiagnosticsReport.MaxFieldLength + 1, sanitized.Length);
        Assert.EndsWith("…", sanitized, StringComparison.Ordinal);
    }

    [Fact]
    public void Sanitize_HandlesRegexTimeoutOrWeirdInputWithoutThrowing()
    {
        string weird = new string('a', 300) + " token=" + new string('b', 300);
        string sanitized = DiagnosticsReport.Sanitize(weird);
        Assert.True(sanitized.Length <= DiagnosticsReport.MaxFieldLength + 1);
    }
}
