using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace DarkSpace.Core.Factions;

/// <summary>Активный (ожидающий выбора) экземпляр политического события.</summary>
/// <remarks>
/// Экземпляр неизменяем: содержит материализованные тексты и варианты выбора, вычисленные
/// детерминированно из каталога, сида и контекста события. При восстановлении сохранения
/// пересобирается из ядра события без хранения текстов в JSON.
/// </remarks>
public sealed class FactionEventInstance
{
    private readonly FactionEventChoiceDef[] _choices;

    /// <summary>Детерминированный идентификатор события (ненулевой).</summary>
    public ulong EventId { get; }

    /// <summary>Тип события.</summary>
    public FactionEventType Type { get; }

    /// <summary>Фракция-инициатор/цель события.</summary>
    public FactionId Faction { get; }

    /// <summary>Вторая (соперничающая) фракция для дельты отношений.</summary>
    public FactionId RivalFaction { get; }

    /// <summary>Система, к которой привязано событие.</summary>
    public FactionSystemKey System { get; }

    /// <summary>Игровая секунда создания события.</summary>
    public long CreatedSecond { get; }

    /// <summary>Последняя секунда, в которую ещё принимается выбор.</summary>
    public long ChoiceExpiresSecond { get; }

    /// <summary>Заголовок события для UI.</summary>
    public string Title { get; }

    /// <summary>Анонс/телеграф события для табло и радио.</summary>
    public string TelegraphText { get; }

    /// <summary>Индекс пассивного варианта при истечении окна выбора.</summary>
    public int DefaultChoiceIndex { get; }

    /// <summary>Варианты выбора (только чтение).</summary>
    public IReadOnlyList<FactionEventChoiceDef> Choices { get; }

    internal FactionEventInstance(
        ulong eventId,
        FactionEventType type,
        FactionId faction,
        FactionId rivalFaction,
        FactionSystemKey system,
        long createdSecond,
        long choiceExpiresSecond,
        string title,
        string telegraphText,
        int defaultChoiceIndex,
        FactionEventChoiceDef[] choices)
    {
        EventId = eventId;
        Type = type;
        Faction = faction;
        RivalFaction = rivalFaction;
        System = system;
        CreatedSecond = createdSecond;
        ChoiceExpiresSecond = choiceExpiresSecond;
        Title = title;
        TelegraphText = telegraphText;
        DefaultChoiceIndex = defaultChoiceIndex;
        _choices = (FactionEventChoiceDef[])choices.Clone();
        Choices = new ReadOnlyCollection<FactionEventChoiceDef>(_choices);
    }

    /// <summary>Проверяет, истекло ли окно выбора на указанной секунде.</summary>
    /// <param name="second">Проверяемая игровая секунда.</param>
    /// <returns><see langword="true"/>, если секунда больше <see cref="ChoiceExpiresSecond"/>.</returns>
    public bool IsExpired(long second) => second > ChoiceExpiresSecond;

    /// <summary>Возвращает компактное инвариантное представление для журналов и тестов.</summary>
    public string ToInvariantString()
        => string.Create(
            global::System.Globalization.CultureInfo.InvariantCulture,
            $"{EventId}|{Type}|{Faction}|{RivalFaction}|{System.GalaxyIndex}:{System.SystemIndex}|{CreatedSecond}|{ChoiceExpiresSecond}|{DefaultChoiceIndex}|{Choices.Count}|{Title}");
}
