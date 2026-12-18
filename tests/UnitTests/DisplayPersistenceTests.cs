using System;
using System.IO;
using DarkSpace.Core.Audio;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты персистентности настроек экрана: запись/чтение <c>settings.json</c>, миграция
/// старых полей, терпимость к битому JSON, запоминание реального размера окна и контракт
/// «применяем сохранённое до показа меню, без сброса на дефолты».
/// </summary>
public sealed class DisplayPersistenceTests
{
    [Fact]
    public void SettingsFile_RoundTripsWindowChoice()
    {
        var settings = new GameSettings();
        settings.Display.WindowMode = DisplayWindowMode.Borderless;
        settings.Display.WindowWidth = 1600;
        settings.Display.WindowHeight = 900;
        settings.Display.PixelPerfect = false;

        using TemporaryDirectory temp = TemporaryDirectory.Create();
        string path = Path.Combine(temp.Path, "settings.json");
        File.WriteAllText(path, settings.ToJson());

        // «Перезапуск игры»: читаем файл с нуля и получаем тот же выбор окна.
        string json = File.ReadAllText(path);
        Assert.True(GameSettings.TryFromJson(json, out GameSettings loaded));

        Assert.Equal(DisplayWindowMode.Borderless, loaded.Display.WindowMode);
        Assert.Equal(1600, loaded.Display.WindowWidth);
        Assert.Equal(900, loaded.Display.WindowHeight);
        Assert.False(loaded.Display.PixelPerfect);
        Assert.False(loaded.Fullscreen);
    }

    [Fact]
    public void SettingsStore_LoadKeepsDisplayEvenWhenWholeFileIsBroken()
    {
        // Повреждённое чужое поле не должно обнулять секцию display.
        const string Json = "{\"masterVolume\": \"громко\", \"display\": {\"windowMode\": 2, \"windowWidth\": 1920, \"windowHeight\": 1080}}";

        Assert.False(GameSettings.TryFromJson(Json, out GameSettings settings));
        Assert.Equal(DisplayWindowMode.Fullscreen, settings.Display.WindowMode);
        Assert.Equal(1920, settings.Display.WindowWidth);
        Assert.Equal(1080, settings.Display.WindowHeight);
    }

    [Fact]
    public void DisplaySection_AcceptsStringEnumsAndNumericStrings()
    {
        const string Json =
            "{\"display\":{\"windowMode\":\"borderless\",\"windowWidth\":\"1600\",\"windowHeight\":\"900\","
            + "\"stretchMode\":\"Viewport\",\"aspect\":\"keepWidth\",\"pixelPerfect\":\"false\",\"vsync\":1,\"uiScale\":\"125\"}}";

        Assert.True(DisplaySettings.TryFromJson(Json, out DisplaySettings display));
        Assert.Equal(DisplayWindowMode.Borderless, display.WindowMode);
        Assert.Equal(1600, display.WindowWidth);
        Assert.Equal(900, display.WindowHeight);
        Assert.Equal(DisplayStretchMode.Viewport, display.StretchMode);
        Assert.Equal(DisplayStretchAspect.KeepWidth, display.Aspect);
        Assert.False(display.PixelPerfect);
        Assert.True(display.VSync);
        Assert.Equal(125, display.UiScale);
    }

    [Fact]
    public void Migration_ReadsLegacyFullscreenBool()
    {
        DisplaySettings migrated = DisplaySettingsMigration.FromSettingsJson("{\"fullscreen\": true}");
        Assert.Equal(DisplayWindowMode.Fullscreen, migrated.WindowMode);
        Assert.True(migrated.IsFullscreen);

        DisplaySettings windowed = DisplaySettingsMigration.FromSettingsJson("{\"fullscreen\": false}");
        Assert.Equal(DisplayWindowMode.Windowed, windowed.WindowMode);

        // Промежуточный формат: секция есть, но режим ещё булев.
        DisplaySettings section = DisplaySettingsMigration.FromSettingsJson("{\"display\":{\"fullscreen\":true}}");
        Assert.Equal(DisplayWindowMode.Fullscreen, section.WindowMode);
    }

    [Fact]
    public void BrokenDisplaySection_FallsBackToSafeDefaults()
    {
        foreach (string json in new[] { "{\"display\": \"big\"}", "{\"display\": null}", "{}", "{ broken", "[]" })
        {
            DisplaySettings display = DisplaySettingsMigration.FromSettingsJson(json);
            Assert.True(display.MatchesDefaults);
            Assert.Equal(DisplayWindowMode.Windowed, display.WindowMode);
            Assert.Equal(DisplaySettings.DefaultWindowWidth, display.WindowWidth);
        }
    }

    [Fact]
    public void CaptureWindowedSize_RemembersManualResize_AndIgnoresFullscreen()
    {
        var display = new DisplaySettings { WindowMode = DisplayWindowMode.Windowed };

        Assert.True(display.CaptureWindowedSize(1536, 864));
        Assert.Equal(1536, display.WindowWidth);
        Assert.Equal(864, display.WindowHeight);

        // Тот же размер — изменения нет (не плодим сохранения).
        Assert.False(display.CaptureWindowedSize(1536, 864));

        // Минимизированное/ещё не созданное окно рапортует нули — не запоминаем.
        Assert.False(display.CaptureWindowedSize(0, 0));
        Assert.False(display.CaptureWindowedSize(100, 100));
        Assert.Equal(1536, display.WindowWidth);

        // Полноэкранный режим рапортует размер монитора — размер окна не трогаем.
        display.WindowMode = DisplayWindowMode.Fullscreen;
        Assert.False(display.CaptureWindowedSize(3840, 2160));
        Assert.Equal(1536, display.WindowWidth);

        display.WindowMode = DisplayWindowMode.Borderless;
        Assert.False(display.CaptureWindowedSize(3840, 2160));
        Assert.Equal(1536, display.WindowWidth);
    }

    [Fact]
    public void ShouldRestore_RecoversUserChoice_WhenMemoryWasResetToDefaults()
    {
        var persisted = new DisplaySettings
        {
            WindowMode = DisplayWindowMode.Fullscreen,
            WindowWidth = 1600,
            WindowHeight = 900,
        };

        Assert.True(DisplaySettingsMigration.ShouldRestore(new DisplaySettings(), persisted));
        Assert.True(DisplaySettingsMigration.ShouldRestore(null, persisted));

        // Игрок сам выбрал дефолты — на диске они же: восстанавливать нечего.
        Assert.False(DisplaySettingsMigration.ShouldRestore(new DisplaySettings(), new DisplaySettings()));

        // В памяти пользовательское значение — диск его не перетирает.
        var inMemory = new DisplaySettings { UiScale = 150 };
        Assert.False(DisplaySettingsMigration.ShouldRestore(inMemory, persisted));

        Assert.False(DisplaySettingsMigration.ShouldRestore(new DisplaySettings(), null));
    }

    [Fact]
    public void MatchesDefaults_TracksEveryPersistedField()
    {
        Assert.True(new DisplaySettings().MatchesDefaults);
        Assert.False(new DisplaySettings { WindowMode = DisplayWindowMode.Fullscreen }.MatchesDefaults);
        Assert.False(new DisplaySettings { WindowWidth = 1920 }.MatchesDefaults);
        Assert.False(new DisplaySettings { WindowHeight = 1080 }.MatchesDefaults);
        Assert.False(new DisplaySettings { StretchMode = DisplayStretchMode.Viewport }.MatchesDefaults);
        Assert.False(new DisplaySettings { Aspect = DisplayStretchAspect.Expand }.MatchesDefaults);
        Assert.False(new DisplaySettings { PixelPerfect = false }.MatchesDefaults);
        Assert.False(new DisplaySettings { VSync = false }.MatchesDefaults);
        Assert.False(new DisplaySettings { UiScale = 125 }.MatchesDefaults);
    }

    [Fact]
    public void MainMenuAppliesPersistedDisplay_AndDisplaySectionSavesImmediately()
    {
        // UI — тонкий слой: применяем сохранённое при входе в меню и пишем экран сразу.
        string menu = ReadSource("src/UI/Menus/MainMenu.cs");
        Assert.Contains("DisplayManager.ApplyPersisted()", menu, StringComparison.Ordinal);

        string section = ReadSource("src/UI/Menus/DisplaySettingsSection.cs");
        Assert.Contains("SettingsStore.SaveNow()", section, StringComparison.Ordinal);
        Assert.Contains("DisplayManager.SyncFromWindow()", section, StringComparison.Ordinal);

        string manager = ReadSource("src/UI/Display/DisplayManager.cs");
        Assert.Contains("SettingsStore.EnsureDisplayLoaded()", manager, StringComparison.Ordinal);
        Assert.Contains("NotificationWMCloseRequest", manager, StringComparison.Ordinal);
        Assert.Contains("SettingsStore.SaveNow()", manager, StringComparison.Ordinal);
    }

    private static string ReadSource(string relativePath)
    {
        string repoRoot = FindRepoRoot();
        string path = Path.Combine(repoRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(path), "Не найден файл: " + path);
        return File.ReadAllText(path);
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "project.godot")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не найден корень репозитория с project.godot.");
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        private TemporaryDirectory(string path) => Path = path;

        public string Path { get; }

        public static TemporaryDirectory Create()
        {
            DirectoryInfo directory = Directory.CreateTempSubdirectory("darkspace-display-");
            return new TemporaryDirectory(directory.FullName);
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (IOException)
            {
                // Временная папка: если её не удалось убрать, это не повод валить тест.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}