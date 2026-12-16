using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Encounters;

/// <summary>Шаблон исхода варианта выбора: взвешенный набор безопасных последствий-данных.</summary>
public sealed class EncounterOutcomeDef
{
    /// <summary>Минимальный вес исхода.</summary>
    public const int MinWeight = 1;

    /// <summary>Максимальный вес исхода.</summary>
    public const int MaxWeight = 100;

    /// <summary>Создаёт шаблон исхода с проверкой инвариантов каталога.</summary>
    /// <param name="id">Стабильный идентификатор исхода внутри варианта.</param>
    /// <param name="weight">Вес исхода 1..100.</param>
    /// <param name="effects">Последствия-данные (должны содержать Notice с непустым текстом).</param>
    /// <exception cref="ArgumentException">Если id пуст, эффекты пусты или нет Notice.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если вес вне 1..100.</exception>
    public EncounterOutcomeDef(string id, int weight, IReadOnlyList<EncounterEffect> effects)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("Идентификатор исхода не может быть пустым.", nameof(id));
        }

        if (weight is < MinWeight or > MaxWeight)
        {
            throw new ArgumentOutOfRangeException(
                nameof(weight),
                weight,
                $"Вес исхода должен быть в диапазоне {MinWeight}..{MaxWeight}.");
        }

        if (effects is null || effects.Count == 0)
        {
            throw new ArgumentException("Исход должен иметь последствия.", nameof(effects));
        }

        for (int i = 0; i < effects.Count; i++)
        {
            if (effects[i] is null)
            {
                throw new ArgumentException("Последствие исхода не может быть null.", nameof(effects));
            }
        }

        Id = id;
        Weight = weight;
        Effects = effects;
        if (SummaryText.Length == 0)
        {
            throw new ArgumentException("Исход должен содержать Notice-эффект с текстом.", nameof(effects));
        }
    }

    /// <summary>Стабильный идентификатор исхода внутри варианта.</summary>
    public string Id { get; }

    /// <summary>Вес исхода при детерминированном взвешенном выборе.</summary>
    public int Weight { get; }

    /// <summary>Последствия-данные исхода.</summary>
    public IReadOnlyList<EncounterEffect> Effects { get; }

    /// <summary>Краткий текст последствия (из первого <see cref="EncounterEffectKind.Notice"/>).</summary>
    public string SummaryText => FirstText(EncounterEffectKind.Notice);

    /// <summary>Текст шутки (из первого <see cref="EncounterEffectKind.Joke"/>) или пустая строка.</summary>
    public string JokeText => FirstText(EncounterEffectKind.Joke);

    /// <summary>Код открытия (из первого <see cref="EncounterEffectKind.Discovery"/>) или пустая строка.</summary>
    public string DiscoveryCode => FirstText(EncounterEffectKind.Discovery);

    private string FirstText(EncounterEffectKind kind)
    {
        for (int i = 0; i < Effects.Count; i++)
        {
            if (Effects[i].Kind == kind)
            {
                return Effects[i].Text;
            }
        }

        return string.Empty;
    }
}

/// <summary>Описание варианта выбора в типе встречи.</summary>
public sealed class EncounterChoiceDef
{
    /// <summary>Минимальное число исходов у варианта выбора.</summary>
    public const int MinOutcomes = 1;

    /// <summary>Максимальное число исходов у варианта выбора.</summary>
    public const int MaxOutcomes = 3;

    /// <summary>Создаёт вариант выбора с проверкой инвариантов каталога.</summary>
    /// <param name="id">Стабильный идентификатор варианта внутри типа.</param>
    /// <param name="kind">Тип действия.</param>
    /// <param name="text">Текст варианта для отображения.</param>
    /// <param name="riskBasisPoints">Оценка риска 0..10000 базисных пунктов.</param>
    /// <param name="outcomes">Взвешенные шаблоны исходов (1–3, уникальные id).</param>
    /// <exception cref="ArgumentException">Если id/текст пусты, исходы некорректны или есть дубликаты.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если риск вне 0..10000.</exception>
    public EncounterChoiceDef(
        string id,
        EncounterChoiceKind kind,
        string text,
        int riskBasisPoints,
        EncounterOutcomeDef[] outcomes)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("Идентификатор выбора не может быть пустым.", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("Текст выбора не может быть пустым.", nameof(text));
        }

        if (!Enum.IsDefined(typeof(EncounterChoiceKind), kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный тип выбора.");
        }

        if (riskBasisPoints is < 0 or > 10000)
        {
            throw new ArgumentOutOfRangeException(
                nameof(riskBasisPoints),
                riskBasisPoints,
                "Риск должен быть в диапазоне 0..10000 базисных пунктов.");
        }

        if (outcomes is null || outcomes.Length < MinOutcomes || outcomes.Length > MaxOutcomes)
        {
            throw new ArgumentException(
                $"У варианта выбора должно быть от {MinOutcomes} до {MaxOutcomes} исходов.",
                nameof(outcomes));
        }

        var outcomeIds = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < outcomes.Length; i++)
        {
            EncounterOutcomeDef? outcome = outcomes[i];
            if (outcome is null)
            {
                throw new ArgumentException("Исход не может быть null.", nameof(outcomes));
            }

            if (!outcomeIds.Add(outcome.Id))
            {
                throw new ArgumentException($"Повторяющийся исход выбора: {outcome.Id}.", nameof(outcomes));
            }
        }

        Id = id;
        Kind = kind;
        Text = text;
        RiskBasisPoints = riskBasisPoints;
        Outcomes = Array.AsReadOnly(outcomes);
    }

    /// <summary>Стабильный идентификатор варианта внутри типа встречи.</summary>
    public string Id { get; }

    /// <summary>Тип действия.</summary>
    public EncounterChoiceKind Kind { get; }

    /// <summary>Текст варианта для отображения.</summary>
    public string Text { get; }

    /// <summary>Оценка риска неблагоприятного исхода, базисные пункты 0..10000.</summary>
    public int RiskBasisPoints { get; }

    /// <summary>Шаблоны исходов варианта.</summary>
    public IReadOnlyList<EncounterOutcomeDef> Outcomes { get; }
}

/// <summary>
/// Неизменяемое описание типа встречи/сигнала из каталога.
/// </summary>
/// <remarks>
/// Содержит только данные и лор: редкость, привязку, окно жизни, радиусы сигнала и
/// взаимодействия, сигнатуру и варианты выбора. Исполнение последствий выполняет интегратор
/// по <see cref="EncounterOutcome"/>.
/// </remarks>
public sealed class EncounterDefinition
{
    /// <summary>Минимальное число вариантов выбора.</summary>
    public const int MinChoices = 2;

    /// <summary>Максимальное число вариантов выбора.</summary>
    public const int MaxChoices = 4;

    /// <summary>Минимальное время жизни встречи в секундах.</summary>
    public const int MinLifetimeSeconds = 30;

    /// <summary>Максимальное время жизни встречи в секундах.</summary>
    public const int MaxLifetimeSeconds = 1800;

    /// <summary>Максимальный кулдаун типа в секундах.</summary>
    public const int MaxCooldownSeconds = 3600;

    /// <summary>Создаёт описание типа встречи с проверкой инвариантов каталога.</summary>
    /// <param name="id">Стабильный идентификатор типа.</param>
    /// <param name="title">Название на русском.</param>
    /// <param name="kind">Тип встречи.</param>
    /// <param name="rarity">Редкость.</param>
    /// <param name="faction">Связанная фракция.</param>
    /// <param name="anchor">Привязка в системе.</param>
    /// <param name="weight">Базовый вес 1..100.</param>
    /// <param name="cooldownSeconds">Кулдаун типа после разрешения, секунды (0..3600).</param>
    /// <param name="lifetimeSeconds">Время жизни до таймаута, секунды (30..1800).</param>
    /// <param name="minRadiusAu">Минимальный характерный радиус объекта/зоны, AU.</param>
    /// <param name="maxRadiusAu">Максимальный характерный радиус объекта/зоны, AU.</param>
    /// <param name="signalRadiusAu">Радиус обнаружения сигнала, AU.</param>
    /// <param name="interactionRadiusAu">Радиус сближения/взаимодействия, AU.</param>
    /// <param name="signature">Базовая сила сигнатуры 0..100.</param>
    /// <param name="telegraphText">Текст завязки/телеграфа.</param>
    /// <param name="description">Короткое лорное описание.</param>
    /// <param name="choices">Варианты выбора (2–4).</param>
    /// <param name="timeoutChoiceIndex">Индекс пассивного варианта при истечении времени жизни.</param>
    /// <exception cref="ArgumentException">Если тексты/идентификаторы/геометрия/выборы некорректны.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если числовые параметры вне допустимых диапазонов.</exception>
    public EncounterDefinition(
        string id,
        string title,
        EncounterKind kind,
        EncounterRarity rarity,
        EncounterFaction faction,
        EncounterAnchor anchor,
        int weight,
        int cooldownSeconds,
        int lifetimeSeconds,
        double minRadiusAu,
        double maxRadiusAu,
        double signalRadiusAu,
        double interactionRadiusAu,
        int signature,
        string telegraphText,
        string description,
        EncounterChoiceDef[] choices,
        int timeoutChoiceIndex)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("Идентификатор типа не может быть пустым.", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Название типа не может быть пустым.", nameof(title));
        }

        if (!Enum.IsDefined(typeof(EncounterKind), kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный тип встречи.");
        }

        if (!Enum.IsDefined(typeof(EncounterRarity), rarity))
        {
            throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "Неизвестная редкость встречи.");
        }

        if (!Enum.IsDefined(typeof(EncounterFaction), faction))
        {
            throw new ArgumentOutOfRangeException(nameof(faction), faction, "Неизвестная фракция встречи.");
        }

        if (!Enum.IsDefined(typeof(EncounterAnchor), anchor))
        {
            throw new ArgumentOutOfRangeException(nameof(anchor), anchor, "Неизвестная привязка встречи.");
        }

        if (weight is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(weight), weight, "Вес типа должен быть в диапазоне 1..100.");
        }

        if (cooldownSeconds is < 0 or > MaxCooldownSeconds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(cooldownSeconds),
                cooldownSeconds,
                $"Кулдаун должен быть в диапазоне 0..{MaxCooldownSeconds} секунд.");
        }

        if (lifetimeSeconds is < MinLifetimeSeconds or > MaxLifetimeSeconds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(lifetimeSeconds),
                lifetimeSeconds,
                $"Время жизни должно быть в диапазоне {MinLifetimeSeconds}..{MaxLifetimeSeconds} секунд.");
        }

        if (!double.IsFinite(minRadiusAu) || minRadiusAu <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(minRadiusAu), minRadiusAu, "Радиус должен быть положительным.");
        }

        if (!double.IsFinite(maxRadiusAu) || maxRadiusAu < minRadiusAu)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxRadiusAu),
                maxRadiusAu,
                "Максимальный радиус должен быть не меньше минимального.");
        }

        if (!double.IsFinite(interactionRadiusAu) || interactionRadiusAu <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(interactionRadiusAu),
                interactionRadiusAu,
                "Радиус взаимодействия должен быть положительным.");
        }

        if (!double.IsFinite(signalRadiusAu) || signalRadiusAu <= interactionRadiusAu)
        {
            throw new ArgumentOutOfRangeException(
                nameof(signalRadiusAu),
                signalRadiusAu,
                "Радиус сигнала должен быть больше радиуса взаимодействия.");
        }

        if (signature is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(signature), signature, "Сигнатура должна быть в 0..100.");
        }

        if (string.IsNullOrWhiteSpace(telegraphText))
        {
            throw new ArgumentException("Текст телеграфа не может быть пустым.", nameof(telegraphText));
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            throw new ArgumentException("Описание не может быть пустым.", nameof(description));
        }

        if (choices is null || choices.Length < MinChoices || choices.Length > MaxChoices)
        {
            throw new ArgumentException(
                $"У типа встречи должно быть от {MinChoices} до {MaxChoices} вариантов выбора.",
                nameof(choices));
        }

        if (timeoutChoiceIndex < 0 || timeoutChoiceIndex >= choices.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(timeoutChoiceIndex),
                timeoutChoiceIndex,
                "Индекс пассивного выбора вне диапазона вариантов.");
        }

        var choiceIds = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < choices.Length; i++)
        {
            EncounterChoiceDef? choice = choices[i];
            if (choice is null)
            {
                throw new ArgumentException("Вариант выбора не может быть null.", nameof(choices));
            }

            if (!choiceIds.Add(choice.Id))
            {
                throw new ArgumentException($"Повторяющийся вариант выбора: {choice.Id}.", nameof(choices));
            }
        }

        Id = id;
        Title = title;
        Kind = kind;
        Rarity = rarity;
        Faction = faction;
        Anchor = anchor;
        Weight = weight;
        CooldownSeconds = cooldownSeconds;
        LifetimeSeconds = lifetimeSeconds;
        MinRadiusAu = minRadiusAu;
        MaxRadiusAu = maxRadiusAu;
        SignalRadiusAu = signalRadiusAu;
        InteractionRadiusAu = interactionRadiusAu;
        Signature = signature;
        TelegraphText = telegraphText;
        Description = description;
        Choices = Array.AsReadOnly(choices);
        TimeoutChoiceIndex = timeoutChoiceIndex;
    }

    /// <summary>Стабильный идентификатор типа.</summary>
    public string Id { get; }

    /// <summary>Название типа на русском.</summary>
    public string Title { get; }

    /// <summary>Тип встречи.</summary>
    public EncounterKind Kind { get; }

    /// <summary>Редкость.</summary>
    public EncounterRarity Rarity { get; }

    /// <summary>Связанная фракция.</summary>
    public EncounterFaction Faction { get; }

    /// <summary>Привязка в координатах системы.</summary>
    public EncounterAnchor Anchor { get; }

    /// <summary>Базовый вес типа.</summary>
    public int Weight { get; }

    /// <summary>Кулдаун типа после разрешения, секунды.</summary>
    public int CooldownSeconds { get; }

    /// <summary>Время жизни встречи до таймаута, секунды.</summary>
    public int LifetimeSeconds { get; }

    /// <summary>Минимальный характерный радиус, AU.</summary>
    public double MinRadiusAu { get; }

    /// <summary>Максимальный характерный радиус, AU.</summary>
    public double MaxRadiusAu { get; }

    /// <summary>Радиус обнаружения сигнала, AU.</summary>
    public double SignalRadiusAu { get; }

    /// <summary>Радиус взаимодействия (сближения), AU.</summary>
    public double InteractionRadiusAu { get; }

    /// <summary>Базовая сила сигнатуры 0..100.</summary>
    public int Signature { get; }

    /// <summary>Текст завязки/телеграфа.</summary>
    public string TelegraphText { get; }

    /// <summary>Короткое лорное описание.</summary>
    public string Description { get; }

    /// <summary>Варианты выбора.</summary>
    public IReadOnlyList<EncounterChoiceDef> Choices { get; }

    /// <summary>Индекс пассивного варианта при истечении времени жизни.</summary>
    public int TimeoutChoiceIndex { get; }
}
