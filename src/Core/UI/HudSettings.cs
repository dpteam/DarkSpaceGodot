using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.UI;

/// <summary>
/// Пользовательские настройки HUD: минимальный режим «одна строка», авто-скрытие ненавязчивых
/// подсказок и чата, отдельные выключатели трекера заданий, карточки станции и новостей/бегущей
/// строки, а также прозрачность и масштаб интерфейса поверх мира.
/// </summary>
/// <remarks>
/// <para>
/// Чистая модель без Godot: живёт аддитивной секцией <c>hud</c> в <c>user://settings.json</c>,
/// а применение к оверлеям выполняет тонкий UI-слой (<c>HudSettingsAccess</c> вместе с
/// <see cref="HudVisibilityPolicy"/>). Поля только описывают политику — вёрстка HUD и зоны
/// 640×480 остаются в оверлеях, поэтому флаги можно добавлять, не переписывая раскладку.
/// </para>
/// <para>
/// Совместимость: старый файл без секции <c>hud</c> получает значения по умолчанию, а прежний
/// масштаб HUD из <c>visualEffects.hudScalePercent</c> переносится в <see cref="ScalePercent"/>
/// один раз (см. <c>GameSettings.Normalize</c>). Сама секция версионируется полем
/// <see cref="Version"/>: неизвестная/будущая версия сбрасывается на текущую, числа зажимаются,
/// битый JSON не мешает запуску.
/// </para>
/// <para>
/// Настройки не зависят от сцены: одинаково работают в полёте, на поверхности и в хабе станции,
/// то есть остаются частью одного бесшовного мира, а не отдельного «экрана HUD».
/// </para>
/// </remarks>
public sealed class HudSettings
{
    /// <summary>Текущая версия схемы JSON секции <c>hud</c>.</summary>
    public const int CurrentVersion = 1;

    /// <summary>Минимальная непрозрачность HUD, % (ниже текст 640×480 уже не читается).</summary>
    public const int MinOpacityPercent = 60;

    /// <summary>Максимальная непрозрачность HUD, % (обычный вид).</summary>
    public const int MaxOpacityPercent = 100;

    /// <summary>Непрозрачность HUD по умолчанию, %.</summary>
    public const int DefaultOpacityPercent = 100;

    /// <summary>Минимальная пауза активности перед авто-скрытием ambient-строк, секунды.</summary>
    public const int MinAmbientIdleSeconds = 3;

    /// <summary>Максимальная пауза активности перед авто-скрытием ambient-строк, секунды.</summary>
    public const int MaxAmbientIdleSeconds = 20;

    /// <summary>Пауза активности по умолчанию перед авто-скрытием ambient-строк, секунды.</summary>
    public const int DefaultAmbientIdleSeconds = 6;

    /// <summary>Минимальный масштаб HUD, % (общий с секцией эффектов).</summary>
    public const int MinScalePercent = VisualEffectsSettings.MinHudScalePercent;

    /// <summary>Максимальный масштаб HUD, % (общий с секцией эффектов).</summary>
    public const int MaxScalePercent = VisualEffectsSettings.MaxHudScalePercent;

    /// <summary>Масштаб HUD по умолчанию, %.</summary>
    public const int DefaultScalePercent = VisualEffectsSettings.DefaultHudScalePercent;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>Версия схемы настроек HUD.</summary>
    public int Version { get; set; } = CurrentVersion;

    /// <summary>
    /// Минимальный HUD: одна строка смены и приборная панель, без трекера, ленты, карточки
    /// станции, плашки заданий, онбординга и ambient-чата.
    /// </summary>
    public bool MinimalHud { get; set; }

    /// <summary>
    /// Авто-скрытие ambient-строк: после <see cref="AmbientIdleSeconds"/> секунд без новых событий
    /// исчезают компактный чат, бейдж экипажа и лента уведомлений (краткие подсказки и так живут 4–6 с).
    /// </summary>
    public bool AutoHideAmbient { get; set; } = true;

    /// <summary>Пауза без событий перед авто-скрытием ambient-строк, секунды (3..20).</summary>
    public int AmbientIdleSeconds { get; set; } = DefaultAmbientIdleSeconds;

    /// <summary>Показывать компактную плашку журнала заданий в полёте и хабе.</summary>
    public bool ShowQuestTracker { get; set; } = true;

    /// <summary>Показывать информационную карточку станции в хабе.</summary>
    public bool ShowStationCard { get; set; } = true;

    /// <summary>Показывать новости/бегущую строку (слух станции в карточке хаба).</summary>
    public bool ShowNews { get; set; } = true;

    /// <summary>Непрозрачность HUD, % (60..100; 100 — как задумано).</summary>
    public int OpacityPercent { get; set; } = DefaultOpacityPercent;

    /// <summary>
    /// Масштаб HUD, % (75..150). Значение общее с <see cref="VisualEffectsSettings.HudScalePercent"/>
    /// и синхронизируется в <c>GameSettings.Normalize</c>, чтобы движок читал один источник.
    /// </summary>
    public int ScalePercent { get; set; } = DefaultScalePercent;

    /// <summary>Множитель непрозрачности HUD (0.6..1.0) для <c>CanvasItem.Modulate</c>.</summary>
    [JsonIgnore]
    public float OpacityFactor => Math.Clamp(OpacityPercent, MinOpacityPercent, MaxOpacityPercent) / 100f;

    /// <summary>Множитель масштаба HUD (0.75..1.5).</summary>
    [JsonIgnore]
    public float ScaleFactor => Math.Clamp(ScalePercent, MinScalePercent, MaxScalePercent) / 100f;

    /// <summary>Возвращает глубокую копию настроек HUD.</summary>
    public HudSettings Clone() => new()
    {
        Version = Version,
        MinimalHud = MinimalHud,
        AutoHideAmbient = AutoHideAmbient,
        AmbientIdleSeconds = AmbientIdleSeconds,
        ShowQuestTracker = ShowQuestTracker,
        ShowStationCard = ShowStationCard,
        ShowNews = ShowNews,
        OpacityPercent = OpacityPercent,
        ScalePercent = ScalePercent,
    };

    /// <summary>Копирует все поля из других настроек HUD.</summary>
    /// <param name="other">Источник копирования.</param>
    public void CopyFrom(HudSettings other)
    {
        ArgumentNullException.ThrowIfNull(other);
        Version = other.Version;
        MinimalHud = other.MinimalHud;
        AutoHideAmbient = other.AutoHideAmbient;
        AmbientIdleSeconds = other.AmbientIdleSeconds;
        ShowQuestTracker = other.ShowQuestTracker;
        ShowStationCard = other.ShowStationCard;
        ShowNews = other.ShowNews;
        OpacityPercent = other.OpacityPercent;
        ScalePercent = other.ScalePercent;
    }

    /// <summary>Сбрасывает раздел HUD к значениям по умолчанию.</summary>
    public void ResetToDefaults() => CopyFrom(new HudSettings());

    /// <summary>
    /// Приводит значения к допустимым диапазонам и обновляет версию схемы: битый JSON, NaN и
    /// неизвестные числа не ломают запуск, а раздел остаётся безопасным для 640×480.
    /// </summary>
    public void Normalize()
    {
        Version = CurrentVersion;
        AmbientIdleSeconds = Math.Clamp(AmbientIdleSeconds, MinAmbientIdleSeconds, MaxAmbientIdleSeconds);
        OpacityPercent = Math.Clamp(OpacityPercent, MinOpacityPercent, MaxOpacityPercent);
        ScalePercent = Math.Clamp(ScalePercent, MinScalePercent, MaxScalePercent);
    }

    /// <summary>Сериализует настройки HUD в отформатированный JSON (camelCase, инвариантная культура).</summary>
    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    /// <summary>Разбирает JSON настроек HUD; при ошибке возвращает <see langword="false"/> и дефолты.</summary>
    /// <param name="json">Текст JSON.</param>
    /// <param name="settings">Результат (нормализованный) либо новые настройки при ошибке.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран.</returns>
    public static bool TryFromJson(string? json, out HudSettings settings)
    {
        settings = new HudSettings();
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            HudSettings? parsed = JsonSerializer.Deserialize<HudSettings>(json, JsonOptions);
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
}

/// <summary>
/// Чистая политика видимости HUD по настройкам игрока: какие постоянные строки и панели
/// показывать, когда ambient-строки считаются «затихшими» и с какой непрозрачностью рисовать.
/// </summary>
/// <remarks>
/// <para>
/// Политика не знает о Godot и не хранит состояние: время простоя передаёт вызывающий оверлей.
/// Оверлеи спрашивают её вместо собственных условий, поэтому одна настройка одинаково действует
/// в полёте, на поверхности и в хабе — HUD остаётся частью одного мира.
/// </para>
/// <para>
/// Минимальный режим не убирает жизненно важное: верхнюю строку смены, приборную панель,
/// строку цели и субтитры. Он прячет только «шум» — трекер, ленту уведомлений, компас, розыск,
/// карточку станции, плашку заданий, онбординг и ambient-чат.
/// </para>
/// </remarks>
public static class HudVisibilityPolicy
{
    /// <summary>Показывать панель систем/режима скорости в полёте.</summary>
    /// <param name="settings">Настройки HUD (не <see langword="null"/>).</param>
    /// <returns><see langword="false"/> в минимальном режиме.</returns>
    public static bool ShowSystemsPanel(HudSettings settings) => !settings.MinimalHud;

    /// <summary>Показывать компактный индикатор розыска.</summary>
    /// <param name="settings">Настройки HUD.</param>
    /// <returns><see langword="false"/> в минимальном режиме.</returns>
    public static bool ShowWantedBadge(HudSettings settings) => !settings.MinimalHud;

    /// <summary>Показывать компас цели контракта.</summary>
    /// <param name="settings">Настройки HUD.</param>
    /// <returns><see langword="false"/> в минимальном режиме.</returns>
    public static bool ShowContractCompass(HudSettings settings) => !settings.MinimalHud;

    /// <summary>Показывать трекер активного контракта смены.</summary>
    /// <param name="settings">Настройки HUD.</param>
    /// <returns><see langword="false"/> в минимальном режиме.</returns>
    public static bool ShowContractTracker(HudSettings settings) => !settings.MinimalHud;

    /// <summary>Показывать ленту уведомлений смены.</summary>
    /// <param name="settings">Настройки HUD.</param>
    /// <returns><see langword="false"/> в минимальном режиме.</returns>
    public static bool ShowNoticeFeed(HudSettings settings) => !settings.MinimalHud;

    /// <summary>Показывать компактную плашку журнала заданий.</summary>
    /// <param name="settings">Настройки HUD.</param>
    /// <returns><see langword="false"/>, если трекер выключен или включён минимальный режим.</returns>
    public static bool ShowQuestTracker(HudSettings settings)
        => settings.ShowQuestTracker && !settings.MinimalHud;

    /// <summary>Показывать информационную карточку станции в хабе.</summary>
    /// <param name="settings">Настройки HUD.</param>
    /// <returns><see langword="false"/>, если карточка выключена или включён минимальный режим.</returns>
    public static bool ShowStationCard(HudSettings settings)
        => settings.ShowStationCard && !settings.MinimalHud;

    /// <summary>Показывать новости/бегущую строку станции.</summary>
    /// <param name="settings">Настройки HUD.</param>
    /// <returns><see langword="false"/>, если новости выключены или включён минимальный режим.</returns>
    public static bool ShowNewsLine(HudSettings settings) => settings.ShowNews && !settings.MinimalHud;

    /// <summary>Показывать карточку онбординга «что дальше».</summary>
    /// <param name="settings">Настройки HUD.</param>
    /// <returns><see langword="false"/> в минимальном режиме.</returns>
    public static bool ShowOnboardingCard(HudSettings settings) => !settings.MinimalHud;

    /// <summary>Показывать краткие контекстные подсказки (они и так живут 4–6 секунд).</summary>
    /// <param name="settings">Настройки HUD.</param>
    /// <returns><see langword="false"/> только в минимальном режиме «одна строка».</returns>
    public static bool ShowTransientHints(HudSettings settings) => !settings.MinimalHud;

    /// <summary>Считаются ли ambient-строки затихшими (их пора скрыть).</summary>
    /// <param name="settings">Настройки HUD.</param>
    /// <param name="idleSeconds">Секунды без новых событий (отрицательное — считаем нулём).</param>
    /// <returns><see langword="true"/>, если авто-скрытие включено и пауза превысила порог.</returns>
    public static bool AmbientIdle(HudSettings settings, double idleSeconds)
    {
        if (!settings.AutoHideAmbient)
        {
            return false;
        }

        double idle = double.IsFinite(idleSeconds) ? Math.Max(0.0, idleSeconds) : 0.0;
        return idle >= Math.Clamp(settings.AmbientIdleSeconds, HudSettings.MinAmbientIdleSeconds, HudSettings.MaxAmbientIdleSeconds);
    }

    /// <summary>Показывать компактный ambient-чат и бейдж экипажа.</summary>
    /// <param name="settings">Настройки HUD.</param>
    /// <param name="idleSeconds">Секунды без новых сообщений.</param>
    /// <returns><see langword="false"/> в минимальном режиме или после затишья.</returns>
    public static bool ShowAmbientChat(HudSettings settings, double idleSeconds)
        => !settings.MinimalHud && !AmbientIdle(settings, idleSeconds);

    /// <summary>Непрозрачность HUD (0.6..1.0) для <c>CanvasItem.Modulate.A</c>.</summary>
    /// <param name="settings">Настройки HUD.</param>
    /// <returns>Множитель альфы.</returns>
    public static float Opacity(HudSettings settings) => settings.OpacityFactor;
}