using System;
using System.Globalization;

namespace DarkSpace.Core.Wonders;

/// <summary>
/// Неизменяемое описание маленького чуда: где живёт, как находится, что пишет в журнал и что даёт.
/// </summary>
/// <remarks>
/// <para>
/// Все тексты — короткие строки для PS1-панели 640×480; длины ограничены константами
/// <c>Max*Length</c>. Конструктор проверяет инварианты, поэтому любой экземпляр каталога
/// и любой успешно разобранный JSON заведомо корректен.
/// </para>
/// <para>
/// Единицы <see cref="TriggerRadius"/>: для <see cref="SmallWonderRealm.Space"/> — а.е.,
/// для <see cref="SmallWonderRealm.Station"/> и <see cref="SmallWonderRealm.Surface"/> — метры.
/// Для наблюдений (<see cref="SmallWonderTriggerKind.Observation"/>) радиус и выдержка равны нулю.
/// </para>
/// </remarks>
public sealed class SmallWonderDefinition
{
    /// <summary>Максимальная длина заголовка чуда.</summary>
    public const int MaxTitleLength = 44;

    /// <summary>Максимальная длина записи журнала.</summary>
    public const int MaxTextLength = 150;

    /// <summary>Максимальная длина пояснения о поведении.</summary>
    public const int MaxBehaviorLength = 150;

    /// <summary>Максимальная длина шутливой пометки.</summary>
    public const int MaxHumorLength = 150;

    /// <summary>Максимальная длина идентификатора чуда.</summary>
    public const int MaxIdLength = 48;

    /// <summary>Максимальная длина каталожного номера вида <c>SW-FLY-01</c>.</summary>
    public const int MaxCatalogIdLength = 12;

    /// <summary>Максимальный кулдаун, секунды (сутки).</summary>
    public const double MaxCooldownSeconds = 86400.0;

    /// <summary>Максимальный радиус срабатывания в единицах площадки.</summary>
    public const double MaxTriggerRadius = 100000.0;

    /// <summary>Максимальная выдержка у точки интереса, секунды.</summary>
    public const double MaxDwellSeconds = 60.0;

    /// <summary>Создаёт проверенное описание чуда.</summary>
    /// <param name="id">Стабильный ASCII-идентификатор (латиница в нижнем регистре, цифры, подчёркивание).</param>
    /// <param name="catalogId">Каталожный номер из дизайн-каталога, например <c>SW-FLY-01</c>.</param>
    /// <param name="realm">Пространство чуда.</param>
    /// <param name="rarity">Редкость.</param>
    /// <param name="trigger">Способ обнаружения.</param>
    /// <param name="oneShot">Срабатывает ли чудо один раз за мир.</param>
    /// <param name="cooldownSeconds">Кулдаун повторного срабатывания; для одноразового чуда должен быть нулём.</param>
    /// <param name="triggerRadius">Радиус срабатывания в единицах площадки; для наблюдения — ноль.</param>
    /// <param name="dwellSeconds">Выдержка в радиусе для срабатывания; только для <see cref="SmallWonderTriggerKind.Proximity"/>.</param>
    /// <param name="title">Короткий заголовок.</param>
    /// <param name="journalLine">Запись в журнал наблюдений.</param>
    /// <param name="behaviorLine">Пояснение, как чудо ведёт себя в мире.</param>
    /// <param name="humorLine">Тёплая шутливая пометка.</param>
    /// <param name="reward">Данные награды.</param>
    /// <exception cref="ArgumentException">Если строки пусты или содержат только пробелы.</exception>
    /// <exception cref="ArgumentNullException">Если <paramref name="reward"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если числовые поля вне границ или нарушена комбинация триггера и параметров.</exception>
    public SmallWonderDefinition(
        string id,
        string catalogId,
        SmallWonderRealm realm,
        SmallWonderRarity rarity,
        SmallWonderTriggerKind trigger,
        bool oneShot,
        double cooldownSeconds,
        double triggerRadius,
        double dwellSeconds,
        string title,
        string journalLine,
        string behaviorLine,
        string humorLine,
        SmallWonderReward reward)
    {
        RequireSlug(id);
        RequireCatalogId(catalogId);
        RequireEnum(realm, nameof(realm), "пространства");
        RequireEnum(rarity, nameof(rarity), "редкости");
        RequireEnum(trigger, nameof(trigger), "триггера");
        ArgumentNullException.ThrowIfNull(reward);

        if (!double.IsFinite(cooldownSeconds) || cooldownSeconds < 0.0 || cooldownSeconds > MaxCooldownSeconds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(cooldownSeconds),
                cooldownSeconds,
                string.Create(CultureInfo.InvariantCulture, $"Кулдаун должен быть в диапазоне 0–{MaxCooldownSeconds} с."));
        }

        if (oneShot && cooldownSeconds != 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(cooldownSeconds),
                cooldownSeconds,
                "Одноразовое чудо не может иметь кулдаун.");
        }

        if (!double.IsFinite(triggerRadius) || triggerRadius < 0.0 || triggerRadius > MaxTriggerRadius)
        {
            throw new ArgumentOutOfRangeException(
                nameof(triggerRadius),
                triggerRadius,
                string.Create(CultureInfo.InvariantCulture, $"Радиус должен быть в диапазоне 0–{MaxTriggerRadius}."));
        }

        if (!double.IsFinite(dwellSeconds) || dwellSeconds < 0.0 || dwellSeconds > MaxDwellSeconds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(dwellSeconds),
                dwellSeconds,
                string.Create(CultureInfo.InvariantCulture, $"Выдержка должна быть в диапазоне 0–{MaxDwellSeconds} с."));
        }

        if (trigger == SmallWonderTriggerKind.Observation)
        {
            if (triggerRadius != 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(triggerRadius), triggerRadius, "Наблюдение не использует радиус.");
            }

            if (dwellSeconds != 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(dwellSeconds), dwellSeconds, "Наблюдение не использует выдержку.");
            }
        }
        else
        {
            if (triggerRadius <= 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(triggerRadius), triggerRadius, "Точка интереса должна иметь положительный радиус.");
            }

            if (trigger == SmallWonderTriggerKind.Scan && dwellSeconds != 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(dwellSeconds), dwellSeconds, "Сканирование не использует выдержку.");
            }
        }

        Id = id;
        CatalogId = catalogId;
        Realm = realm;
        Rarity = rarity;
        Trigger = trigger;
        OneShot = oneShot;
        CooldownSeconds = cooldownSeconds;
        TriggerRadius = triggerRadius;
        DwellSeconds = dwellSeconds;
        Title = RequireText(title, MaxTitleLength, nameof(title));
        JournalLine = RequireText(journalLine, MaxTextLength, nameof(journalLine));
        BehaviorLine = RequireText(behaviorLine, MaxBehaviorLength, nameof(behaviorLine));
        HumorLine = RequireText(humorLine, MaxHumorLength, nameof(humorLine));
        Reward = reward;
    }

    /// <summary>Стабильный ASCII-идентификатор чуда (ключ журнала и JSON).</summary>
    public string Id { get; }

    /// <summary>Каталожный номер из дизайн-каталога (<c>SW-FLY-01</c>, <c>SW-HUB-04</c>, <c>SW-SURF-02</c>).</summary>
    public string CatalogId { get; }

    /// <summary>Пространство чуда.</summary>
    public SmallWonderRealm Realm { get; }

    /// <summary>Редкость чуда.</summary>
    public SmallWonderRarity Rarity { get; }

    /// <summary>Способ обнаружения.</summary>
    public SmallWonderTriggerKind Trigger { get; }

    /// <summary>Срабатывает ли чудо один раз за мир.</summary>
    public bool OneShot { get; }

    /// <summary>Кулдаун повторного срабатывания, секунды.</summary>
    public double CooldownSeconds { get; }

    /// <summary>Радиус срабатывания в единицах площадки (а.е. для космоса, метры для станции и поверхности).</summary>
    public double TriggerRadius { get; }

    /// <summary>Выдержка в радиусе для срабатывания, секунды.</summary>
    public double DwellSeconds { get; }

    /// <summary>Короткий заголовок.</summary>
    public string Title { get; }

    /// <summary>Запись в журнал наблюдений.</summary>
    public string JournalLine { get; }

    /// <summary>Пояснение, как чудо ведёт себя в мире.</summary>
    public string BehaviorLine { get; }

    /// <summary>Тёплая шутливая пометка.</summary>
    public string HumorLine { get; }

    /// <summary>Данные награды.</summary>
    public SmallWonderReward Reward { get; }

    /// <summary>Использует ли чудо позицию на площадке.</summary>
    public bool HasPosition => Trigger != SmallWonderTriggerKind.Observation;

    /// <summary>Считается ли награда редкой (чудо редкости <see cref="SmallWonderRarity.Rare"/> и выше).</summary>
    public bool HasRareReward => Rarity is SmallWonderRarity.Rare or SmallWonderRarity.Legendary;

    private static void RequireSlug(string id)
    {
        if (string.IsNullOrEmpty(id) || id.Length < 3 || id.Length > MaxIdLength)
        {
            throw new ArgumentException(
                string.Create(CultureInfo.InvariantCulture, $"Идентификатор чуда должен быть длиной 3–{MaxIdLength}."),
                nameof(id));
        }

        for (int i = 0; i < id.Length; i++)
        {
            char c = id[i];
            bool allowed = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_';
            if (!allowed)
            {
                throw new ArgumentException("Идентификатор чуда допускает только a–z, 0–9 и «_».", nameof(id));
            }
        }
    }

    private static void RequireCatalogId(string catalogId)
    {
        if (string.IsNullOrEmpty(catalogId) || catalogId.Length < 6 || catalogId.Length > MaxCatalogIdLength)
        {
            throw new ArgumentException("Каталожный номер должен начинаться с «SW-» и иметь длину 6–12.", nameof(catalogId));
        }

        if (!catalogId.StartsWith("SW-", StringComparison.Ordinal))
        {
            throw new ArgumentException("Каталожный номер должен начинаться с «SW-».", nameof(catalogId));
        }

        for (int i = 3; i < catalogId.Length; i++)
        {
            char c = catalogId[i];
            bool allowed = (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-';
            if (!allowed)
            {
                throw new ArgumentException("Каталожный номер допускает только A–Z, 0–9 и «-».", nameof(catalogId));
            }
        }
    }

    private static void RequireEnum<TEnum>(TEnum value, string parameterName, string label)
        where TEnum : struct, Enum
    {
        if (!Enum.IsDefined(typeof(TEnum), value))
        {
            throw new ArgumentOutOfRangeException(parameterName, value, $"Неизвестное значение {label}.");
        }
    }

    private static string RequireText(string text, int maxLength, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("Текст чуда не может быть пустым.", parameterName);
        }

        string trimmed = text.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                trimmed.Length,
                string.Create(CultureInfo.InvariantCulture, $"Текст чуда длиннее {maxLength} символов."));
        }

        return trimmed;
    }
}
