using System;
using System.IO;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Контракты применения настроек эффектов: каждый uniform, который выставляет <c>Ps1Overlay</c>,
/// объявлен в <c>ps1_postprocess.gdshader</c>; панель «Графика и эффекты» открывается из
/// настроек; приложение профиля доходит до движка (MSAA/vsync/HUD/FPS); подложка субтитров
/// читает настройку игрока. Тесты читают исходники, чтобы не тянуть Godot в unit-тесты.
/// </summary>
public sealed class VisualEffectsApplicationTests
{
    private static readonly string[] OverlayUniforms =
    {
        "pixel_size",
        "color_levels",
        "dither_strength",
        "enabled",
        "scanline_strength",
        "curvature",
        "screen_curvature",
        "vignette_strength",
        "grain_strength",
        "bloom_strength",
        "chroma_strength",
        "motion_blur",
    };

    [Fact]
    public void ShaderDeclaresEveryUniformOverlaySets()
    {
        string shader = ReadSource("assets/shaders/ps1_postprocess.gdshader");
        string overlay = ReadSource("src/UI/Overlays/Ps1Overlay.cs");

        foreach (string uniform in OverlayUniforms)
        {
            Assert.Contains("uniform ", shader, StringComparison.Ordinal);
            Assert.Contains(" " + uniform + " ", shader, StringComparison.Ordinal);
            Assert.Contains("\"" + uniform + "\"", overlay, StringComparison.Ordinal);
        }

        // Шейдер обязан уважать главный выключатель.
        Assert.Contains("if (enabled)", shader, StringComparison.Ordinal);
        // И не должен ссылаться на ассеты: только процедурный шум/выборки экрана.
        Assert.DoesNotContain("res://", shader, StringComparison.Ordinal);
    }

    [Fact]
    public void OverlayAppliesProfileAndPublishesWorldHooks()
    {
        string overlay = ReadSource("src/UI/Overlays/Ps1Overlay.cs");

        Assert.Contains("public void Apply(VisualEffectsProfile profile", overlay, StringComparison.Ordinal);
        Assert.Contains("public void Apply(GameSettings settings)", overlay, StringComparison.Ordinal);
        Assert.Contains("VisualEffectsProfile.From(settings.VisualEffects)", overlay, StringComparison.Ordinal);
        Assert.Contains("SettingsStore.EnsureLoaded()", overlay, StringComparison.Ordinal);
        Assert.Contains("GlobalShaderParameterAdd", overlay, StringComparison.Ordinal);
        Assert.Contains("GlobalShaderParameterSet", overlay, StringComparison.Ordinal);
        Assert.Contains("ds_ps1_vertex_jitter", overlay, StringComparison.Ordinal);
        Assert.Contains("ds_ps1_z_depth", overlay, StringComparison.Ordinal);
        Assert.Contains("ds_ps1_nearest_filter", overlay, StringComparison.Ordinal);

        // Параметры хуков обязаны регистрироваться раньше первой записи значений.
        int add = overlay.IndexOf("RegisterWorldHooks();", StringComparison.Ordinal);
        int initialization = overlay.IndexOf(
            "Apply(VisualEffectsProfile.From(new VisualEffectsSettings())",
            StringComparison.Ordinal);
        Assert.True(add >= 0 && initialization > add, "RegisterWorldHooks должен вызываться до первого Apply");
    }

    [Fact]
    public void ApplierReachesEngineKnobs()
    {
        string applier = ReadSource("src/UI/Video/VisualEffectsApplier.cs");

        Assert.Contains("WindowSetVsyncMode", applier, StringComparison.Ordinal);
        Assert.Contains("Msaa3D", applier, StringComparison.Ordinal);
        Assert.Contains("ScreenSpaceAA", applier, StringComparison.Ordinal);
        Assert.Contains("ContentScaleFactor", applier, StringComparison.Ordinal);
        Assert.Contains("Engine.MaxFps", applier, StringComparison.Ordinal);
        Assert.Contains("CanvasTextureFilterSetting", applier, StringComparison.Ordinal);
        Assert.Contains("Ps1Overlay", applier, StringComparison.Ordinal);
    }

    [Fact]
    public void SettingsPanelOpensEffectsPanelAndForwardsChanges()
    {
        string panel = ReadSource("src/UI/Menus/SettingsPanel.cs");
        string effects = ReadSource("src/UI/Menus/VisualEffectsPanel.cs");

        Assert.Contains("EffectsButton", panel, StringComparison.Ordinal);
        Assert.Contains("new VisualEffectsPanel", panel, StringComparison.Ordinal);
        Assert.Contains("VisualEffectsApplier.ApplyAll", panel, StringComparison.Ordinal);
        Assert.Contains("_effectsPanel is { IsOpen: true }", panel, StringComparison.Ordinal);

        Assert.Contains("VisualEffectsCatalog.ForGroup", effects, StringComparison.Ordinal);
        Assert.Contains("VisualEffectsCatalog.Groups", effects, StringComparison.Ordinal);
        Assert.Contains("option.Apply(SettingsStore.Current", effects, StringComparison.Ordinal);
        Assert.Contains("VisualEffectsApplier.ApplyAll", effects, StringComparison.Ordinal);
        Assert.Contains("ResetToDefaults", effects, StringComparison.Ordinal);
        Assert.Contains("SaveNowIfDirty", effects, StringComparison.Ordinal);
        Assert.Contains("ui_tab_next", effects, StringComparison.Ordinal);
        Assert.Contains("ui_tab_prev", effects, StringComparison.Ordinal);
        Assert.Contains("ui_cancel", effects, StringComparison.Ordinal);
    }

    [Fact]
    public void SubtitleOverlayUsesSubtitleBackgroundSetting()
    {
        string overlay = ReadSource("src/UI/Gameplay/SubtitleOverlay.cs");
        Assert.Contains("VisualEffects.SubtitleBackgroundOpacity", overlay, StringComparison.Ordinal);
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
            if (Directory.Exists(Path.Combine(directory.FullName, "src", "UI", "Menus")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не найден корень репозитория с src/UI/Menus.");
    }
}
