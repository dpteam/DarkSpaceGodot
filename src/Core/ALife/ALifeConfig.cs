using System;

namespace DarkSpace.Core.ALife;

/// <summary>
/// Конфигурация детерминированного слоя A-Life (Phase 0).
/// </summary>
/// <remarks>
/// <para>
/// Значение <see cref="Enabled"/> по умолчанию равно <see langword="false"/>: слой A-Life не
/// подключается к <c>WorldSimulation</c>, снимку и golden-регрессии и при выключенном флаге
/// является полным no-op. Включайте его явно в тестах/отладочном harness через
/// <c>new ALifeConfig { Enabled = true }</c> или <see cref="Phase0Enabled"/>.
/// </para>
/// <para>
/// Все периоды и лимиты заданы в целых игровых секундах. Экономические «сутки»
/// <see cref="EconomyDaySeconds"/> = 300 с — темповая единица, не связанная с орбитальной физикой.
/// </para>
/// </remarks>
public sealed class ALifeConfig
{
    /// <summary>Флаг включения A-Life. По умолчанию <see langword="false"/> (legacy/NO-OP).</summary>
    public bool Enabled { get; init; }

    /// <summary>Версия контента (каталоги, шаблоны, профили). Входит в корневой сид.</summary>
    public int ContentVersion { get; init; } = 1;

    /// <summary>Версия правил/формул. Входит в корневой сид и в проверку совместимости сохранения.</summary>
    public int RulesetVersion { get; init; } = 1;

    /// <summary>Макро-шаг экономики и социальных скаляров клетки, игровые секунды.</summary>
    public long EconomyStepSeconds { get; init; } = 15;

    /// <summary>Длительность экономических «суток» (EconDay) в игровых секундах.</summary>
    public long EconomyDaySeconds { get; init; } = 300;

    /// <summary>Период шага новостей (зарезервирован для Phase 1–2), игровые секунды.</summary>
    public long NewsStepSeconds { get; init; } = 60;

    /// <summary>Период шага фракций (FactionStep), игровые секунды.</summary>
    public long FactionStepSeconds { get; init; } = 300;

    /// <summary>Максимальное число одновременно бодрствующих (активных) клеток.</summary>
    public int MaxWakeCells { get; init; } = 32;

    /// <summary>Максимальное число якорных (хранимых) клеток.</summary>
    public int MaxAnchoredCells { get; init; } = 64;

    /// <summary>Максимальное число клеток, догоняемых офлайн (резерв Phase 1).</summary>
    public int MaxCatchUpCells { get; init; } = 16;

    /// <summary>Максимальный сдвиг часов за один вызов Advance, игровые секунды (по умолчанию 3 суток).</summary>
    public long MaxAdvanceSecondsPerCall { get; init; } = 3L * 24 * 60 * 60;

    /// <summary>
    /// Детерминированный лимит клетко-шагов на один вызов Advance (операционный бюджет).
    /// При исчерпании оставшиеся шаги активных клеток выполняются следующим вызовом Advance без потери результата.
    /// </summary>
    public int MaxCellStepsPerAdvance { get; init; } = 300_000;

    /// <summary>Максимум шагов догона спящей клетки при её пробуждении за один вызов WakeSystem.</summary>
    public int MaxCellCatchUpStepsPerWake { get; init; } = 17_280;

    /// <summary>Максимальное число новостей в кольце (вытесняются самые старые).</summary>
    public int MaxNews { get; init; } = 64;

    /// <summary>Резерв лимита активных событий (Phase 2), в Phase 0 не используется.</summary>
    public int MaxActiveEvents { get; init; } = 64;

    /// <summary>Верхний предел запаса товара на станции.</summary>
    public int StockCap { get; init; } = 9999;

    /// <summary>Нижняя граница множителя цены в permille (800 = −20 %).</summary>
    public int MinPriceModifierPermille { get; init; } = 800;

    /// <summary>Верхняя граница множителя цены в permille (1200 = +20 %).</summary>
    public int MaxPriceModifierPermille { get; init; } = 1200;

    /// <summary>Постоянная времени возврата спроса к равновесию, игровые секунды.</summary>
    public int DemandMeanReversionSeconds { get; init; } = 300;

    /// <summary>Амплитуда детерминированного шума спроса за шаг, permille (0..N).</summary>
    public int DemandNoisePermille { get; init; } = 20;

    /// <summary>Минимальный спрос, permille.</summary>
    public int MinDemandPermille { get; init; } = 250;

    /// <summary>Максимальный спрос, permille.</summary>
    public int MaxDemandPermille { get; init; } = 3000;

    /// <summary>Максимальное давление сделки игрока на цену, permille.</summary>
    public int MaxTradeBiasPermille { get; init; } = 250;

    /// <summary>Делитель затухания давления сделки за один шаг экономики.</summary>
    public int TradeBiasDecayDivisor { get; init; } = 10;

    /// <summary>Сколько шагов экономики составляют один локальный EconDay для соц. обновления клетки.</summary>
    public int SocialStepEverySteps { get; init; } = 20;

    /// <summary>Порог отклонения (Stock ниже Target), при котором включается флаг дефицита, permille.</summary>
    public int ShortageEnterDeviationPermille { get; init; } = 400;

    /// <summary>Порог снятия флага дефицита (гистерезис), permille.</summary>
    public int ShortageExitDeviationPermille { get; init; } = 300;

    /// <summary>Нижняя граница населения клетки, условные единицы.</summary>
    public int MinPopulation { get; init; } = 1000;

    /// <summary>Верхняя граница населения клетки, условные единицы.</summary>
    public int MaxPopulation { get; init; } = 100_000_000;

    /// <summary>
    /// Опциональный слой звёздных войн Phase 3a. По умолчанию <see langword="null"/>:
    /// войны выключены, поведение и ALife-golden-digest не меняются.
    /// </summary>
    public ALifeWarsConfig? Wars { get; init; }

    /// <summary>Legacy-конфигурация: A-Life выключен (no-op).</summary>
    public static ALifeConfig Legacy { get; } = new();

    /// <summary>Готовая включённая конфигурация Phase 0 для тестов и отладочного harness.</summary>
    public static ALifeConfig Phase0Enabled { get; } = new() { Enabled = true };

    /// <summary>Готовая конфигурация Phase 3a: A-Life и звёздные войны включены.</summary>
    public static ALifeConfig Phase3WarsEnabled { get; } = new()
    {
        Enabled = true,
        Wars = ALifeWarsConfig.Phase3Enabled,
    };

    /// <summary>Проверяет корректность значений конфигурации.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если какой-либо период, лимит или граница некорректны.</exception>
    public void Validate()
    {
        if (ContentVersion < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(ContentVersion), ContentVersion, "Версия контента не может быть отрицательной.");
        }

        if (RulesetVersion < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(RulesetVersion), RulesetVersion, "Версия правил не может быть отрицательной.");
        }

        RequirePositive(EconomyStepSeconds, nameof(EconomyStepSeconds));
        RequirePositive(EconomyDaySeconds, nameof(EconomyDaySeconds));
        RequirePositive(NewsStepSeconds, nameof(NewsStepSeconds));
        RequirePositive(FactionStepSeconds, nameof(FactionStepSeconds));
        RequirePositive(MaxAdvanceSecondsPerCall, nameof(MaxAdvanceSecondsPerCall));
        RequirePositive(MaxWakeCells, nameof(MaxWakeCells));
        RequirePositive(MaxAnchoredCells, nameof(MaxAnchoredCells));
        RequirePositive(MaxCatchUpCells, nameof(MaxCatchUpCells));
        RequirePositive(MaxCellStepsPerAdvance, nameof(MaxCellStepsPerAdvance));
        RequirePositive(MaxCellCatchUpStepsPerWake, nameof(MaxCellCatchUpStepsPerWake));
        RequirePositive(MaxNews, nameof(MaxNews));
        RequirePositive(MaxActiveEvents, nameof(MaxActiveEvents));
        RequirePositive(StockCap, nameof(StockCap));
        RequirePositive(DemandMeanReversionSeconds, nameof(DemandMeanReversionSeconds));
        RequirePositive(SocialStepEverySteps, nameof(SocialStepEverySteps));

        if (DemandNoisePermille < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(DemandNoisePermille), DemandNoisePermille, "Шум спроса не может быть отрицательным.");
        }

        if (MinPriceModifierPermille < 1 || MaxPriceModifierPermille < MinPriceModifierPermille)
        {
            throw new ArgumentOutOfRangeException(nameof(MinPriceModifierPermille), "Некорректный диапазон множителя цены.");
        }

        if (MinDemandPermille < 1 || MaxDemandPermille < MinDemandPermille)
        {
            throw new ArgumentOutOfRangeException(nameof(MinDemandPermille), "Некорректный диапазон спроса.");
        }

        if (MaxTradeBiasPermille < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxTradeBiasPermille), MaxTradeBiasPermille, "Давление сделки не может быть отрицательным.");
        }

        if (TradeBiasDecayDivisor < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(TradeBiasDecayDivisor), TradeBiasDecayDivisor, "Делитель затухания должен быть положительным.");
        }

        if (ShortageExitDeviationPermille < 0 || ShortageEnterDeviationPermille < ShortageExitDeviationPermille)
        {
            throw new ArgumentOutOfRangeException(nameof(ShortageEnterDeviationPermille), "Некорректные пороги дефицита.");
        }

        if (MinPopulation < 1 || MaxPopulation < MinPopulation)
        {
            throw new ArgumentOutOfRangeException(nameof(MinPopulation), "Некорректный диапазон населения.");
        }

        Wars?.Validate();
    }

    private static void RequirePositive(long value, string name)
    {
        if (value <= 0)
        {
            throw new ArgumentOutOfRangeException(name, value, "Значение должно быть положительным.");
        }
    }
}
