using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.UI;

/// <summary>
/// Режим сглаживания (антиалиасинг) для 3D-кадров и интерфейса.
/// </summary>
/// <remarks>
/// Значения — ординалы, чтобы UI-ползунок и JSON не зависели от порядка объявления.
/// Маппинг в движок выполняет UI-слой (<c>VisualEffectsApplier</c>): <see cref="Off"/> и
/// <see cref="Fxaa"/> выключают MSAA, <see cref="Msaa2X"/>/<see cref="Msaa4X"/> задают кратность.
/// </remarks>
public enum AntiAliasingMode
{
    /// <summary>Без сглаживания (пиксельная кромка, как на PS1).</summary>
    Off = 0,

    /// <summary>Быстрый пост-фильтр FXAA (дешёвый вариант для слабых ПК).</summary>
    Fxaa = 1,

    /// <summary>MSAA 2×: компромисс качества и стоимости.</summary>
    Msaa2X = 2,

    /// <summary>MSAA 4×: максимум геометрического сглаживания.</summary>
    Msaa4X = 3,
}

/// <summary>
/// Настройки визуальных эффектов, экрана и интерфейса: независимые переключатели PS1-стиля
/// (дизеринг, глубина цвета/палитра, скан-линии, Z-глубина, дрожание вершин, фильтрация текстур,
/// изгиб CRT/экрана, виньетка, пиксель), пост-эффекты (зерно, bloom, хроматическая аберрация,
/// смаз движения), камерные эффекты (тряска, вспышки, виньетка урона), а также экранные и
/// интерфейсные ручки (FOV, сглаживание, vsync, масштаб HUD, фон субтитров).
/// </summary>
/// <remarks>
/// <para>
/// Чистая модель без Godot: сериализуется вложенным свойством <c>visualEffects</c> в
/// <c>user://settings.json</c> (camelCase, инвариантная культура). Ручки применяет UI-слой
/// (<c>Ps1Overlay</c> — шейдер постобработки, <c>VisualEffectsApplier</c> — движок и оверлеи),
/// а эффективные значения для шейдера считает <see cref="VisualEffectsProfile"/>, чтобы отключённый
/// переключатель гарантированно обнулял эффект, а не оставлял «полувключённое» значение.
/// </para>
/// <para>
/// <see cref="Normalize"/> зажимает числа в диапазоны, чинит NaN/∞, неизвестный enum заменяет
/// дефолтом и мигрирует старую схему версии 1 (только PS1-ручки) на текущую версию 2.
/// Все дефолты подобраны так, чтобы первый запуск выглядел ровно как прежде: пиксель 2,
/// 14 уровней цвета, мягкий дизеринг 0.35, скан-линии 0.03 и виньетка 0.16, а новые
/// пост-эффекты (зерно, bloom, аберрация, смаз, изгиб) по умолчанию выключены.
/// </para>
/// </remarks>
public sealed class VisualEffectsSettings
{
    /// <summary>Текущая версия схемы JSON (2 — добавлены пост-эффекты, камера, экран и интерфейс).</summary>
    public const int CurrentVersion = 2;

    /// <summary>Версия прежней схемы (только PS1-пиксель, дизеринг, скан-линии и виньетка).</summary>
    public const int LegacyVersion = 1;

    /// <summary>Минимальный размер «пикселя» в экранных точках.</summary>
    public const int MinPixelSize = 1;

    /// <summary>Максимальный размер «пикселя» (текст HUD уже нечитаем, но игроку виднее).</summary>
    public const int MaxPixelSize = 4;

    /// <summary>Размер «пикселя» по умолчанию (на 640×480 это 320×240 — родное разрешение PS1).</summary>
    public const int DefaultPixelSize = 2;

    /// <summary>Минимальное число уровней яркости на канал.</summary>
    public const int MinColorLevels = 2;

    /// <summary>Максимальное число уровней яркости на канал (практически «без квантования»).</summary>
    public const int MaxColorLevels = 64;

    /// <summary>Число уровней цвета по умолчанию: заметные ступени без потери деталей.</summary>
    public const int DefaultColorLevels = 14;

    /// <summary>Сила дизеринга по умолчанию.</summary>
    public const float DefaultDitherStrength = 0.35f;

    /// <summary>Сила скан-линий по умолчанию.</summary>
    public const float DefaultScanlineStrength = 0.03f;

    /// <summary>Максимальная сила скан-линий (выше — рябь и потеря яркости).</summary>
    public const float MaxScanlineStrength = 0.25f;

    /// <summary>Сила изгиба CRT по умолчанию (включается игроком).</summary>
    public const float DefaultCrtCurvatureStrength = 0.35f;

    /// <summary>Максимальная сила изгиба CRT.</summary>
    public const float MaxCrtCurvatureStrength = 1f;

    /// <summary>Сила виньетки по умолчанию.</summary>
    public const float DefaultVignetteStrength = 0.16f;

    /// <summary>Максимальная сила виньетки (края уходят в чёрный).</summary>
    public const float MaxVignetteStrength = 0.8f;

    /// <summary>Сила дрожания вершин по умолчанию.</summary>
    public const float DefaultVertexJitterStrength = 0.5f;

    /// <summary>Сила зерна по умолчанию.</summary>
    public const float DefaultGrainStrength = 0.12f;

    /// <summary>Сила bloom по умолчанию.</summary>
    public const float DefaultBloomStrength = 0.35f;

    /// <summary>Сила хроматической аберрации по умолчанию.</summary>
    public const float DefaultChromaticAberrationStrength = 0.25f;

    /// <summary>Сила смаза движения по умолчанию.</summary>
    public const float DefaultMotionBlurStrength = 0.2f;

    /// <summary>Множитель тряски камеры по умолчанию.</summary>
    public const float DefaultCameraShakeScale = 1f;

    /// <summary>Множитель яркости вспышек по умолчанию.</summary>
    public const float DefaultFlashIntensity = 1f;

    /// <summary>Множитель виньетки урона по умолчанию.</summary>
    public const float DefaultDamageVignetteStrength = 0.6f;

    /// <summary>Радиус скругления углов «экрана» в логических точках при включённом изгибе экрана.</summary>
    public const float ScreenCurvatureCornerRadius = 10f;

    /// <summary>Минимальный вертикальный угол обзора, градусы.</summary>
    public const int MinFieldOfView = 55;

    /// <summary>Максимальный вертикальный угол обзора, градусы.</summary>
    public const int MaxFieldOfView = 110;

    /// <summary>Угол обзора по умолчанию (совпадает с камерой кокпита <c>LandingCamera.CockpitFov</c>).</summary>
    public const int DefaultFieldOfView = 72;

    /// <summary>Минимальный масштаб HUD, %.</summary>
    public const int MinHudScalePercent = 75;

    /// <summary>Максимальный масштаб HUD, %.</summary>
    public const int MaxHudScalePercent = 150;

    /// <summary>Масштаб HUD по умолчанию, % (базовая сетка 640×480).</summary>
    public const int DefaultHudScalePercent = 100;

    /// <summary>Непрозрачность подложки субтитров по умолчанию (как в <c>SubtitleOverlay</c>).</summary>
    public const float DefaultSubtitleBackgroundOpacity = 0.86f;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>Версия схемы настроек эффектов (2 — текущая).</summary>
    public int Version { get; set; } = CurrentVersion;

    // ---- PS1: независимые переключатели ----

    /// <summary>Упорядоченный дизеринг Байера перед квантованием цвета.</summary>
    public bool DitheringEnabled { get; set; } = true;

    /// <summary>Сила дизеринга (0..1): 0 — чистые полосы, 1 — максимальный шум.</summary>
    public float DitherStrength { get; set; } = DefaultDitherStrength;

    /// <summary>Квантование цвета (ограничение палитры по уровням на канал).</summary>
    public bool ColorDepthEnabled { get; set; } = true;

    /// <summary>Число уровней яркости на канал (2..64).</summary>
    public int ColorLevels { get; set; } = DefaultColorLevels;

    /// <summary>Горизонтальные скан-линии CRT (по эффективным строкам).</summary>
    public bool ScanlinesEnabled { get; set; } = true;

    /// <summary>Сила скан-линий (0..0.25).</summary>
    public float ScanlineStrength { get; set; } = DefaultScanlineStrength;

    /// <summary>Размер «пикселя» в экранных точках (1..4): 1 — без пикселизации.</summary>
    public int PixelSize { get; set; } = DefaultPixelSize;

    /// <summary>Дрожание вершин (vertex snapping/jitter): геометрия «плывёт» как на PS1.</summary>
    public bool VertexJitterEnabled { get; set; } = true;

    /// <summary>Сила дрожания вершин (0..1); применяется шейдерами мира через hook-параметр.</summary>
    public float VertexJitterStrength { get; set; } = DefaultVertexJitterStrength;

    /// <summary>Эффект Z-глубины PS1: аффинное искажение текстур и грубая точность глубины.</summary>
    public bool ZDepthEnabled { get; set; } = true;

    /// <summary>
    /// Фильтрация текстур: <see langword="true"/> — сглаженная (bilinear), <see langword="false"/> —
    /// ближайший сосед (nearest), как на PS1. В проекте по умолчанию nearest.
    /// </summary>
    public bool TextureFilteringEnabled { get; set; }

    // ---- Пост-эффекты ----

    /// <summary>Изгиб CRT (баррел-дисторсия кадра).</summary>
    public bool CrtCurvatureEnabled { get; set; }

    /// <summary>Сила изгиба CRT (0..1).</summary>
    public float CrtCurvatureStrength { get; set; } = DefaultCrtCurvatureStrength;

    /// <summary>Изгиб «экрана»: скругление углов и лёгкая тень по краям кадра.</summary>
    public bool ScreenCurvatureEnabled { get; set; }

    /// <summary>Виньетка по краям кадра.</summary>
    public bool VignetteEnabled { get; set; } = true;

    /// <summary>Сила виньетки (0..0.8).</summary>
    public float VignetteStrength { get; set; } = DefaultVignetteStrength;

    /// <summary>Плёночное зерно (шум по кадру).</summary>
    public bool GrainEnabled { get; set; }

    /// <summary>Сила зерна (0..1).</summary>
    public float GrainStrength { get; set; } = DefaultGrainStrength;

    /// <summary>Bloom/свечение ярких участков.</summary>
    public bool BloomEnabled { get; set; }

    /// <summary>Сила bloom (0..1).</summary>
    public float BloomStrength { get; set; } = DefaultBloomStrength;

    /// <summary>Хроматическая аберрация (расщепление RGB к краям кадра).</summary>
    public bool ChromaticAberrationEnabled { get; set; }

    /// <summary>Сила хроматической аберрации (0..1).</summary>
    public float ChromaticAberrationStrength { get; set; } = DefaultChromaticAberrationStrength;

    /// <summary>Смаз движения (motion blur) пост-эффектом.</summary>
    public bool MotionBlurEnabled { get; set; }

    /// <summary>Сила смаза движения (0..1).</summary>
    public float MotionBlurStrength { get; set; } = DefaultMotionBlurStrength;

    // ---- Камера и реакции на события ----

    /// <summary>Тряска камеры от ударов, перегрузок и взрывов.</summary>
    public bool CameraShakeEnabled { get; set; } = true;

    /// <summary>Множитель тряски камеры (0..1); 0 — тряски нет, 1 — полная.</summary>
    public float CameraShakeScale { get; set; } = DefaultCameraShakeScale;

    /// <summary>Вспышки экрана (молнии, выстрелы, ореолы).</summary>
    public bool FlashesEnabled { get; set; } = true;

    /// <summary>Множитель яркости вспышек (0..1).</summary>
    public float FlashIntensity { get; set; } = DefaultFlashIntensity;

    /// <summary>Виньетка урона/опасности (красная кромка при попаданиях).</summary>
    public bool DamageVignetteEnabled { get; set; } = true;

    /// <summary>Множитель виньетки урона (0..1).</summary>
    public float DamageVignetteStrength { get; set; } = DefaultDamageVignetteStrength;

    // ---- Экран и интерфейс ----

    /// <summary>Вертикальный угол обзора камеры (55..110 градусов).</summary>
    public int FieldOfView { get; set; } = DefaultFieldOfView;

    /// <summary>Режим сглаживания (MSAA/FXAA).</summary>
    public AntiAliasingMode AntiAliasing { get; set; } = AntiAliasingMode.Msaa2X;

    /// <summary>Вертикальная синхронизация (vsync).</summary>
    public bool VsyncEnabled { get; set; } = true;

    /// <summary>Масштаб HUD и интерфейса, % (75..150).</summary>
    public int HudScalePercent { get; set; } = DefaultHudScalePercent;

    /// <summary>Непрозрачность подложки субтитров (0 = без фона, 1 = плотная плашка).</summary>
    public float SubtitleBackgroundOpacity { get; set; } = DefaultSubtitleBackgroundOpacity;

    /// <summary>Множитель тряски камеры, выведенный из переключателя (0 — выключено).</summary>
    [JsonIgnore]
    public float EffectiveCameraShake => CameraShakeEnabled ? ClampUnit(CameraShakeScale, DefaultCameraShakeScale) : 0f;

    /// <summary>Множитель виньетки урона, выведенный из переключателя (0 — выключено).</summary>
    [JsonIgnore]
    public float EffectiveDamageVignette =>
        DamageVignetteEnabled ? ClampUnit(DamageVignetteStrength, DefaultDamageVignetteStrength) : 0f;

    /// <summary>Множитель яркости вспышек, выведенный из переключателя (0 — выключено).</summary>
    [JsonIgnore]
    public float EffectiveFlashIntensity => FlashesEnabled ? ClampUnit(FlashIntensity, DefaultFlashIntensity) : 0f;

    /// <summary>Множитель масштаба HUD (0.75..1.5), то есть <see cref="HudScalePercent"/> / 100.</summary>
    [JsonIgnore]
    public float HudScaleFactor => ClampInt(HudScalePercent, MinHudScalePercent, MaxHudScalePercent) / 100f;

    /// <summary>Возвращает глубокую копию настроек эффектов.</summary>
    public VisualEffectsSettings Clone() => new()
    {
        Version = Version,
        DitheringEnabled = DitheringEnabled,
        DitherStrength = DitherStrength,
        ColorDepthEnabled = ColorDepthEnabled,
        ColorLevels = ColorLevels,
        ScanlinesEnabled = ScanlinesEnabled,
        ScanlineStrength = ScanlineStrength,
        PixelSize = PixelSize,
        VertexJitterEnabled = VertexJitterEnabled,
        VertexJitterStrength = VertexJitterStrength,
        ZDepthEnabled = ZDepthEnabled,
        TextureFilteringEnabled = TextureFilteringEnabled,
        CrtCurvatureEnabled = CrtCurvatureEnabled,
        CrtCurvatureStrength = CrtCurvatureStrength,
        ScreenCurvatureEnabled = ScreenCurvatureEnabled,
        VignetteEnabled = VignetteEnabled,
        VignetteStrength = VignetteStrength,
        GrainEnabled = GrainEnabled,
        GrainStrength = GrainStrength,
        BloomEnabled = BloomEnabled,
        BloomStrength = BloomStrength,
        ChromaticAberrationEnabled = ChromaticAberrationEnabled,
        ChromaticAberrationStrength = ChromaticAberrationStrength,
        MotionBlurEnabled = MotionBlurEnabled,
        MotionBlurStrength = MotionBlurStrength,
        CameraShakeEnabled = CameraShakeEnabled,
        CameraShakeScale = CameraShakeScale,
        FlashesEnabled = FlashesEnabled,
        FlashIntensity = FlashIntensity,
        DamageVignetteEnabled = DamageVignetteEnabled,
        DamageVignetteStrength = DamageVignetteStrength,
        FieldOfView = FieldOfView,
        AntiAliasing = AntiAliasing,
        VsyncEnabled = VsyncEnabled,
        HudScalePercent = HudScalePercent,
        SubtitleBackgroundOpacity = SubtitleBackgroundOpacity,
    };

    /// <summary>Копирует все поля (включая версию схемы) из других настроек эффектов.</summary>
    /// <param name="other">Источник копирования.</param>
    public void CopyFrom(VisualEffectsSettings other)
    {
        ArgumentNullException.ThrowIfNull(other);
        Version = other.Version;
        DitheringEnabled = other.DitheringEnabled;
        DitherStrength = other.DitherStrength;
        ColorDepthEnabled = other.ColorDepthEnabled;
        ColorLevels = other.ColorLevels;
        ScanlinesEnabled = other.ScanlinesEnabled;
        ScanlineStrength = other.ScanlineStrength;
        PixelSize = other.PixelSize;
        VertexJitterEnabled = other.VertexJitterEnabled;
        VertexJitterStrength = other.VertexJitterStrength;
        ZDepthEnabled = other.ZDepthEnabled;
        TextureFilteringEnabled = other.TextureFilteringEnabled;
        CrtCurvatureEnabled = other.CrtCurvatureEnabled;
        CrtCurvatureStrength = other.CrtCurvatureStrength;
        ScreenCurvatureEnabled = other.ScreenCurvatureEnabled;
        VignetteEnabled = other.VignetteEnabled;
        VignetteStrength = other.VignetteStrength;
        GrainEnabled = other.GrainEnabled;
        GrainStrength = other.GrainStrength;
        BloomEnabled = other.BloomEnabled;
        BloomStrength = other.BloomStrength;
        ChromaticAberrationEnabled = other.ChromaticAberrationEnabled;
        ChromaticAberrationStrength = other.ChromaticAberrationStrength;
        MotionBlurEnabled = other.MotionBlurEnabled;
        MotionBlurStrength = other.MotionBlurStrength;
        CameraShakeEnabled = other.CameraShakeEnabled;
        CameraShakeScale = other.CameraShakeScale;
        FlashesEnabled = other.FlashesEnabled;
        FlashIntensity = other.FlashIntensity;
        DamageVignetteEnabled = other.DamageVignetteEnabled;
        DamageVignetteStrength = other.DamageVignetteStrength;
        FieldOfView = other.FieldOfView;
        AntiAliasing = other.AntiAliasing;
        VsyncEnabled = other.VsyncEnabled;
        HudScalePercent = other.HudScalePercent;
        SubtitleBackgroundOpacity = other.SubtitleBackgroundOpacity;
    }

    /// <summary>Сбрасывает все ручки эффектов, экрана и интерфейса к значениям по умолчанию.</summary>
    /// <remarks>
    /// Настройки звука, управления и озвучки не трогаются: у них свои кнопки сброса.
    /// </remarks>
    public void ResetToDefaults()
    {
        CopyFrom(new VisualEffectsSettings());
    }

    /// <summary>
    /// Приводит значения к допустимым диапазонам: неизвестная версия/режим сглаживания
    /// сбрасываются, числа зажимаются (NaN/∞ заменяются дефолтами), схема версии 1
    /// мигрирует на текущую с безопасными дефолтами новых полей.
    /// </summary>
    public void Normalize()
    {
        bool legacy = Version == LegacyVersion && CurrentVersion > LegacyVersion;
        Version = CurrentVersion;

        if (!Enum.IsDefined(AntiAliasing))
        {
            AntiAliasing = AntiAliasingMode.Msaa2X;
        }

        PixelSize = ClampInt(PixelSize, MinPixelSize, MaxPixelSize);
        ColorLevels = ClampInt(ColorLevels, MinColorLevels, MaxColorLevels);
        DitherStrength = ClampUnit(DitherStrength, DefaultDitherStrength);
        ScanlineStrength = ClampRange(ScanlineStrength, MaxScanlineStrength, DefaultScanlineStrength);
        CrtCurvatureStrength = ClampRange(
            CrtCurvatureStrength,
            MaxCrtCurvatureStrength,
            DefaultCrtCurvatureStrength);
        VignetteStrength = ClampRange(VignetteStrength, MaxVignetteStrength, DefaultVignetteStrength);
        VertexJitterStrength = ClampUnit(VertexJitterStrength, DefaultVertexJitterStrength);
        GrainStrength = ClampUnit(GrainStrength, DefaultGrainStrength);
        BloomStrength = ClampUnit(BloomStrength, DefaultBloomStrength);
        ChromaticAberrationStrength = ClampUnit(ChromaticAberrationStrength, DefaultChromaticAberrationStrength);
        MotionBlurStrength = ClampUnit(MotionBlurStrength, DefaultMotionBlurStrength);
        CameraShakeScale = ClampUnit(CameraShakeScale, DefaultCameraShakeScale);
        FlashIntensity = ClampUnit(FlashIntensity, DefaultFlashIntensity);
        DamageVignetteStrength = ClampUnit(DamageVignetteStrength, DefaultDamageVignetteStrength);
        FieldOfView = ClampInt(FieldOfView, MinFieldOfView, MaxFieldOfView);
        HudScalePercent = ClampInt(HudScalePercent, MinHudScalePercent, MaxHudScalePercent);
        SubtitleBackgroundOpacity = ClampUnit(SubtitleBackgroundOpacity, DefaultSubtitleBackgroundOpacity);

        if (legacy)
        {
            ApplyLegacyDefaults();
        }
    }

    /// <summary>Сериализует настройки эффектов в отформатированный JSON (camelCase, инвариантная культура).</summary>
    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    /// <summary>Разбирает JSON эффектов; при ошибке возвращает false и настройки по умолчанию.</summary>
    /// <param name="json">Текст JSON.</param>
    /// <param name="settings">Результат (нормализованный) либо новые настройки по умолчанию при ошибке.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран.</returns>
    public static bool TryFromJson(string? json, out VisualEffectsSettings settings)
    {
        settings = new VisualEffectsSettings();
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            VisualEffectsSettings? parsed = JsonSerializer.Deserialize<VisualEffectsSettings>(json, JsonOptions);
            if (parsed == null)
            {
                return false;
            }

            parsed.Normalize();
            settings = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>
    /// Дозаполняет поля, появившиеся в схеме версии 2 (пост-эффекты, камера, экран, интерфейс),
    /// консервативными дефолтами; прежние PS1-ручки сохраняются как есть.
    /// </summary>
    private void ApplyLegacyDefaults()
    {
        var defaults = new VisualEffectsSettings();
        CrtCurvatureEnabled = defaults.CrtCurvatureEnabled;
        CrtCurvatureStrength = defaults.CrtCurvatureStrength;
        ScreenCurvatureEnabled = defaults.ScreenCurvatureEnabled;
        GrainEnabled = defaults.GrainEnabled;
        GrainStrength = defaults.GrainStrength;
        BloomEnabled = defaults.BloomEnabled;
        BloomStrength = defaults.BloomStrength;
        ChromaticAberrationEnabled = defaults.ChromaticAberrationEnabled;
        ChromaticAberrationStrength = defaults.ChromaticAberrationStrength;
        MotionBlurEnabled = defaults.MotionBlurEnabled;
        MotionBlurStrength = defaults.MotionBlurStrength;
        CameraShakeEnabled = defaults.CameraShakeEnabled;
        CameraShakeScale = defaults.CameraShakeScale;
        FlashesEnabled = defaults.FlashesEnabled;
        FlashIntensity = defaults.FlashIntensity;
        DamageVignetteEnabled = defaults.DamageVignetteEnabled;
        DamageVignetteStrength = defaults.DamageVignetteStrength;
        FieldOfView = defaults.FieldOfView;
        AntiAliasing = defaults.AntiAliasing;
        VsyncEnabled = defaults.VsyncEnabled;
        HudScalePercent = defaults.HudScalePercent;
        SubtitleBackgroundOpacity = defaults.SubtitleBackgroundOpacity;
    }

    private static float ClampUnit(float value, float fallback)
        => float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : fallback;

    private static float ClampRange(float value, float max, float fallback)
    {
        if (!float.IsFinite(value))
        {
            return fallback;
        }

        return Math.Clamp(value, 0f, max);
    }

    private static int ClampInt(int value, int min, int max) => Math.Clamp(value, min, max);
}
