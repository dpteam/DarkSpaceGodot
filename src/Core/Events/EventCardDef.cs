using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Events;

/// <summary>Вариант выбора в карте события.</summary>
/// <param name="Id">Стабильный идентификатор варианта внутри карты.</param>
/// <param name="Text">Текст кнопки/реплики выбора.</param>
/// <param name="Effects">Безопасные последствия-данные (включая уведомление с текстом).</param>
public sealed record EventChoiceDef(string Id, string Text, IReadOnlyList<EventEffect> Effects)
{
    /// <summary>Краткий текст последствия (из первого <see cref="EventEffectKind.Notice"/>).</summary>
    public string SummaryText
    {
        get
        {
            for (int i = 0; i < Effects.Count; i++)
            {
                if (Effects[i].Kind == EventEffectKind.Notice)
                {
                    return Effects[i].Text;
                }
            }

            return string.Empty;
        }
    }
}

/// <summary>
/// Неизменяемое описание карты события «Чернильницы».
/// </summary>
/// <remarks>
/// Карта содержит только данные и лор; исполнение последствий выполняет интегратор,
/// применяя <see cref="EventEffect"/> из <see cref="EventOutcome"/>.
/// </remarks>
public sealed class EventCardDef
{
    /// <summary>Минимальное число вариантов выбора в карте.</summary>
    public const int MinChoices = 2;

    /// <summary>Максимальное число вариантов выбора в карте.</summary>
    public const int MaxChoices = 3;

    /// <summary>Минимальная длительность окна реакции в секундах.</summary>
    public const int MinDurationSeconds = 5;

    /// <summary>Максимальная длительность окна реакции в секундах.</summary>
    public const int MaxDurationSeconds = 120;

    /// <summary>Создаёт описание карты с проверкой инвариантов каталога.</summary>
    /// <param name="id">Стабильный идентификатор (например, <c>S11.inspector</c>).</param>
    /// <param name="title">Название карты на русском.</param>
    /// <param name="category">Категория.</param>
    /// <param name="rarity">Редкость.</param>
    /// <param name="severity">Тяжесть.</param>
    /// <param name="locations">Допустимые локации.</param>
    /// <param name="weight">Базовый вес 1..100.</param>
    /// <param name="durationSeconds">Окно реакции в секундах (5..120).</param>
    /// <param name="cooldownSeconds">Кулдаун карты в секундах (0..3600).</param>
    /// <param name="requiresCargo">Требуется ли груз в контексте.</param>
    /// <param name="telegraphText">Текст телеги (1–2 строки).</param>
    /// <param name="choices">Варианты выбора (2–3).</param>
    /// <param name="timeoutChoiceIndex">Индекс пассивного варианта при таймауте.</param>
    public EventCardDef(
        string id,
        string title,
        EventCategory category,
        EventRarity rarity,
        EventSeverity severity,
        EventLocationMask locations,
        int weight,
        int durationSeconds,
        int cooldownSeconds,
        bool requiresCargo,
        string telegraphText,
        EventChoiceDef[] choices,
        int timeoutChoiceIndex)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("Идентификатор карты не может быть пустым.", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Название карты не может быть пустым.", nameof(title));
        }

        if (string.IsNullOrWhiteSpace(telegraphText))
        {
            throw new ArgumentException("Текст телеги не может быть пустым.", nameof(telegraphText));
        }

        if (locations == EventLocationMask.None)
        {
            throw new ArgumentException("Карта должна быть доступна хотя бы в одной локации.", nameof(locations));
        }

        if (weight is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(weight), weight, "Вес карты должен быть в диапазоне 1..100.");
        }

        if (durationSeconds is < MinDurationSeconds or > MaxDurationSeconds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(durationSeconds),
                durationSeconds,
                "Длительность окна должна быть в диапазоне 5..120 секунд.");
        }

        if (cooldownSeconds is < 0 or > 3600)
        {
            throw new ArgumentOutOfRangeException(
                nameof(cooldownSeconds),
                cooldownSeconds,
                "Кулдаун должен быть в диапазоне 0..3600 секунд.");
        }

        if (choices is null || choices.Length < MinChoices || choices.Length > MaxChoices)
        {
            throw new ArgumentException("У карты должно быть от 2 до 3 вариантов выбора.", nameof(choices));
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
            EventChoiceDef choice = choices[i];
            if (choice is null)
            {
                throw new ArgumentException("Вариант выбора не может быть null.", nameof(choices));
            }

            if (string.IsNullOrWhiteSpace(choice.Id) || string.IsNullOrWhiteSpace(choice.Text))
            {
                throw new ArgumentException("Идентификатор и текст варианта не могут быть пустыми.", nameof(choices));
            }

            if (!choiceIds.Add(choice.Id))
            {
                throw new ArgumentException($"Повторяющийся вариант выбора: {choice.Id}.", nameof(choices));
            }

            if (choice.Effects is null || choice.Effects.Count == 0)
            {
                throw new ArgumentException("Вариант выбора должен иметь последствия.", nameof(choices));
            }

            if (string.IsNullOrWhiteSpace(choice.SummaryText))
            {
                throw new ArgumentException("Вариант выбора должен содержать Notice-эффект с текстом.", nameof(choices));
            }
        }

        Id = id;
        Title = title;
        Category = category;
        Rarity = rarity;
        Severity = severity;
        Locations = locations;
        Weight = weight;
        DurationSeconds = durationSeconds;
        CooldownSeconds = cooldownSeconds;
        RequiresCargo = requiresCargo;
        TelegraphText = telegraphText;
        Choices = Array.AsReadOnly(choices);
        TimeoutChoiceIndex = timeoutChoiceIndex;
    }

    /// <summary>Стабильный идентификатор карты.</summary>
    public string Id { get; }

    /// <summary>Название карты.</summary>
    public string Title { get; }

    /// <summary>Категория.</summary>
    public EventCategory Category { get; }

    /// <summary>Редкость.</summary>
    public EventRarity Rarity { get; }

    /// <summary>Тяжесть.</summary>
    public EventSeverity Severity { get; }

    /// <summary>Допустимые локации.</summary>
    public EventLocationMask Locations { get; }

    /// <summary>Базовый вес карты.</summary>
    public int Weight { get; }

    /// <summary>Окно реакции в секундах.</summary>
    public int DurationSeconds { get; }

    /// <summary>Кулдаун карты в секундах от момента розыгрыша.</summary>
    public int CooldownSeconds { get; }

    /// <summary>Требуется ли наличие груза в контексте.</summary>
    public bool RequiresCargo { get; }

    /// <summary>Текст телеги (до последствий).</summary>
    public string TelegraphText { get; }

    /// <summary>Варианты выбора.</summary>
    public IReadOnlyList<EventChoiceDef> Choices { get; }

    /// <summary>Индекс пассивного варианта при истечении окна.</summary>
    public int TimeoutChoiceIndex { get; }
}
