using System;

namespace DarkSpace.Core.ALife;

/// <summary>
/// Конфигурация ядра A-Life Phase 2a: трафик-леджер, очередь новостей с задержкой и директор дефицитов.
/// </summary>
/// <remarks>
/// <para>
/// Все периоды и задержки заданы в целых игровых секундах, объёмы — в целых единицах товара/кораблях,
/// риск и срочность — в permille (1000 = 100 %). Значения по умолчанию подобраны так, чтобы
/// типовой сценарий 900 секунд (смена) укладывался в бюджеты без исчерпания.
/// </para>
/// <para>
/// Класс не заменяет <see cref="ALifeConfig"/>: Phase 2a использует собственный экземпляр
/// <see cref="Default"/>, а <see cref="ALifeConfig"/> остаётся неизменным.
/// </para>
/// </remarks>
public sealed class WorldDirectorConfig
{
    /// <summary>Конфигурация Phase 2a по умолчанию.</summary>
    public static WorldDirectorConfig Default { get; } = new();

    /// <summary>Шаг трафика/экономики клетки, игровые секунды.</summary>
    public long TrafficStepSeconds { get; init; } = 15;

    /// <summary>Шаг директора (сигналы дефицита и новости), игровые секунды.</summary>
    public long DirectorStepSeconds { get; init; } = 60;

    /// <summary>Максимум одновременно бодрствующих (активных) систем трафика.</summary>
    public int MaxActiveSystems { get; init; } = 32;

    /// <summary>Максимум хранимых систем трафика (якорных клеток леджера).</summary>
    public int MaxSystems { get; init; } = 64;

    /// <summary>Максимум маршрутов/потоков трафика.</summary>
    public int MaxRoutes { get; init; } = 256;

    /// <summary>Максимум одновременно находящихся в пути отправлений.</summary>
    public int MaxPendingShipments { get; init; } = 512;

    /// <summary>Верхняя граница запаса товара в узле леджера, единицы.</summary>
    public int StockCap { get; init; } = 9999;

    /// <summary>Сколько единиц груза соответствуют одному абстрактному кораблю.</summary>
    public int UnitsPerShip { get; init; } = 10;

    /// <summary>Бюджет шагов систем за один вызов продвижения трафика.</summary>
    public int MaxLedgerSystemStepsPerAdvance { get; init; } = 4096;

    /// <summary>Бюджет доставок отправлений за один вызов продвижения трафика.</summary>
    public int MaxLedgerShipmentStepsPerAdvance { get; init; } = 4096;

    /// <summary>Бюджет доставок новостей за один вызов продвижения очереди/директора.</summary>
    public int MaxNewsDeliveriesPerAdvance { get; init; } = 1024;

    /// <summary>Бюджет шагов директора за один вызов продвижения.</summary>
    public int MaxDirectorStepsPerAdvance { get; init; } = 1024;

    /// <summary>Максимальный сдвиг часов директора за один вызов, игровые секунды (по умолчанию 3 суток).</summary>
    public long MaxAdvanceSecondsPerCall { get; init; } = 3L * 24 * 60 * 60;

    /// <summary>Лимит ожидающих доставки новостей (дедуп/переполнение).</summary>
    public int MaxPendingNewsDeliveries { get; init; } = 128;

    /// <summary>Лимит доставленных новостей в кольце.</summary>
    public int MaxDeliveredNews { get; init; } = 64;

    /// <summary>Максимум активных сигналов дефицита.</summary>
    public int MaxDeficitSignals { get; init; } = 64;

    /// <summary>Задержка региональной новости на один «хоп» расстояния, игровые секунды.</summary>
    public int NewsDelayPerHopSeconds { get; init; } = 120;

    /// <summary>Базовая задержка галактической новости, игровые секунды.</summary>
    public int NewsGalacticBaseDelaySeconds { get; init; } = 600;

    /// <summary>Время жизни новости по умолчанию, игровые секунды.</summary>
    public long NewsDefaultLifetimeSeconds { get; init; } = 600;

    /// <summary>Сколько других наблюдаемых систем максимум получают региональную копию новости.</summary>
    public int MaxNewsRecipientsPerEvent { get; init; } = 4;

    /// <summary>Минимальный разрыв запаса (Target − Stock) для сигнала дефицита, единицы.</summary>
    public int SignalMinGapUnits { get; init; } = 4;

    /// <summary>Минимальное отклонение запаса от цели для сигнала дефицита, permille.</summary>
    public int SignalMinDeviationPermille { get; init; } = 200;

    /// <summary>Максимальный запрашиваемый объём поставки в сигнале дефицита, единицы.</summary>
    public int SignalMaxVolumeUnits { get; init; } = 40;

    /// <summary>Максимальный возраст сигнала без обновления, игровые секунды.</summary>
    public long SignalMaxAgeSeconds { get; init; } = 900;

    /// <summary>Проверяет корректность значений конфигурации.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если период, лимит или граница некорректны.</exception>
    public void Validate()
    {
        RequirePositive(TrafficStepSeconds, nameof(TrafficStepSeconds));
        RequirePositive(DirectorStepSeconds, nameof(DirectorStepSeconds));
        RequirePositive(MaxActiveSystems, nameof(MaxActiveSystems));
        RequirePositive(MaxSystems, nameof(MaxSystems));
        RequirePositive(MaxRoutes, nameof(MaxRoutes));
        RequirePositive(MaxPendingShipments, nameof(MaxPendingShipments));
        RequirePositive(StockCap, nameof(StockCap));
        RequirePositive(UnitsPerShip, nameof(UnitsPerShip));
        RequirePositive(MaxLedgerSystemStepsPerAdvance, nameof(MaxLedgerSystemStepsPerAdvance));
        RequirePositive(MaxLedgerShipmentStepsPerAdvance, nameof(MaxLedgerShipmentStepsPerAdvance));
        RequirePositive(MaxNewsDeliveriesPerAdvance, nameof(MaxNewsDeliveriesPerAdvance));
        RequirePositive(MaxDirectorStepsPerAdvance, nameof(MaxDirectorStepsPerAdvance));
        RequirePositive(MaxAdvanceSecondsPerCall, nameof(MaxAdvanceSecondsPerCall));
        RequirePositive(MaxPendingNewsDeliveries, nameof(MaxPendingNewsDeliveries));
        RequirePositive(MaxDeliveredNews, nameof(MaxDeliveredNews));
        RequirePositive(MaxDeficitSignals, nameof(MaxDeficitSignals));
        RequirePositive(NewsDefaultLifetimeSeconds, nameof(NewsDefaultLifetimeSeconds));
        RequirePositive(MaxNewsRecipientsPerEvent, nameof(MaxNewsRecipientsPerEvent));
        RequirePositive(SignalMinGapUnits, nameof(SignalMinGapUnits));
        RequirePositive(SignalMaxVolumeUnits, nameof(SignalMaxVolumeUnits));
        RequirePositive(SignalMaxAgeSeconds, nameof(SignalMaxAgeSeconds));

        if (MaxActiveSystems > MaxSystems)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxActiveSystems), "Активных систем не может быть больше хранимых.");
        }

        if (NewsDelayPerHopSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(NewsDelayPerHopSeconds), NewsDelayPerHopSeconds, "Задержка на хоп не может быть отрицательной.");
        }

        if (NewsGalacticBaseDelaySeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(NewsGalacticBaseDelaySeconds), NewsGalacticBaseDelaySeconds, "Базовая галактическая задержка не может быть отрицательной.");
        }

        if (SignalMinDeviationPermille < 0 || SignalMinDeviationPermille > EconomyModel.MaxDeviationPermille)
        {
            throw new ArgumentOutOfRangeException(nameof(SignalMinDeviationPermille), SignalMinDeviationPermille, "Порог отклонения дефицита вне диапазона 0..1000.");
        }

        if (SignalMaxVolumeUnits < SignalMinGapUnits)
        {
            throw new ArgumentOutOfRangeException(nameof(SignalMaxVolumeUnits), "Максимальный объём сигнала не может быть меньше минимального разрыва.");
        }
    }

    private static void RequirePositive(long value, string name)
    {
        if (value <= 0)
        {
            throw new ArgumentOutOfRangeException(name, value, "Значение должно быть положительным.");
        }
    }
}
