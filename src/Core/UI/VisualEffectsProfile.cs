using System;

namespace DarkSpace.Core.UI;

/// <summary>
/// Эффективные значения визуальных эффектов для шейдера постобработки, рендера и оверлеев:
/// отключённый переключатель даёт ноль (эффект не рисуется), а не «спрятанное» значение ползунка.
/// </summary>
/// <remarks>
/// <para>
/// Чистый контракт без Godot: <c>Ps1Overlay</c> раскладывает поля в uniform-ы
/// <c>ps1_postprocess.gdshader</c>, <c>VisualEffectsApplier</c> — в настройки движка
/// (MSAA/FXAA/vsync/масштаб HUD/FOV), а тесты проверяют именно этот маппинг.
/// </para>
/// <para>
/// Ординалы движка заданы целыми (<see cref="MsaaMode"/>, <see cref="ScreenSpaceAa"/>), чтобы ядро
/// не зависело от <c>Godot.Viewport</c>: 0 — выключено, 1 — 2×/FXAA, 2 — 4×.
/// </para>
/// </remarks>
public sealed record VisualEffectsProfile
{
    /// <summary>Размер «пикселя» в экранных точках (1 — без пикселизации).</summary>
    public int PixelSize { get; init; } = VisualEffectsSettings.DefaultPixelSize;

    /// <summary>Сила дизеринга (0 — выключен).</summary>
    public float DitherStrength { get; init; }

    /// <summary>Число уровней яркости на канал (0 — квантование выключено).</summary>
    public float ColorLevels { get; init; }

    /// <summary>Сила скан-линий (0 — выключены).</summary>
    public float ScanlineStrength { get; init; }

    /// <summary>Сила изгиба CRT (0 — без дисторсии).</summary>
    public float CrtCurvature { get; init; }

    /// <summary>Рисовать ли скругление/тень «экрана».</summary>
    public bool ScreenCurvature { get; init; }

    /// <summary>Сила виньетки (0 — выключена).</summary>
    public float VignetteStrength { get; init; }

    /// <summary>Сила зерна (0 — выключено).</summary>
    public float GrainStrength { get; init; }

    /// <summary>Сила bloom (0 — выключен).</summary>
    public float BloomStrength { get; init; }

    /// <summary>Сила хроматической аберрации (0 — выключена).</summary>
    public float ChromaticAberration { get; init; }

    /// <summary>Сила смаза движения (0 — выключен).</summary>
    public float MotionBlur { get; init; }

    /// <summary>Нужен ли миру PS1-эффект Z-глубины (аффинные текстуры/грубая глубина).</summary>
    public bool ZDepthEnabled { get; init; }

    /// <summary>Сила дрожания вершин (0 — выключено); шейдеры мира читают hook-параметр.</summary>
    public float VertexJitter { get; init; }

    /// <summary>true — текстуры без сглаживания (nearest); false — bilinear.</summary>
    public bool NearestTextureFiltering { get; init; }

    /// <summary>Множитель тряски камеры (0 — выключена).</summary>
    public float CameraShakeScale { get; init; }

    /// <summary>Множитель яркости вспышек (0 — выключены).</summary>
    public float FlashIntensity { get; init; }

    /// <summary>Множитель виньетки урона (0 — выключена).</summary>
    public float DamageVignette { get; init; }

    /// <summary>Вертикальный угол обзора, градусы.</summary>
    public int FieldOfView { get; init; } = VisualEffectsSettings.DefaultFieldOfView;

    /// <summary>Ординал MSAA для <c>Viewport.Msaa</c>: 0 — выкл., 1 — 2×, 2 — 4×.</summary>
    public int MsaaMode { get; init; }

    /// <summary>Ординал сглаживания экранного пространства: 0 — выкл., 1 — FXAA.</summary>
    public int ScreenSpaceAa { get; init; }

    /// <summary>Включена ли вертикальная синхронизация.</summary>
    public bool VsyncEnabled { get; init; }

    /// <summary>Множитель масштаба HUD (0.75..1.5).</summary>
    public float HudScale { get; init; } = 1f;

    /// <summary>Непрозрачность подложки субтитров (0..1).</summary>
    public float SubtitleBackgroundOpacity { get; init; } = VisualEffectsSettings.DefaultSubtitleBackgroundOpacity;

    /// <summary>Есть ли хоть один включённый эффект постобработки (иначе проход можно не рисовать).</summary>
    public bool UsesPostProcess => PixelSize > 1
        || DitherStrength > 0f
        || ColorLevels > 1f
        || ScanlineStrength > 0f
        || CrtCurvature > 0f
        || ScreenCurvature
        || VignetteStrength > 0f
        || GrainStrength > 0f
        || BloomStrength > 0f
        || ChromaticAberration > 0f
        || MotionBlur > 0f;

    /// <summary>
    /// Считает эффективный профиль: нормализует копию настроек, затем обнуляет выключенные эффекты.
    /// </summary>
    /// <param name="settings">Настройки эффектов; <see langword="null"/> даёт дефолтный профиль.</param>
    /// <returns>Профиль для шейдера и движка.</returns>
    public static VisualEffectsProfile From(VisualEffectsSettings? settings)
    {
        VisualEffectsSettings source = settings?.Clone() ?? new VisualEffectsSettings();
        source.Normalize();

        (int msaa, int screenSpaceAa) = MapAntiAliasing(source.AntiAliasing);
        return new VisualEffectsProfile
        {
            PixelSize = source.PixelSize,
            DitherStrength = source.DitheringEnabled ? source.DitherStrength : 0f,
            ColorLevels = source.ColorDepthEnabled ? source.ColorLevels : 0f,
            ScanlineStrength = source.ScanlinesEnabled ? source.ScanlineStrength : 0f,
            CrtCurvature = source.CrtCurvatureEnabled ? source.CrtCurvatureStrength : 0f,
            ScreenCurvature = source.ScreenCurvatureEnabled,
            VignetteStrength = source.VignetteEnabled ? source.VignetteStrength : 0f,
            GrainStrength = source.GrainEnabled ? source.GrainStrength : 0f,
            BloomStrength = source.BloomEnabled ? source.BloomStrength : 0f,
            ChromaticAberration = source.ChromaticAberrationEnabled ? source.ChromaticAberrationStrength : 0f,
            MotionBlur = source.MotionBlurEnabled ? source.MotionBlurStrength : 0f,
            ZDepthEnabled = source.ZDepthEnabled,
            VertexJitter = source.VertexJitterEnabled ? source.VertexJitterStrength : 0f,
            NearestTextureFiltering = !source.TextureFilteringEnabled,
            CameraShakeScale = source.EffectiveCameraShake,
            FlashIntensity = source.EffectiveFlashIntensity,
            DamageVignette = source.EffectiveDamageVignette,
            FieldOfView = source.FieldOfView,
            MsaaMode = msaa,
            ScreenSpaceAa = screenSpaceAa,
            VsyncEnabled = source.VsyncEnabled,
            HudScale = source.HudScaleFactor,
            SubtitleBackgroundOpacity = source.SubtitleBackgroundOpacity,
        };
    }

    /// <summary>Переводит режим сглаживания в ординалы MSAA и screen-space AA движка.</summary>
    /// <param name="mode">Режим сглаживания.</param>
    /// <returns>Пара (MSAA, screen-space AA): 0 — выключено, 1 — 2×/FXAA, 2 — 4×.</returns>
    public static (int Msaa, int ScreenSpaceAa) MapAntiAliasing(AntiAliasingMode mode) => mode switch
    {
        AntiAliasingMode.Fxaa => (0, 1),
        AntiAliasingMode.Msaa2X => (1, 0),
        AntiAliasingMode.Msaa4X => (2, 0),
        _ => (0, 0),
    };

    /// <summary>Человекочитаемое имя режима сглаживания для интерфейса.</summary>
    /// <param name="mode">Режим сглаживания.</param>
    /// <returns>Короткая подпись (например, «MSAA 2×»).</returns>
    public static string AntiAliasingTitle(AntiAliasingMode mode) => mode switch
    {
        AntiAliasingMode.Fxaa => "FXAA",
        AntiAliasingMode.Msaa2X => "MSAA 2×",
        AntiAliasingMode.Msaa4X => "MSAA 4×",
        _ => "Выкл.",
    };

    /// <summary>Ограничивает режим сглаживания известными значениями перечисления.</summary>
    /// <param name="value">Произвольное число (например, из ползунка).</param>
    /// <returns>Корректный режим.</returns>
    public static AntiAliasingMode ClampAntiAliasing(double value)
    {
        int ordinal = (int)Math.Round(value);
        int max = (int)AntiAliasingMode.Msaa4X;
        return (AntiAliasingMode)Math.Clamp(ordinal, 0, max);
    }
}
