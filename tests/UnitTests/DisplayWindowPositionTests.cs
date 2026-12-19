using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Audio;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Регрессионные тесты на issue #3 (комментарий 18): «выход в меню влияет на положение окна».
/// Проверяют чистую модель позиции (round-trip JSON, клампы, миграцию старых файлов), раскладку
/// «спасения» окна на мониторах и то, что позиция действительно применяется после размера.
/// </summary>
public sealed class DisplayWindowPositionTests
{
    [Fact]
    public void Defaults_HaveNoSavedPosition()
    {
        var display = new DisplaySettings();

        Assert.False(display.HasWindowPosition);
        Assert.Null(display.WindowX);
        Assert.Null(display.WindowY);
        Assert.False(display.TryGetWindowPosition(out _, out _));
    }

    [Fact]
    public void CaptureWindowedPosition_RoundTripsAndIgnoresOtherModes()
    {
        var display = new DisplaySettings { WindowMode = DisplayWindowMode.Windowed };

        Assert.True(display.CaptureWindowedPosition(240, 120));
        Assert.True(display.HasWindowPosition);
        Assert.True(display.TryGetWindowPosition(out int x, out int y));
        Assert.Equal(240, x);
        Assert.Equal(120, y);

        // Та же позиция — изменений нет (не плодим сохранения из опроса окна).
        Assert.False(display.CaptureWindowedPosition(240, 120));

        // Второй монитор слева: отрицательная координата — нормальный выбор игрока.
        Assert.True(display.CaptureWindowedPosition(-1280, 40));
        Assert.Equal(-1280, display.WindowX);

        // Полноэкранные/borderless режимы рапортуют координаты монитора — не запоминаем.
        display.WindowMode = DisplayWindowMode.Fullscreen;
        Assert.False(display.CaptureWindowedPosition(0, 0));
        display.WindowMode = DisplayWindowMode.Borderless;
        Assert.False(display.CaptureWindowedPosition(0, 0));
        display.WindowMode = DisplayWindowMode.ExclusiveFullscreen;
        Assert.False(display.CaptureWindowedPosition(0, 0));
        Assert.Equal(-1280, display.WindowX);

        // Минимизированное окно/битое значение: координата вне разумных пределов не сохраняется.
        display.WindowMode = DisplayWindowMode.Windowed;
        Assert.False(display.CaptureWindowedPosition(-32000, -32000 * 10));
        Assert.Equal(-1280, display.WindowX);
    }

    [Fact]
    public void Normalize_ClearsPartialOrAbsurdPosition()
    {
        var partial = new DisplaySettings { WindowX = 100 };
        partial.Normalize();
        Assert.False(partial.HasWindowPosition);

        var absurd = new DisplaySettings { WindowX = 5_000_000, WindowY = 0 };
        absurd.Normalize();
        Assert.False(absurd.HasWindowPosition);

        var valid = new DisplaySettings { WindowX = -1000, WindowY = -200 };
        valid.Normalize();
        Assert.True(valid.HasWindowPosition);
        Assert.Equal(-1000, valid.WindowX);
        Assert.Equal(-200, valid.WindowY);

        valid.ClearWindowPosition();
        Assert.False(valid.HasWindowPosition);
    }

    [Fact]
    public void Json_RoundTripsPosition_AndOmitsItWhenUnknown()
    {
        var original = new DisplaySettings
        {
            WindowMode = DisplayWindowMode.Windowed,
            WindowWidth = 1600,
            WindowHeight = 900,
            WindowX = 120,
            WindowY = -40,
        };

        string json = original.ToJson();
        Assert.Contains("\"windowX\": 120", json);
        Assert.Contains("\"windowY\": -40", json);

        Assert.True(DisplaySettings.TryFromJson(json, out DisplaySettings parsed));
        Assert.True(parsed.HasWindowPosition);
        Assert.Equal(120, parsed.WindowX);
        Assert.Equal(-40, parsed.WindowY);

        // Старый файл без позиции не получает «магических» координат по умолчанию.
        string legacy = new DisplaySettings().ToJson();
        Assert.DoesNotContain("windowX", legacy);
        Assert.True(DisplaySettings.TryFromJson(legacy, out DisplaySettings legacyParsed));
        Assert.False(legacyParsed.HasWindowPosition);
    }

    [Fact]
    public void Migration_ReadsPositionFromSettingsFile_IncludingStringNumbers()
    {
        Assert.True(
            DisplaySettings.TryFromJson(
                "{\"display\":{\"windowX\":\"-1280\",\"windowY\":\"0\"}}",
                out DisplaySettings fromStrings));
        Assert.True(fromStrings.HasWindowPosition);
        Assert.Equal(-1280, fromStrings.WindowX);
        Assert.Equal(0, fromStrings.WindowY);

        // Секция без обёртки settings.json тоже распознаётся по новым полям.
        Assert.True(
            DisplaySettings.TryFromJson("{\"windowX\": 64, \"windowY\": 32}", out DisplaySettings bare));
        Assert.Equal(64, bare.WindowX);
        Assert.Equal(32, bare.WindowY);
    }

    [Fact]
    public void Migration_IgnoresPartialNullAndBrokenCoordinates()
    {
        Assert.True(DisplaySettings.TryFromJson("{\"windowX\": 100}", out DisplaySettings partial));
        Assert.False(partial.HasWindowPosition);

        Assert.True(
            DisplaySettings.TryFromJson(
                "{\"display\":{\"windowX\": null, \"windowY\": 5}}",
                out DisplaySettings nullX));
        Assert.False(nullX.HasWindowPosition);

        Assert.True(
            DisplaySettings.TryFromJson(
                "{\"display\":{\"windowX\": 9999999, \"windowY\": 0}}",
                out DisplaySettings absurd));
        Assert.False(absurd.HasWindowPosition);

        // Старый файл (до схемы с позицией) остаётся рабочим и просто не знает позиции.
        Assert.True(GameSettings.TryFromJson("{\"fullscreen\": false}", out GameSettings legacy));
        Assert.False(legacy.Display.HasWindowPosition);
    }

    [Fact]
    public void GameSettings_PersistsAndClonesPosition()
    {
        var settings = new GameSettings();
        settings.Display.WindowX = 300;
        settings.Display.WindowY = 150;

        Assert.True(GameSettings.TryFromJson(settings.ToJson(), out GameSettings parsed));
        Assert.Equal(300, parsed.Display.WindowX);
        Assert.Equal(150, parsed.Display.WindowY);

        GameSettings clone = settings.Clone();
        clone.Display.WindowX = 0;
        Assert.Equal(300, settings.Display.WindowX);

        var target = new DisplaySettings();
        target.CopyFrom(settings.Display);
        Assert.Equal(150, target.WindowY);
    }

    [Fact]
    public void Placement_KeepsReachablePositionUntouched()
    {
        var screens = new List<DisplayScreenRect>
        {
            new(0, 0, 1920, 1080),
            new(1920, 0, 1920, 1080),
        };

        Assert.True(DisplayWindowPlacement.TryResolve(100, 200, 1280, 960, screens, out int x, out int y));
        Assert.Equal(100, x);
        Assert.Equal(200, y);

        // Окно на стыке мониторов тоже считается видимым.
        Assert.True(DisplayWindowPlacement.TryResolve(1800, 100, 1280, 960, screens, out x, out y));
        Assert.Equal(1800, x);
        Assert.Equal(100, y);

        // Монитор слева: отрицательные координаты — валидная позиция.
        var left = new List<DisplayScreenRect>
        {
            new(0, 0, 1920, 1080),
            new(-1280, 0, 1280, 1024),
        };
        Assert.True(DisplayWindowPlacement.TryResolve(-1200, 80, 800, 600, left, out x, out y));
        Assert.Equal(-1200, x);
        Assert.Equal(80, y);
    }

    [Fact]
    public void Placement_CentersWindow_WhenSavedPositionIsOffScreen()
    {
        var screens = new List<DisplayScreenRect> { new(0, 0, 1920, 1080) };

        // Монитор отключили: окно осталось далеко справа — возвращаем по центру основного.
        Assert.True(DisplayWindowPlacement.TryResolve(5000, 3000, 1280, 960, screens, out int x, out int y));
        Assert.Equal((1920 - 1280) / 2, x);
        Assert.Equal((1080 - 960) / 2, y);

        // Окно видно лишь уголком (меньше порога «ухватить заголовок») — тоже центрируем.
        Assert.True(DisplayWindowPlacement.TryResolve(1900, 1000, 1280, 960, screens, out x, out y));
        Assert.Equal(320, x);
        Assert.Equal(60, y);
    }

    [Fact]
    public void Placement_UsesScreenWithLargestOverlap_Deterministically()
    {
        var screens = new List<DisplayScreenRect>
        {
            new(0, 0, 1920, 1080),
            new(1920, 0, 1920, 1080),
        };

        // Большая часть окна за правым краем второго монитора: выбираем второй, а не первый.
        Assert.True(DisplayWindowPlacement.TryResolve(3836, 1060, 1280, 960, screens, out int x, out int y));
        Assert.Equal(1920 + ((1920 - 1280) / 2), x);
        Assert.Equal(60, y);

        // Одинаковые экраны: при равном пересечении побеждает первый (детерминизм без ГСЧ).
        var mirrored = new List<DisplayScreenRect>
        {
            new(0, 0, 1920, 1080),
            new(0, 0, 1920, 1080),
        };
        Assert.True(DisplayWindowPlacement.TryResolve(9000, 9000, 640, 480, mirrored, out x, out y));
        Assert.Equal((1920 - 640) / 2, x);
    }

    [Fact]
    public void Placement_HandlesWindowBiggerThanScreen_AndUnknownLayout()
    {
        var small = new List<DisplayScreenRect> { new(0, 0, 800, 600) };

        Assert.True(DisplayWindowPlacement.TryResolve(9000, 9000, 1280, 960, small, out int x, out int y));
        Assert.Equal(0, x);
        Assert.Equal(0, y);

        Assert.False(
            DisplayWindowPlacement.TryResolve(10, 10, 640, 480, Array.Empty<DisplayScreenRect>(), out _, out _));
        Assert.False(DisplayWindowPlacement.TryResolve(10, 10, 640, 480, null, out _, out _));

        // Нулевые/отрицательные размеры окна не ломают раскладку.
        Assert.True(DisplayWindowPlacement.TryResolve(0, 0, 0, 0, small, out x, out y));
        Assert.Equal(0, x);
        Assert.Equal(0, y);
    }

    [Fact]
    public void OverlapArea_ComputesIntersection()
    {
        var screen = new DisplayScreenRect(0, 0, 100, 100);

        Assert.Equal(100L * 100, screen.OverlapArea(-50, -50, 200, 200));
        Assert.Equal(50L * 50, screen.OverlapArea(50, 50, 100, 100));
        Assert.Equal(0L, screen.OverlapArea(100, 0, 10, 10));
        Assert.Equal(0L, screen.OverlapArea(-20, 0, 10, 10));
    }

    [Fact]
    public void DisplayApplier_RestoresPositionAfterSize_AndManagerCapturesIt()
    {
        // UI — тонкий слой: позиция ставится после размера, иначе ОС «поправляет» окно при
        // ресайзе (именно это уводило окно при выходе в меню).
        string applier = ReadSource("src/UI/Display/DisplaySettingsApplier.cs");
        int setSize = applier.IndexOf("DisplayServer.WindowSetSize(windowedSize)", StringComparison.Ordinal);
        int setPosition = applier.IndexOf("ApplyWindowedPosition(settings, windowedSize)", StringComparison.Ordinal);
        Assert.True(setSize >= 0, "Оконный режим должен выставлять размер окна.");
        Assert.True(setPosition > setSize, "Позиция должна применяться после размера окна.");
        Assert.Contains("DisplayServer.WindowSetPosition(", applier, StringComparison.Ordinal);
        Assert.Contains("DisplayWindowPlacement.TryResolve(", applier, StringComparison.Ordinal);

        // Менеджер запоминает позицию (опрос + уведомление) и пишет её в settings.json.
        string manager = ReadSource("src/UI/Display/DisplayManager.cs");
        Assert.Contains("CaptureWindowedPosition(", manager, StringComparison.Ordinal);
        Assert.Contains("NotificationWMPositionChanged", manager, StringComparison.Ordinal);
        Assert.Contains("PositionPollSeconds", manager, StringComparison.Ordinal);
        Assert.Contains("SettingsStore.MarkDirty()", manager, StringComparison.Ordinal);
        Assert.Contains("TryGetWindowPosition(", applier, StringComparison.Ordinal);
    }

    private static string ReadSource(string relativePath)
    {
        string path = Path.Combine(FindRepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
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
}