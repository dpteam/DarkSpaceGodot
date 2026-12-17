using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Onboarding;

/// <summary>Пресет помощи игроку: насколько подробные и частые подсказки показывать.</summary>
public enum AssistProfileKind
{
    /// <summary>Максимум подсказок: подробные шаги, частые советы, переключаемый бег.</summary>
    Beginner = 0,

    /// <summary>Стандартный баланс: понятные шаги и короткие советы без лишнего шума.</summary>
    Standard = 1,

    /// <summary>Минимум подсказок: только компактная карточка «что дальше» и предупреждения.</summary>
    Veteran = 2,
}

/// <summary>Уровень подробности текста в карточке подсказки.</summary>
public enum HintDetailLevel
{
    /// <summary>Только заголовок и действие.</summary>
    Minimal = 0,

    /// <summary>Заголовок, действие и короткое пояснение.</summary>
    Normal = 1,

    /// <summary>Заголовок, действие и полное пояснение «зачем».</summary>
    Full = 2,
}

/// <summary>
/// Неизменяемый профиль помощи: набор флагов для UI и правил подсказок. Не меняет физику
/// и симуляцию — только представление, частоту и подробность подсказок.
/// </summary>
public sealed record AssistProfile
{
    /// <summary>Идентификатор пресета.</summary>
    public AssistProfileKind Kind { get; init; } = AssistProfileKind.Standard;

    /// <summary>Короткое название для интерфейса («Новичок», «Стандарт», «Ветеран»).</summary>
    public string Label { get; init; } = string.Empty;

    /// <summary>Однострочное описание пресета.</summary>
    public string Summary { get; init; } = string.Empty;

    /// <summary>Подробность текста в карточке.</summary>
    public HintDetailLevel Detail { get; init; } = HintDetailLevel.Normal;

    /// <summary>Показывать ли постоянную карточку «Что дальше?».</summary>
    public bool ShowContextCard { get; init; } = true;

    /// <summary>Показывать ли короткие одноразовые/повторяемые советы.</summary>
    public bool ShowQuickTips { get; init; } = true;

    /// <summary>Показывать ли советы по передвижению (бег, прыжок, тяга).</summary>
    public bool ShowMovementTips { get; init; } = true;

    /// <summary>Показывать ли подсказки сближения и стыковки.</summary>
    public bool ShowDockingHints { get; init; } = true;

    /// <summary>Показывать ли подсказки захода на посадку.</summary>
    public bool ShowLandingHints { get; init; } = true;

    /// <summary>Показывать ли предупреждения (мало топлива, опасная среда, разрушенный корабль).</summary>
    public bool ShowWarnings { get; init; } = true;

    /// <summary>Бег по Shift работает как переключатель, а не только по удержанию.</summary>
    public bool ToggleSprint { get; init; }

    /// <summary>Разрешать ли помощнику автодоводку камеры по кнопке (чистые правила, без физики).</summary>
    public bool AutoCenterAssist { get; init; } = true;

    /// <summary>Сколько секунд держать на экране короткий совет.</summary>
    public double QuickTipDurationSeconds { get; init; } = 6.0;

    /// <summary>Множитель кулдауна повторяемых советов (меньше — чаще повтор).</summary>
    public double CooldownScale { get; init; } = 1.0;
}

/// <summary>Каталог пресетов помощи и операции выбора/переключения.</summary>
public static class AssistProfiles
{
    private static readonly AssistProfile BeginnerProfile = new()
    {
        Kind = AssistProfileKind.Beginner,
        Label = "Новичок",
        Summary = "Максимум подсказок: подробно объясняет, что нажать и куда идти.",
        Detail = HintDetailLevel.Full,
        ShowContextCard = true,
        ShowQuickTips = true,
        ShowMovementTips = true,
        ShowDockingHints = true,
        ShowLandingHints = true,
        ShowWarnings = true,
        ToggleSprint = true,
        AutoCenterAssist = true,
        QuickTipDurationSeconds = 10.0,
        CooldownScale = 0.5,
    };

    private static readonly AssistProfile StandardProfile = new()
    {
        Kind = AssistProfileKind.Standard,
        Label = "Стандарт",
        Summary = "Понятные подсказки без лишнего шума.",
        Detail = HintDetailLevel.Normal,
        ShowContextCard = true,
        ShowQuickTips = true,
        ShowMovementTips = true,
        ShowDockingHints = true,
        ShowLandingHints = true,
        ShowWarnings = true,
        ToggleSprint = false,
        AutoCenterAssist = true,
        QuickTipDurationSeconds = 6.0,
        CooldownScale = 1.0,
    };

    private static readonly AssistProfile VeteranProfile = new()
    {
        Kind = AssistProfileKind.Veteran,
        Label = "Ветеран",
        Summary = "Только главное: короткая карточка шага и важные предупреждения.",
        Detail = HintDetailLevel.Minimal,
        ShowContextCard = true,
        ShowQuickTips = false,
        ShowMovementTips = false,
        ShowDockingHints = false,
        ShowLandingHints = false,
        ShowWarnings = true,
        ToggleSprint = false,
        AutoCenterAssist = false,
        QuickTipDurationSeconds = 3.0,
        CooldownScale = 2.0,
    };

    private static readonly AssistProfile[] AllProfiles = { BeginnerProfile, StandardProfile, VeteranProfile };

    /// <summary>Все пресеты в порядке переключения: Новичок → Стандарт → Ветеран.</summary>
    public static IReadOnlyList<AssistProfile> All => AllProfiles;

    /// <summary>Возвращает профиль по идентификатору; неизвестное значение даёт «Стандарт».</summary>
    /// <param name="kind">Идентификатор пресета.</param>
    /// <returns>Профиль помощи.</returns>
    public static AssistProfile Get(AssistProfileKind kind) => kind switch
    {
        AssistProfileKind.Beginner => BeginnerProfile,
        AssistProfileKind.Veteran => VeteranProfile,
        _ => StandardProfile,
    };

    /// <summary>Возвращает профиль, безопасно нормализуя неизвестное значение перечисления.</summary>
    /// <param name="kind">Идентификатор пресета (может быть вне диапазона).</param>
    /// <returns>Нормализованный идентификатор пресета.</returns>
    public static AssistProfileKind NormalizeKind(AssistProfileKind kind) =>
        Enum.IsDefined(kind) ? kind : AssistProfileKind.Standard;

    /// <summary>Переключает пресет по кругу в указанном направлении.</summary>
    /// <param name="current">Текущий пресет.</param>
    /// <param name="direction">Направление: +1 — следующий, −1 — предыдущий.</param>
    /// <returns>Новый пресет.</returns>
    public static AssistProfileKind Cycle(AssistProfileKind current, int direction = 1)
    {
        int count = AllProfiles.Length;
        int index = (int)NormalizeKind(current);
        int step = direction < 0 ? -1 : 1;
        int next = ((index + step) % count + count) % count;
        return (AssistProfileKind)next;
    }

    /// <summary>Строка состояния профиля для карточки/диагностики.</summary>
    /// <param name="profile">Профиль.</param>
    /// <returns>Например, «Профиль помощи: Стандарт».</returns>
    public static string StatusLine(AssistProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return "Профиль помощи: " + profile.Label;
    }
}
