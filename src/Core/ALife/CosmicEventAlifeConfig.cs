using System;
using DarkSpace.Core.CosmicEvents;

namespace DarkSpace.Core.ALife;

/// <summary>
/// Настройки производного A-Life слоя космических событий: какие редкие события объявлять,
/// как раскладывать их в новости и сколько работы разрешено за один шаг.
/// </summary>
/// <remarks>
/// <para>
/// Конфигурация — правило мира, а не состояние: она не входит в снимок и не участвует в
/// golden-регрессии. При восстановлении из сохранения должны совпадать контент/
/// правила <see cref="CosmicEventPlanConfig"/>; настройки слоя задаются хостом.
/// </para>
/// <para>
/// Слой только читает расписание и пишет в отдельную <see cref="NewsQueue"/> и собственную
/// ленту объявлений. Он не меняет цены, население, орбиты и снимок мира.
/// </para>
/// </remarks>
public sealed record CosmicEventAlifeConfig
{
    /// <summary>Локализованное « рядом» расстояние (световые годы), при котором новость считается местной.</summary>
    public const double LocalDistanceLy = 1.0;

    /// <summary>Длительность жизни космической новости по умолчанию, игровые секунды (7 суток).</summary>
    public const long DefaultNewsLifetimeSeconds = 7L * 86_400L;

    /// <summary>Включён ли слой; при <see langword="false"/> все шаги — no-op.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>Минимальная редкость объявляемого события.</summary>
    public CosmicEventRarity MinRarity { get; init; } = CosmicEventRarity.Common;

    /// <summary>Максимум объявлений в кольцевой ленте слоя (1..4096).</summary>
    public int MaxAnnouncements { get; init; } = 256;

    /// <summary>Максимальный сдвиг часов за один вызов <c>Step</c>, игровые секунды (1..31 536 000).</summary>
    public long MaxAdvanceSecondsPerCall { get; init; } = 86_400L;

    /// <summary>Сколько световых лет приходится на один «хоп» региональной новости (≥ 0.001).</summary>
    public double RegionalHopLy { get; init; } = 500.0;

    /// <summary>Максимальное число «хопов» при расчёте задержки (1..10 000).</summary>
    public int MaxHopDistance { get; init; } = 64;

    /// <summary>Публиковать ли новость в систему-источник (местные станции видят событие сами).</summary>
    public bool PublishToSourceSystem { get; init; } = true;

    /// <summary>Публиковать ли новость в систему наблюдателя (игрока).</summary>
    public bool PublishToObserverSystem { get; init; } = true;

    /// <summary>Индекс станции-получателя по умолчанию (≥ 0).</summary>
    public int StationIndex { get; init; } = 0;

    /// <summary>Максимальная длина текста новости, символы (32..480).</summary>
    public int MaxNewsTextLength { get; init; } = 240;

    /// <summary>Срок жизни новости после её возникновения, игровые секунды (≥ 60).</summary>
    public long NewsLifetimeSeconds { get; init; } = DefaultNewsLifetimeSeconds;

    /// <summary>Настройки по умолчанию: все редкости, лента 256, сутки за шаг, 7 суток жизни новости.</summary>
    public static CosmicEventAlifeConfig Default { get; } = new();

    /// <summary>Проверяет диапазоны настроек.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если поле вне допустимого диапазона.</exception>
    public void Validate()
    {
        if (!Enum.IsDefined(typeof(CosmicEventRarity), MinRarity))
        {
            throw new ArgumentOutOfRangeException(nameof(MinRarity), MinRarity, "Неизвестная редкость.");
        }

        if (MaxAnnouncements is < 1 or > 4_096)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxAnnouncements), MaxAnnouncements, "Лента должна быть 1..4096 записей.");
        }

        if (MaxAdvanceSecondsPerCall is < 1L or > 31_536_000L)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MaxAdvanceSecondsPerCall),
                MaxAdvanceSecondsPerCall,
                "Сдвиг за шаг должен быть 1..31 536 000 с.");
        }

        if (!double.IsFinite(RegionalHopLy) || RegionalHopLy is < 0.001 or > 1_000_000_000.0)
        {
            throw new ArgumentOutOfRangeException(nameof(RegionalHopLy), RegionalHopLy, "Размер хопа вне диапазона.");
        }

        if (MaxHopDistance is < 1 or > 10_000)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxHopDistance), MaxHopDistance, "Максимум хопов должен быть 1..10 000.");
        }

        if (StationIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(StationIndex), StationIndex, "Индекс станции должен быть ≥ 0.");
        }

        if (MaxNewsTextLength is < 32 or > 480)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxNewsTextLength), MaxNewsTextLength, "Длина текста должна быть 32..480.");
        }

        if (NewsLifetimeSeconds < 60L)
        {
            throw new ArgumentOutOfRangeException(nameof(NewsLifetimeSeconds), NewsLifetimeSeconds, "Срок жизни новости должен быть ≥ 60 с.");
        }
    }
}