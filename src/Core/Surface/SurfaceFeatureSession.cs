using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Surface;

/// <summary>Результат взаимодействия с крупным объектом на участке.</summary>
/// <param name="FirstVisit">Объект осмотрен/посещён впервые на этой посадке.</param>
/// <param name="InspectedNow">Объект только что осмотрен (руина) или посещён (поселение).</param>
/// <param name="LootedNow">Лут руины изъят именно на этом взаимодействии.</param>
/// <param name="ReputationDelta">Изменение локальной репутации у поселения (0 у руин).</param>
/// <param name="Message">Текст для тоста/журнала.</param>
/// <param name="JournalEntry">Короткая запись в журнал находок или пустая строка.</param>
public readonly record struct SurfaceFeatureInteraction(
    bool FirstVisit,
    bool InspectedNow,
    bool LootedNow,
    int ReputationDelta,
    string Message,
    string JournalEntry);

/// <summary>
/// Локальное состояние осмотра руин и контактов с поселениями: статусы, журнал находок и
/// репутация у местных. Не входит в снимок мира, digest, сеть или golden — это presentation-
/// состояние вылазки; сбрасывается при новой посадке/новой смене.
/// </summary>
/// <remarks>
/// <para>
/// Взаимодействие детерминировано и не использует ГПСЧ: реплики и подсказка репутации уже
/// заготовлены в <see cref="PlanetsExtra.SettlementInstance"/> при генерации участка.
/// Руину осматривают дважды: первый раз — описание/история/ценность, второй — лут
/// (если он есть). Повторный визит не повторяет награду и не меняет репутацию.
/// </para>
/// </remarks>
public sealed class SurfaceFeatureSession
{
    private readonly Dictionary<string, SurfaceFeatureStatus> _statuses = new(StringComparer.Ordinal);
    private readonly List<string> _journal = new();

    /// <summary>Локальная репутация у поселений участка, промилле (−1000…+1000).</summary>
    public int ReputationPermille { get; private set; }

    /// <summary>Журнал находок и контактов в порядке взаимодействий.</summary>
    public IReadOnlyList<string> Journal => _journal;

    /// <summary>Последняя запись журнала или пустая строка.</summary>
    public string LastJournalEntry => _journal.Count == 0 ? string.Empty : _journal[^1];

    /// <summary>Текущий статус объекта (для ещё не тронутых — <see cref="SurfaceFeatureStatus.Unexplored"/>).</summary>
    /// <param name="id">Идентификатор объекта (null трактуется как «не осмотрен», без исключения).</param>
    public SurfaceFeatureStatus StatusOf(string? id)
        => id is not null && _statuses.TryGetValue(id, out SurfaceFeatureStatus status)
            ? status
            : SurfaceFeatureStatus.Unexplored;

    /// <summary>Лут руины уже изъят.</summary>
    /// <param name="id">Идентификатор объекта.</param>
    public bool IsLooted(string? id) => StatusOf(id) == SurfaceFeatureStatus.Looted;

    /// <summary>Объект уже осматривали или посещали.</summary>
    /// <param name="id">Идентификатор объекта.</param>
    public bool IsVisited(string? id) => StatusOf(id) != SurfaceFeatureStatus.Unexplored;

    /// <summary>Сбрасывает статусы, журнал и репутацию (новая посадка/новая смена).</summary>
    public void Reset()
    {
        _statuses.Clear();
        _journal.Clear();
        ReputationPermille = 0;
    }

    /// <summary>
    /// Применяет действие <c>E</c> к объекту: осмотр/обыск руины или первый контакт с поселением.
    /// </summary>
    /// <param name="feature">Объект участка.</param>
    /// <returns>Результат взаимодействия для тоста, HUD и журнала.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="feature"/> равен <see langword="null"/>.</exception>
    public SurfaceFeatureInteraction Interact(SurfaceFeature feature)
    {
        ArgumentNullException.ThrowIfNull(feature);
        return feature.IsSettlement
            ? InteractSettlement(feature)
            : InteractRuin(feature);
    }

    private SurfaceFeatureInteraction InteractSettlement(SurfaceFeature feature)
    {
        string id = feature.Id ?? string.Empty;
        SurfaceFeatureStatus status = StatusOf(id);
        if (status != SurfaceFeatureStatus.Unexplored)
        {
            string repeat = feature.Settlement is { SocialNetworkName.Length: > 0 } settlement
                ? "Местные уже знают вас. В «" + settlement.SocialNetworkName + "» о вас спорят."
                : "Местные уже знают вас и не спешат повторять приветствие.";
            return new SurfaceFeatureInteraction(false, false, false, 0, repeat, string.Empty);
        }

        int delta = Math.Clamp(feature.ReputationDeltaHint, -1000, 1000);
        ReputationPermille = Math.Clamp(ReputationPermille + delta, -1000, 1000);
        _statuses[id] = SurfaceFeatureStatus.Contacted;

        string message = BuildSettlementMessage(feature);
        string journal = string.Create(
            CultureInfo.InvariantCulture,
            $"Контакт: {feature.Title} ({feature.TypeTitle}) · репутация {FormatDelta(delta)}");
        _journal.Add(journal);
        return new SurfaceFeatureInteraction(true, true, false, delta, message, journal);
    }

    private SurfaceFeatureInteraction InteractRuin(SurfaceFeature feature)
    {
        string id = feature.Id ?? string.Empty;
        SurfaceFeatureStatus status = StatusOf(id);
        if (status == SurfaceFeatureStatus.Looted)
        {
            return new SurfaceFeatureInteraction(false, false, false, 0,
                "Руины уже разграблены: остались только пыль и чужие отпечатки.",
                string.Empty);
        }

        if (status == SurfaceFeatureStatus.Inspected)
        {
            if (!feature.HasLoot)
            {
                return new SurfaceFeatureInteraction(false, false, false, 0,
                    "Внутри пусто: всё, что можно было унести, унесли до вас.",
                    string.Empty);
            }

            _statuses[id] = SurfaceFeatureStatus.Looted;
            string loot = string.IsNullOrWhiteSpace(feature.LootText)
                ? "Лут собран и записан в журнал находок."
                : feature.LootText;
            string journal = "Находка: " + feature.Title + " · " + loot;
            _journal.Add(journal);
            return new SurfaceFeatureInteraction(false, false, true, 0, loot, journal);
        }

        _statuses[id] = SurfaceFeatureStatus.Inspected;
        string message = BuildRuinInspection(feature);
        string entry = string.Create(
            CultureInfo.InvariantCulture,
            $"Осмотр: {feature.Title} ({feature.TypeTitle}) · ценность {feature.ResearchValue}/100");
        _journal.Add(entry);
        return new SurfaceFeatureInteraction(true, true, false, 0, message, entry);
    }

    private static string BuildRuinInspection(SurfaceFeature feature)
    {
        string description = string.IsNullOrWhiteSpace(feature.Description)
            ? "Тишина, пыль и следы давно ушедших."
            : feature.Description;
        string story = string.IsNullOrWhiteSpace(feature.Story)
            ? string.Empty
            : " " + feature.Story;
        string research = string.Create(
            CultureInfo.InvariantCulture,
            $" Ценность исследования: {feature.ResearchValue}/100.");
        string tail = feature.HasLoot
            ? " Осмотрите ещё раз, чтобы обыскать."
            : " Лута нет.";
        return description + story + research + tail;
    }

    private static string BuildSettlementMessage(SurfaceFeature feature)
    {
        var parts = new List<string>();
        if (feature.Settlement is { } settlement)
        {
            if (!string.IsNullOrWhiteSpace(settlement.Description))
            {
                parts.Add(settlement.Description);
            }

            for (int i = 0; i < settlement.ReactionLines.Count; i++)
            {
                var line = settlement.ReactionLines[i];
                parts.Add(line.SpeakerRole + ": «" + line.Text + "»");
            }

            if (!string.IsNullOrWhiteSpace(settlement.SocialNetworkName))
            {
                parts.Add("Локальная соцсеть: «" + settlement.SocialNetworkName + "».");
            }
        }

        if (parts.Count == 0)
        {
            parts.Add("Местные замечают ваш скафандр и явно пытаются понять, что вы такое.");
        }

        return string.Join(" ", parts);
    }

    private static string FormatDelta(int delta)
        => delta.ToString("+0;-0;0", CultureInfo.InvariantCulture) + "‰";
}