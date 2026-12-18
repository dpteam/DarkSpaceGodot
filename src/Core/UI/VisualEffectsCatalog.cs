using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;

namespace DarkSpace.Core.UI;

/// <summary>Группа (под-вкладка) настроек графики и эффектов.</summary>
public enum VisualEffectsGroup
{
    /// <summary>PS1-стиль: пиксель, дизеринг, палитра, скан-линии, дрожание вершин, Z-глубина, фильтрация.</summary>
    Ps1 = 0,

    /// <summary>Пост-эффекты: изгиб CRT/экрана, виньетка, зерно, bloom, аберрация, смаз движения.</summary>
    Post = 1,

    /// <summary>Камера и реакции: тряска, вспышки, виньетка урона.</summary>
    Camera = 2,

    /// <summary>Экран: FOV, сглаживание, vsync, масштаб HUD, фон субтитров.</summary>
    Screen = 3,

    /// <summary>Интерфейс/HUD: минимальный режим, авто-скрытие, трекер, карточка станции, новости.</summary>
    Hud = 4,

    /// <summary>Интерфейс и озвучка: подсказки, субтитры, TTS, язык.</summary>
    Interface = 5,
}

/// <summary>Тип ручки в интерфейсе настроек.</summary>
public enum VisualEffectsOptionKind
{
    /// <summary>Переключатель вкл/выкл (значение 0 или 1).</summary>
    Toggle = 0,

    /// <summary>Проценты: ползунок 0..100 (или меньше) с подписью «%».</summary>
    Percent = 1,

    /// <summary>Целое число в диапазоне (ползунок с шагом).</summary>
    Number = 2,

    /// <summary>Выбор из фиксированного списка (ползунок, подпись — название варианта).</summary>
    Choice = 3,
}

/// <summary>
/// Описание одной ручки настроек графики/эффектов: идентификатор, группа, подпись, диапазон и
/// типизированный доступ к <see cref="GameSettings"/> (включая поля <c>Controls</c> и <c>Tts</c>).
/// </summary>
/// <param name="Id">Стабильный идентификатор (используется тестами и логами).</param>
/// <param name="Group">Группа/под-вкладка.</param>
/// <param name="Label">Подпись для интерфейса.</param>
/// <param name="Kind">Тип ручки.</param>
/// <param name="Min">Минимум ползунка.</param>
/// <param name="Max">Максимум ползунка.</param>
/// <param name="Step">Шаг ползунка.</param>
/// <param name="Get">Читает значение из настроек.</param>
/// <param name="Set">Пишет значение в настройки (без клампа; кламп делает <see cref="Apply"/>).</param>
/// <param name="Format">Форматирует значение для подписи справа от ползунка.</param>
/// <param name="Hint">Пояснение (tooltip) или <see langword="null"/>.</param>
public sealed record VisualEffectsOption(
    string Id,
    VisualEffectsGroup Group,
    string Label,
    VisualEffectsOptionKind Kind,
    double Min,
    double Max,
    double Step,
    Func<GameSettings, double> Get,
    Action<GameSettings, double> Set,
    Func<double, string> Format,
    string? Hint = null)
{
    /// <summary>true, если ручка — переключатель.</summary>
    public bool IsToggle => Kind == VisualEffectsOptionKind.Toggle;

    /// <summary>Зажимает значение в диапазон ручки и выравнивает по шагу.</summary>
    /// <param name="value">Произвольное значение (может быть NaN/∞).</param>
    /// <returns>Корректное значение для <see cref="Apply"/>.</returns>
    public double Clamp(double value)
    {
        if (double.IsNaN(value))
        {
            return Min;
        }

        if (double.IsPositiveInfinity(value))
        {
            return Max;
        }

        if (double.IsNegativeInfinity(value))
        {
            return Min;
        }

        double clamped = Math.Clamp(value, Min, Max);
        if (Step <= 0.0)
        {
            return clamped;
        }

        double steps = Math.Round(clamped / Step, MidpointRounding.AwayFromZero);
        return Math.Clamp(steps * Step, Min, Max);
    }

    /// <summary>Читает текущее значение ручки из настроек.</summary>
    /// <param name="settings">Настройки игры.</param>
    /// <returns>Значение в единицах ползунка.</returns>
    public double Read(GameSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return Get(settings);
    }

    /// <summary>Зажимает значение, записывает его в настройки и нормализует секции.</summary>
    /// <param name="settings">Настройки игры (изменяются).</param>
    /// <param name="value">Новое значение в единицах ползунка.</param>
    public void Apply(GameSettings settings, double value)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Set(settings, Clamp(value));
        settings.Normalize();
    }

    /// <summary>Подпись значения для интерфейса.</summary>
    /// <param name="settings">Настройки игры.</param>
    /// <returns>Текст справа от ползунка.</returns>
    public string FormatValue(GameSettings settings) => Format(Read(settings));
}

/// <summary>
/// Каталог ручек графики, эффектов, экрана и интерфейса: единый источник для панели
/// «Графика и эффекты» и для тестов покрытия модели.
/// </summary>
/// <remarks>
/// Поля <see cref="VisualEffectsSettings"/> дополнены ручками из <c>GameSettings.Ps1Enabled</c>,
/// <c>ControlsSettings.ShowHints</c> и <c>TtsSettings</c> (озвучка/субтитры/язык), чтобы игрок
/// управлял всем визуальным опытом из одного места. Настройки качества мира (масштаб рендера,
/// LOD, тени, частицы, пыль, лимит FPS) остаются на вкладке «МИР» и здесь не дублируются.
/// </remarks>
public static class VisualEffectsCatalog
{
    private const int SubtitleSizeMax = 1;
    private const int TtsLanguageMax = 4;
    private const double ScanlinePercentMax = 25.0;
    private const double VignettePercentMax = 80.0;

    private static readonly IReadOnlyList<VisualEffectsGroup> GroupOrder = new[]
    {
        VisualEffectsGroup.Ps1,
        VisualEffectsGroup.Post,
        VisualEffectsGroup.Camera,
        VisualEffectsGroup.Screen,
        VisualEffectsGroup.Hud,
        VisualEffectsGroup.Interface,
    };

    private static readonly VisualEffectsOption[] AllOptions =
    {
        // ---- PS1-стиль ----
        Toggle(
            "ps1.master",
            VisualEffectsGroup.Ps1,
            "PS1-постобработка",
            g => g.Ps1Enabled,
            (g, value) => g.Ps1Enabled = value,
            "Главный выключатель постобработки PS1: пиксель, палитра, скан-линии и изгиб."),
        Number(
            "ps1.pixelSize",
            VisualEffectsGroup.Ps1,
            "Размер пикселя",
            VisualEffectsSettings.MinPixelSize,
            VisualEffectsSettings.MaxPixelSize,
            1,
            g => g.VisualEffects.PixelSize,
            (g, value) => g.VisualEffects.PixelSize = value,
            Integer),
        Toggle(
            "ps1.dither",
            VisualEffectsGroup.Ps1,
            "Дизеринг",
            g => g.VisualEffects.DitheringEnabled,
            (g, value) => g.VisualEffects.DitheringEnabled = value),
        Percent(
            "ps1.ditherStrength",
            VisualEffectsGroup.Ps1,
            "Сила дизеринга",
            100.0,
            g => g.VisualEffects.DitherStrength,
            (g, value) => g.VisualEffects.DitherStrength = value),
        Toggle(
            "ps1.colorDepth",
            VisualEffectsGroup.Ps1,
            "Квантование цвета",
            g => g.VisualEffects.ColorDepthEnabled,
            (g, value) => g.VisualEffects.ColorDepthEnabled = value),
        Number(
            "ps1.colorLevels",
            VisualEffectsGroup.Ps1,
            "Уровни цвета",
            VisualEffectsSettings.MinColorLevels,
            VisualEffectsSettings.MaxColorLevels,
            1,
            g => g.VisualEffects.ColorLevels,
            (g, value) => g.VisualEffects.ColorLevels = value,
            Integer),
        Toggle(
            "ps1.scanlines",
            VisualEffectsGroup.Ps1,
            "Скан-линии",
            g => g.VisualEffects.ScanlinesEnabled,
            (g, value) => g.VisualEffects.ScanlinesEnabled = value),
        Percent(
            "ps1.scanlineStrength",
            VisualEffectsGroup.Ps1,
            "Сила скан-линий",
            ScanlinePercentMax,
            g => g.VisualEffects.ScanlineStrength,
            (g, value) => g.VisualEffects.ScanlineStrength = value),
        Toggle(
            "ps1.vertexJitter",
            VisualEffectsGroup.Ps1,
            "Дрожание вершин",
            g => g.VisualEffects.VertexJitterEnabled,
            (g, value) => g.VisualEffects.VertexJitterEnabled = value,
            "PS1-дрожание геометрии: шейдеры мира читают hook-параметр дрожания."),
        Percent(
            "ps1.vertexJitterStrength",
            VisualEffectsGroup.Ps1,
            "Сила дрожания вершин",
            100.0,
            g => g.VisualEffects.VertexJitterStrength,
            (g, value) => g.VisualEffects.VertexJitterStrength = value),
        Toggle(
            "ps1.zDepth",
            VisualEffectsGroup.Ps1,
            "Z-глубина (PS1)",
            g => g.VisualEffects.ZDepthEnabled,
            (g, value) => g.VisualEffects.ZDepthEnabled = value,
            "Аффинное искажение текстур и грубая точность глубины, как на PS1."),
        Toggle(
            "ps1.textureFiltering",
            VisualEffectsGroup.Ps1,
            "Фильтрация текстур",
            g => g.VisualEffects.TextureFilteringEnabled,
            (g, value) => g.VisualEffects.TextureFilteringEnabled = value,
            "Выкл. — ближайший сосед (nearest), как на PS1; вкл. — сглаженные текстуры."),

        // ---- Пост-эффекты ----
        Toggle(
            "post.crtCurvature",
            VisualEffectsGroup.Post,
            "Изгиб CRT",
            g => g.VisualEffects.CrtCurvatureEnabled,
            (g, value) => g.VisualEffects.CrtCurvatureEnabled = value),
        Percent(
            "post.crtCurvatureStrength",
            VisualEffectsGroup.Post,
            "Сила изгиба CRT",
            100.0,
            g => g.VisualEffects.CrtCurvatureStrength,
            (g, value) => g.VisualEffects.CrtCurvatureStrength = value),
        Toggle(
            "post.screenCurvature",
            VisualEffectsGroup.Post,
            "Изгиб экрана (углы)",
            g => g.VisualEffects.ScreenCurvatureEnabled,
            (g, value) => g.VisualEffects.ScreenCurvatureEnabled = value,
            "Скругление углов кадра и лёгкая тень по краям — эффект выпуклого монитора."),
        Toggle(
            "post.vignette",
            VisualEffectsGroup.Post,
            "Виньетка",
            g => g.VisualEffects.VignetteEnabled,
            (g, value) => g.VisualEffects.VignetteEnabled = value),
        Percent(
            "post.vignetteStrength",
            VisualEffectsGroup.Post,
            "Сила виньетки",
            VignettePercentMax,
            g => g.VisualEffects.VignetteStrength,
            (g, value) => g.VisualEffects.VignetteStrength = value),
        Toggle(
            "post.grain",
            VisualEffectsGroup.Post,
            "Зерно",
            g => g.VisualEffects.GrainEnabled,
            (g, value) => g.VisualEffects.GrainEnabled = value),
        Percent(
            "post.grainStrength",
            VisualEffectsGroup.Post,
            "Сила зерна",
            100.0,
            g => g.VisualEffects.GrainStrength,
            (g, value) => g.VisualEffects.GrainStrength = value),
        Toggle(
            "post.bloom",
            VisualEffectsGroup.Post,
            "Bloom (свечение)",
            g => g.VisualEffects.BloomEnabled,
            (g, value) => g.VisualEffects.BloomEnabled = value),
        Percent(
            "post.bloomStrength",
            VisualEffectsGroup.Post,
            "Сила bloom",
            100.0,
            g => g.VisualEffects.BloomStrength,
            (g, value) => g.VisualEffects.BloomStrength = value),
        Toggle(
            "post.chroma",
            VisualEffectsGroup.Post,
            "Хроматическая аберрация",
            g => g.VisualEffects.ChromaticAberrationEnabled,
            (g, value) => g.VisualEffects.ChromaticAberrationEnabled = value),
        Percent(
            "post.chromaStrength",
            VisualEffectsGroup.Post,
            "Сила аберрации",
            100.0,
            g => g.VisualEffects.ChromaticAberrationStrength,
            (g, value) => g.VisualEffects.ChromaticAberrationStrength = value),
        Toggle(
            "post.motionBlur",
            VisualEffectsGroup.Post,
            "Смаз движения",
            g => g.VisualEffects.MotionBlurEnabled,
            (g, value) => g.VisualEffects.MotionBlurEnabled = value),
        Percent(
            "post.motionBlurStrength",
            VisualEffectsGroup.Post,
            "Сила смаза",
            100.0,
            g => g.VisualEffects.MotionBlurStrength,
            (g, value) => g.VisualEffects.MotionBlurStrength = value),

        // ---- Камера ----
        Toggle(
            "camera.shake",
            VisualEffectsGroup.Camera,
            "Тряска камеры",
            g => g.VisualEffects.CameraShakeEnabled,
            (g, value) => g.VisualEffects.CameraShakeEnabled = value),
        Percent(
            "camera.shakeStrength",
            VisualEffectsGroup.Camera,
            "Сила тряски",
            100.0,
            g => g.VisualEffects.CameraShakeScale,
            (g, value) => g.VisualEffects.CameraShakeScale = value),
        Toggle(
            "camera.flashes",
            VisualEffectsGroup.Camera,
            "Вспышки экрана",
            g => g.VisualEffects.FlashesEnabled,
            (g, value) => g.VisualEffects.FlashesEnabled = value),
        Percent(
            "camera.flashIntensity",
            VisualEffectsGroup.Camera,
            "Яркость вспышек",
            100.0,
            g => g.VisualEffects.FlashIntensity,
            (g, value) => g.VisualEffects.FlashIntensity = value),
        Toggle(
            "camera.damageVignette",
            VisualEffectsGroup.Camera,
            "Виньетка урона",
            g => g.VisualEffects.DamageVignetteEnabled,
            (g, value) => g.VisualEffects.DamageVignetteEnabled = value),
        Percent(
            "camera.damageVignetteStrength",
            VisualEffectsGroup.Camera,
            "Сила виньетки урона",
            100.0,
            g => g.VisualEffects.DamageVignetteStrength,
            (g, value) => g.VisualEffects.DamageVignetteStrength = value),

        // ---- Экран ----
        Number(
            "screen.fov",
            VisualEffectsGroup.Screen,
            "Угол обзора (FOV)",
            VisualEffectsSettings.MinFieldOfView,
            VisualEffectsSettings.MaxFieldOfView,
            1,
            g => g.VisualEffects.FieldOfView,
            (g, value) => g.VisualEffects.FieldOfView = value,
            Degrees),
        Choice(
            "screen.antiAliasing",
            VisualEffectsGroup.Screen,
            "Сглаживание",
            0,
            (int)AntiAliasingMode.Msaa4X,
            g => (int)g.VisualEffects.AntiAliasing,
            (g, value) => g.VisualEffects.AntiAliasing = VisualEffectsProfile.ClampAntiAliasing(value),
            value => VisualEffectsProfile.AntiAliasingTitle(VisualEffectsProfile.ClampAntiAliasing(value))),
        Toggle(
            "screen.vsync",
            VisualEffectsGroup.Screen,
            "Вертикальная синхронизация",
            g => g.VisualEffects.VsyncEnabled,
            (g, value) => g.VisualEffects.VsyncEnabled = value),
        Percent(
            "screen.subtitleBackground",
            VisualEffectsGroup.Screen,
            "Фон субтитров",
            100.0,
            g => g.VisualEffects.SubtitleBackgroundOpacity,
            (g, value) => g.VisualEffects.SubtitleBackgroundOpacity = value),

        // ---- Интерфейс / HUD ----
        Toggle(
            "hud.minimal",
            VisualEffectsGroup.Hud,
            "Минимальный HUD (одна строка)",
            g => g.Hud.MinimalHud,
            (g, value) => g.Hud.MinimalHud = value,
            "Оставить только строку смены и приборную панель: трекер, лента, компас, розыск, "
            + "карточка станции, задания, онбординг и ambient-чат скрываются."),
        Toggle(
            "hud.autoHideAmbient",
            VisualEffectsGroup.Hud,
            "Авто-скрытие подсказок и чата",
            g => g.Hud.AutoHideAmbient,
            (g, value) => g.Hud.AutoHideAmbient = value,
            "Краткие подсказки и компактный чат/бейдж экипажа исчезают после паузы без событий."),
        Number(
            "hud.ambientIdle",
            VisualEffectsGroup.Hud,
            "Скрывать через, с",
            HudSettings.MinAmbientIdleSeconds,
            HudSettings.MaxAmbientIdleSeconds,
            1,
            g => g.Hud.AmbientIdleSeconds,
            (g, value) => g.Hud.AmbientIdleSeconds = value,
            value => Integer(value) + " с",
            "Пауза без новых сообщений/подсказок перед авто-скрытием ambient-строк."),
        Toggle(
            "hud.questTracker",
            VisualEffectsGroup.Hud,
            "Трекер заданий",
            g => g.Hud.ShowQuestTracker,
            (g, value) => g.Hud.ShowQuestTracker = value,
            "Компактная плашка журнала заданий в полёте и в хабе станции."),
        Toggle(
            "hud.stationCard",
            VisualEffectsGroup.Hud,
            "Карточка станции",
            g => g.Hud.ShowStationCard,
            (g, value) => g.Hud.ShowStationCard = value,
            "Информационная карточка хаба: статус, цель, контракт, параметры станции."),
        Toggle(
            "hud.news",
            VisualEffectsGroup.Hud,
            "Новости и бегущая строка",
            g => g.Hud.ShowNews,
            (g, value) => g.Hud.ShowNews = value,
            "Слухи рынка и новости табло в карточке станции."),
        Number(
            "hud.opacity",
            VisualEffectsGroup.Hud,
            "Непрозрачность HUD",
            HudSettings.MinOpacityPercent,
            HudSettings.MaxOpacityPercent,
            5,
            g => g.Hud.OpacityPercent,
            (g, value) => g.Hud.OpacityPercent = value,
            PercentText,
            "Прозрачность строк и панелей HUD; 100% — как задумано, ниже — HUD мягче и не мешает обзору."),
        Number(
            "hud.scale",
            VisualEffectsGroup.Hud,
            "Масштаб HUD",
            HudSettings.MinScalePercent,
            HudSettings.MaxScalePercent,
            5,
            g => g.Hud.ScalePercent,
            (g, value) => g.Hud.ScalePercent = value,
            PercentText,
            "Масштаб HUD и интерфейса; 100% — базовая сетка 640×480, выше — крупнее всё меню."),

        // ---- Интерфейс и озвучка ----
        Toggle(
            "ui.hints",
            VisualEffectsGroup.Interface,
            "Подсказки управления",
            g => g.Controls.ShowHints,
            (g, value) => g.Controls.ShowHints = value),
        Toggle(
            "ui.subtitles",
            VisualEffectsGroup.Interface,
            "Субтитры",
            g => g.Tts.SubtitlesEnabled,
            (g, value) => g.Tts.SubtitlesEnabled = value),
        Choice(
            "ui.subtitleSize",
            VisualEffectsGroup.Interface,
            "Размер субтитров",
            0,
            SubtitleSizeMax,
            g => (int)g.Tts.SubtitleSize,
            (g, value) => g.Tts.SubtitleSize = (TtsSubtitleSize)Math.Clamp(value, 0, SubtitleSizeMax),
            value => value >= 0.5 ? "Крупный" : "Обычный"),
        Toggle(
            "ui.tts",
            VisualEffectsGroup.Interface,
            "Озвучка (TTS)",
            g => g.Tts.Enabled,
            (g, value) => g.Tts.Enabled = value),
        Toggle(
            "ui.ttsImportantOnly",
            VisualEffectsGroup.Interface,
            "TTS: только важное",
            g => g.Tts.ImportantOnly,
            (g, value) => g.Tts.ImportantOnly = value),
        Choice(
            "ui.ttsLanguage",
            VisualEffectsGroup.Interface,
            "Язык озвучки",
            0,
            TtsLanguageMax,
            g => (int)g.Tts.Language,
            (g, value) => g.Tts.Language = (TtsLanguage)Math.Clamp(value, 0, TtsLanguageMax),
            value => LanguageTitle((int)Math.Round(value))),
    };

    /// <summary>Все ручки каталога в порядке отображения.</summary>
    public static IReadOnlyList<VisualEffectsOption> Options => AllOptions;

    /// <summary>Группы в порядке под-вкладок.</summary>
    public static IReadOnlyList<VisualEffectsGroup> Groups => GroupOrder;

    /// <summary>Заголовок группы для под-вкладки.</summary>
    /// <param name="group">Группа.</param>
    /// <returns>Короткий заголовок (например, «PS1-СТИЛЬ»).</returns>
    public static string GroupTitle(VisualEffectsGroup group) => group switch
    {
        VisualEffectsGroup.Post => "ПОСТ-ЭФФЕКТЫ",
        VisualEffectsGroup.Camera => "КАМЕРА",
        VisualEffectsGroup.Screen => "ЭКРАН",
        VisualEffectsGroup.Hud => "ИНТЕРФЕЙС / HUD",
        VisualEffectsGroup.Interface => "ИНТЕРФЕЙС И ОЗВУЧКА",
        _ => "PS1-СТИЛЬ",
    };

    /// <summary>Короткое имя группы для кнопки под-вкладки.</summary>
    /// <param name="group">Группа.</param>
    /// <returns>Короткая подпись без пояснений.</returns>
    public static string GroupShortTitle(VisualEffectsGroup group) => group switch
    {
        VisualEffectsGroup.Post => "ПОСТ",
        VisualEffectsGroup.Camera => "КАМЕРА",
        VisualEffectsGroup.Screen => "ЭКРАН",
        VisualEffectsGroup.Hud => "HUD",
        VisualEffectsGroup.Interface => "ИНТЕРФЕЙС",
        _ => "PS1",
    };

    /// <summary>Ручки указанной группы в порядке отображения.</summary>
    /// <param name="group">Группа.</param>
    /// <returns>Список ручек (может быть пустым).</returns>
    public static IReadOnlyList<VisualEffectsOption> ForGroup(VisualEffectsGroup group)
    {
        var result = new List<VisualEffectsOption>();
        foreach (VisualEffectsOption option in AllOptions)
        {
            if (option.Group == group)
            {
                result.Add(option);
            }
        }

        return result;
    }

    /// <summary>Находит ручку по идентификатору.</summary>
    /// <param name="id">Идентификатор (например, <c>post.grain</c>).</param>
    /// <returns>Ручка либо <see langword="null"/>.</returns>
    public static VisualEffectsOption? Find(string id)
    {
        foreach (VisualEffectsOption option in AllOptions)
        {
            if (string.Equals(option.Id, id, StringComparison.Ordinal))
            {
                return option;
            }
        }

        return null;
    }

    /// <summary>Заголовок языка озвучки для интерфейса.</summary>
    /// <param name="language">Ординал <see cref="TtsLanguage"/>.</param>
    /// <returns>Название языка.</returns>
    public static string LanguageTitle(int language) => language switch
    {
        1 => "English",
        2 => "Lietuvių",
        3 => "Polski",
        4 => "Инопланетный",
        _ => "Русский",
    };

    private static string Integer(double value) => Math.Round(value).ToString(CultureInfo.InvariantCulture);

    private static string PercentText(double value) => Integer(value) + "%";

    private static string Degrees(double value) => Integer(value) + "°";

    private static VisualEffectsOption Toggle(
        string id,
        VisualEffectsGroup group,
        string label,
        Func<GameSettings, bool> get,
        Action<GameSettings, bool> set,
        string? hint = null)
        => new(
            id,
            group,
            label,
            VisualEffectsOptionKind.Toggle,
            0,
            1,
            1,
            settings => get(settings) ? 1 : 0,
            (settings, value) => set(settings, value >= 0.5),
            value => value >= 0.5 ? "Вкл." : "Выкл.",
            hint);

    private static VisualEffectsOption Number(
        string id,
        VisualEffectsGroup group,
        string label,
        int min,
        int max,
        int step,
        Func<GameSettings, int> get,
        Action<GameSettings, int> set,
        Func<double, string> format,
        string? hint = null)
        => new(
            id,
            group,
            label,
            VisualEffectsOptionKind.Number,
            min,
            max,
            step,
            settings => get(settings),
            (settings, value) => set(settings, (int)Math.Round(value)),
            format,
            hint);

    private static VisualEffectsOption Percent(
        string id,
        VisualEffectsGroup group,
        string label,
        double maxPercent,
        Func<GameSettings, float> get,
        Action<GameSettings, float> set,
        string? hint = null)
        => new(
            id,
            group,
            label,
            VisualEffectsOptionKind.Percent,
            0,
            maxPercent,
            1,
            settings => Math.Round(get(settings) * 100.0),
            (settings, value) => set(settings, (float)(value / 100.0)),
            PercentText,
            hint);

    private static VisualEffectsOption Choice(
        string id,
        VisualEffectsGroup group,
        string label,
        int min,
        int max,
        Func<GameSettings, int> get,
        Action<GameSettings, int> set,
        Func<double, string> format,
        string? hint = null)
        => new(
            id,
            group,
            label,
            VisualEffectsOptionKind.Choice,
            min,
            max,
            1,
            settings => get(settings),
            (settings, value) => set(settings, (int)Math.Round(value)),
            format,
            hint);
}
