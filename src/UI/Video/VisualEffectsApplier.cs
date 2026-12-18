using System;
using DarkSpace.Core.Audio;
using DarkSpace.Core.UI;
using DarkSpace.UI.Overlays;
using Godot;

namespace DarkSpace.UI.Video;

/// <summary>
/// Применяет <see cref="VisualEffectsProfile"/> к движку и оверлеям: постобработка PS1,
/// MSAA/FXAA, vsync, лимит FPS, масштаб HUD, угол обзора и фильтрация текстур.
/// </summary>
/// <remarks>
/// <para>
/// Тонкий адаптер между чистым ядром (<see cref="VisualEffectsSettings"/>,
/// <see cref="VisualEffectsProfile"/>) и Godot. Вызывается из <c>Ps1Overlay._Ready</c>
/// (autoload, то есть на старте любой сцены) и из панелей настроек после каждого изменения.
/// </para>
/// <para>
/// Всё, что Godot не умеет менять в рантайме (фильтрация текстур по умолчанию), записывается
/// в <see cref="ProjectSettings"/> и применяется со следующего запуска; шейдеры мира читают
/// hook-параметры <see cref="Ps1Overlay.VertexJitterParameter"/> и др. сразу.
/// </para>
/// </remarks>
public static class VisualEffectsApplier
{
    /// <summary>Путь к autoload-оверлею постобработки.</summary>
    public const string Ps1OverlayPath = "/root/Ps1Overlay";

    /// <summary>Ключ проекта: фильтр текстур CanvasItem (0 — nearest, 1 — linear).</summary>
    public const string CanvasTextureFilterSetting = "rendering/textures/canvas_textures/default_texture_filter";

    private const string HeadlessDisplayName = "headless";

    /// <summary>Применяет все настройки эффектов и связанные с ними настройки рендера.</summary>
    /// <param name="settings">Текущие настройки игры.</param>
    public static void ApplyAll(GameSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ApplyToOverlay(settings);
        ApplyToEngine(settings.VisualEffects);
        ApplyToWorldQuality(settings.WorldQuality);
    }

    /// <summary>Применяет профиль к autoload-оверлею постобработки, если он есть в дереве.</summary>
    /// <param name="settings">Текущие настройки игры.</param>
    public static void ApplyToOverlay(GameSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Ps1Overlay? overlay = FindOverlay();
        overlay?.Apply(settings);
    }

    /// <summary>Применяет экранные настройки (vsync, MSAA/FXAA, HUD, FOV, фильтрация).</summary>
    /// <param name="settings">Настройки эффектов.</param>
    public static void ApplyToEngine(VisualEffectsSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        VisualEffectsProfile profile = VisualEffectsProfile.From(settings);

        Window? window = FindWindow();
        if (window is not null)
        {
            window.ContentScaleFactor = profile.HudScale;
            window.Msaa3D = (Viewport.Msaa)profile.MsaaMode;
            window.ScreenSpaceAA = (Viewport.ScreenSpaceAAEnum)profile.ScreenSpaceAa;
            Camera3D? camera = window.GetCamera3D();
            if (camera is not null)
            {
                camera.Fov = profile.FieldOfView;
            }
        }

        if (!IsHeadless())
        {
            DisplayServer.WindowSetVsyncMode(
                profile.VsyncEnabled ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        }

        ProjectSettings.SetSetting(CanvasTextureFilterSetting, profile.NearestTextureFiltering ? 0 : 1);
    }

    /// <summary>Применяет лимит FPS из настроек качества мира (<c>Engine.MaxFps</c>).</summary>
    /// <param name="world">Настройки качества мира.</param>
    public static void ApplyToWorldQuality(WorldQualitySettings world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.Normalize();
        Engine.MaxFps = world.EffectiveFpsLimit;
    }

    /// <summary>true, если игра запущена без окна (headless/CI) — тогда окно не трогаем.</summary>
    public static bool IsHeadless()
        => OS.HasFeature("headless")
            || string.Equals(DisplayServer.GetName(), HeadlessDisplayName, StringComparison.OrdinalIgnoreCase);

    private static Ps1Overlay? FindOverlay()
    {
        if (Engine.GetMainLoop() is not SceneTree tree)
        {
            return null;
        }

        return tree.Root.GetNodeOrNull<Ps1Overlay>("Ps1Overlay");
    }

    private static Window? FindWindow()
    {
        if (IsHeadless())
        {
            return null;
        }

        if (Engine.GetMainLoop() is not SceneTree tree)
        {
            return null;
        }

        return tree.Root.GetWindow();
    }
}
