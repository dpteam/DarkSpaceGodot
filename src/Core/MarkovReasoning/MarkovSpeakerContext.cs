using System;
using System.Collections.Generic;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.MarkovReasoning;

/// <summary>
/// Контекст говорящего: мирового сида, расы/фракции/культуры/религии, архетипа,
/// личности, настроения, поселения и языка достаточно, чтобы детерминированно
/// построить корпуса, мысли и реплики.
/// </summary>
/// <remarks>
/// Контекст — чистые данные без типов движка. Он не меняется при генерации thoughts:
/// мутации корпуса выполняются отдельно, чтобы «мышление» было воспроизводимым.
/// </remarks>
public sealed class MarkovSpeakerContext
{
    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Сид говорящего (уникален внутри станции/поселения/корабля).</summary>
    public ulong SpeakerSeed { get; set; }

    /// <summary>Индекс расы (0+).</summary>
    public int RaceIndex { get; set; }

    /// <summary>Название расы (входит в ключ корпуса).</summary>
    public string RaceName { get; set; } = "люди";

    /// <summary>Фракция говорящего.</summary>
    public FactionId Faction { get; set; } = FactionId.FreeTradersGuild;

    /// <summary>Индекс культуры/диалекта (0+).</summary>
    public int CultureId { get; set; }

    /// <summary>Индекс религии (0+).</summary>
    public int ReligionId { get; set; }

    /// <summary>Архетип/профессия.</summary>
    public NpcArchetype Archetype { get; set; } = NpcArchetype.Dockworker;

    /// <summary>Черты характера (10 шкал 0…100).</summary>
    public NpcTraits Traits { get; set; } = new();

    /// <summary>Настроение.</summary>
    public NpcMood Mood { get; set; } = NpcMood.Calm;

    /// <summary>Интенсивность настроения 0…100.</summary>
    public int MoodIntensity { get; set; } = 50;

    /// <summary>Тип поселения/места обитания.</summary>
    public SettlementKind Settlement { get; set; } = SettlementKind.OrbitalStation;

    /// <summary>Индекс языка говорящего (0 — общий/перевод).</summary>
    public int LanguageId { get; set; }

    /// <summary>Тег языка оригинала (например, «ru» или «xeno-3»).</summary>
    public string LanguageTag { get; set; } = "ru";

    /// <summary>Принудительный стиль корпуса; <see langword="null"/> — вывести из архетипа и черт.</summary>
    public MarkovCorpusStyle? ForcedStyle { get; set; }

    /// <summary>Корневой сид модуля для этого мира.</summary>
    public ulong RootSeed => MarkovSeeds.Root(WorldSeed);

    /// <summary>
    /// Ключ корпуса: смесь сида говорящего, расы, фракции, культуры, религии, архетипа,
    /// поселения, языка и личности. Настроение намеренно не входит — оно меняет выбор мысли,
    /// а не сам словарь.
    /// </summary>
    public ulong CorpusKey
    {
        get
        {
            ulong traitsKey = 0UL;
            for (int i = 0; i < NpcTraits.Count; i++)
            {
                traitsKey = (traitsKey * 131UL) + (ulong)(uint)Traits.Get((NpcTrait)i);
            }

            return SeedHelper.Combine(
                SpeakerSeed,
                (ulong)(uint)RaceIndex,
                SeedHelper.FromString(RaceName ?? string.Empty),
                (ulong)(uint)Faction,
                (ulong)(uint)Math.Max(0, CultureId),
                (ulong)(uint)Math.Max(0, ReligionId),
                (ulong)(uint)Archetype,
                (ulong)(uint)Settlement,
                (ulong)(uint)Math.Max(0, LanguageId),
                SeedHelper.FromString(LanguageTag ?? string.Empty),
                traitsKey);
        }
    }

    /// <summary>Стиль корпуса: принудительный или выведенный из архетипа/черт/религии.</summary>
    public MarkovCorpusStyle Style => ForcedStyle ?? DeriveStyle();

    /// <summary>Создаёт глубокую копию контекста.</summary>
    public MarkovSpeakerContext Clone() => new()
    {
        WorldSeed = WorldSeed,
        SpeakerSeed = SpeakerSeed,
        RaceIndex = RaceIndex,
        RaceName = RaceName,
        Faction = Faction,
        CultureId = CultureId,
        ReligionId = ReligionId,
        Archetype = Archetype,
        Traits = Traits.Clone(),
        Mood = Mood,
        MoodIntensity = MoodIntensity,
        Settlement = Settlement,
        LanguageId = LanguageId,
        LanguageTag = LanguageTag,
        ForcedStyle = ForcedStyle,
    };

    /// <summary>Нормализует контекст: перечисления, строки, диапазоны, коллекции.</summary>
    public void Normalize()
    {
        if (!Enum.IsDefined(Faction))
        {
            Faction = FactionId.FreeTradersGuild;
        }

        if (!Enum.IsDefined(Archetype))
        {
            Archetype = NpcArchetype.Dockworker;
        }

        if (!Enum.IsDefined(Mood))
        {
            Mood = NpcMood.Calm;
        }

        if (!Enum.IsDefined(Settlement))
        {
            Settlement = SettlementKind.OrbitalStation;
        }

        if (ForcedStyle.HasValue && !Enum.IsDefined(ForcedStyle.Value))
        {
            ForcedStyle = null;
        }

        RaceIndex = Math.Clamp(RaceIndex, 0, 4096);
        CultureId = Math.Clamp(CultureId, 0, 4096);
        ReligionId = Math.Clamp(ReligionId, 0, 4096);
        LanguageId = Math.Clamp(LanguageId, 0, 4096);
        MoodIntensity = Math.Clamp(MoodIntensity, 0, 100);
        RaceName = Limit(RaceName, 48, "люди");
        LanguageTag = Limit(LanguageTag, 24, "ru");
        Traits ??= new NpcTraits();
        Traits.Normalize();
    }

    /// <summary>
    /// Возвращает упорядоченный список предпочитаемых типов мыслей (без дубликатов).
    /// </summary>
    /// <remarks>Порядок стабилен: он не зависит от хеширования или обхода словаря.</remarks>
    public IReadOnlyList<MarkovThoughtKind> PreferredKinds()
    {
        var kinds = new List<MarkovThoughtKind>(12)
        {
            MarkovThoughtKind.Everyday,
            MarkovThoughtKind.Work,
            MarkovThoughtKind.Rumor,
        };

        AddIf(kinds, MarkovThoughtKind.Fear, Traits.Get(NpcTrait.Caution) >= 55 || Mood == NpcMood.Afraid);
        AddIf(kinds, MarkovThoughtKind.Faith, Traits.Get(NpcTrait.Piety) >= 55 || ReligionId > 0 || Mood == NpcMood.Awed);
        AddIf(kinds, MarkovThoughtKind.Aggression, Traits.Get(NpcTrait.Aggression) >= 65 || Mood == NpcMood.Angry);
        AddIf(kinds, MarkovThoughtKind.War, Traits.Get(NpcTrait.Aggression) >= 55 && (Faction is FactionId.EmpireOfDawn or FactionId.RustRaiders));
        AddIf(kinds, MarkovThoughtKind.Trade, Traits.Get(NpcTrait.Greed) >= 55 || Archetype == NpcArchetype.Trader);
        AddIf(kinds, MarkovThoughtKind.Gossip, Traits.Get(NpcTrait.Humor) >= 55 || Archetype == NpcArchetype.Barkeep);
        AddIf(kinds, MarkovThoughtKind.Joy, Mood is NpcMood.Cheerful or NpcMood.Hopeful);
        AddIf(kinds, MarkovThoughtKind.Grief, Mood == NpcMood.Grieving);
        AddIf(kinds, MarkovThoughtKind.Dream, Traits.Get(NpcTrait.Curiosity) >= 65 || Archetype == NpcArchetype.Pilgrim);
        AddIf(kinds, MarkovThoughtKind.Philosophy, Traits.Get(NpcTrait.Curiosity) >= 60);
        AddIf(kinds, MarkovThoughtKind.News, Archetype is NpcArchetype.Courier or NpcArchetype.Scientist or NpcArchetype.Barkeep);
        AddIf(kinds, MarkovThoughtKind.Propaganda, Traits.Get(NpcTrait.Loyalty) >= 70 && (Faction is FactionId.EmpireOfDawn or FactionId.GreatArchitectCult));
        AddIf(kinds, MarkovThoughtKind.Drunk, Archetype is NpcArchetype.Barkeep or NpcArchetype.Pirate or NpcArchetype.Smuggler);
        AddIf(kinds, MarkovThoughtKind.Machine, Archetype is NpcArchetype.Engineer or NpcArchetype.Scientist);
        AddIf(kinds, MarkovThoughtKind.Tribal, Settlement == SettlementKind.Tribe);
        AddIf(kinds, MarkovThoughtKind.Children, Settlement == SettlementKind.Tribe || Archetype == NpcArchetype.Colonist);
        AddIf(kinds, MarkovThoughtKind.Love, Traits.Get(NpcTrait.Loyalty) >= 70 || Mood == NpcMood.Hopeful);
        return kinds;
    }

    /// <summary>
    /// Возвращает тон мысли по типу, настроению и отношению к слушателю.
    /// </summary>
    /// <param name="kind">Тип мысли.</param>
    /// <param name="relationToListener">Отношение к слушателю −1000…+1000.</param>
    public MarkovTone ToneFor(MarkovThoughtKind kind, int relationToListener = 0)
    {
        MarkovTone tone = kind switch
        {
            MarkovThoughtKind.Aggression => MarkovTone.Aggressive,
            MarkovThoughtKind.Fear => MarkovTone.Fearful,
            MarkovThoughtKind.Faith => MarkovTone.Reverent,
            MarkovThoughtKind.Propaganda => MarkovTone.Reverent,
            MarkovThoughtKind.Gossip => MarkovTone.Wry,
            MarkovThoughtKind.Rumor => MarkovTone.Wry,
            MarkovThoughtKind.Drunk => MarkovTone.Drunk,
            MarkovThoughtKind.Love => MarkovTone.Tender,
            MarkovThoughtKind.Joy => MarkovTone.Warm,
            MarkovThoughtKind.Work => MarkovTone.Dry,
            MarkovThoughtKind.Trade => MarkovTone.Dry,
            _ => MarkovTone.Neutral,
        };

        switch (Mood)
        {
            case NpcMood.Angry when MoodIntensity >= 40:
                tone = MarkovTone.Aggressive;
                break;
            case NpcMood.Afraid when MoodIntensity >= 40:
                tone = MarkovTone.Fearful;
                break;
            case NpcMood.Cheerful when tone is MarkovTone.Neutral or MarkovTone.Dry:
                tone = MarkovTone.Warm;
                break;
            case NpcMood.Grieving:
                tone = MarkovTone.Dry;
                break;
        }

        if (relationToListener <= -400 && tone is MarkovTone.Neutral or MarkovTone.Warm or MarkovTone.Wry)
        {
            tone = MarkovTone.Aggressive;
        }
        else if (relationToListener >= 400 && tone is MarkovTone.Neutral or MarkovTone.Dry)
        {
            tone = MarkovTone.Warm;
        }

        return tone;
    }

    /// <summary>Возвращает тип мысли, навязанный настроением, или <see langword="null"/>.</summary>
    public MarkovThoughtKind? MoodKind => Mood switch
    {
        NpcMood.Angry => MarkovThoughtKind.Aggression,
        NpcMood.Afraid => MarkovThoughtKind.Fear,
        NpcMood.Grieving => MarkovThoughtKind.Grief,
        NpcMood.Cheerful => MarkovThoughtKind.Joy,
        NpcMood.Awed => MarkovThoughtKind.Faith,
        NpcMood.Suspicious => MarkovThoughtKind.Rumor,
        NpcMood.Tired => MarkovThoughtKind.Everyday,
        _ => null,
    };

    private MarkovCorpusStyle DeriveStyle()
    {
        switch (Archetype)
        {
            case NpcArchetype.Priest:
                return MarkovCorpusStyle.Prophetic;
            case NpcArchetype.Pilgrim:
                return MarkovCorpusStyle.Archaic;
            case NpcArchetype.Guard:
            case NpcArchetype.Mercenary:
                return MarkovCorpusStyle.Military;
            case NpcArchetype.Engineer:
            case NpcArchetype.Scientist:
                return MarkovCorpusStyle.Technical;
            case NpcArchetype.Pirate:
            case NpcArchetype.Smuggler:
            case NpcArchetype.Barkeep:
                return MarkovCorpusStyle.Slangy;
            case NpcArchetype.Trader:
                return MarkovCorpusStyle.Formal;
            case NpcArchetype.Courier:
            case NpcArchetype.Dockworker:
                return MarkovCorpusStyle.Terse;
            case NpcArchetype.Colonist:
                return MarkovCorpusStyle.Childish;
        }

        if (Traits.Get(NpcTrait.Piety) >= 65)
        {
            return MarkovCorpusStyle.Archaic;
        }

        if (Traits.Get(NpcTrait.Discipline) >= 70)
        {
            return MarkovCorpusStyle.Formal;
        }

        if (Traits.Get(NpcTrait.Curiosity) >= 70)
        {
            return MarkovCorpusStyle.Poetic;
        }

        if (Traits.Get(NpcTrait.Humor) >= 70)
        {
            return MarkovCorpusStyle.Slangy;
        }

        return MarkovCorpusStyle.Plain;
    }

    private static void AddIf(List<MarkovThoughtKind> kinds, MarkovThoughtKind kind, bool condition)
    {
        if (condition && !kinds.Contains(kind))
        {
            kinds.Add(kind);
        }
    }

    private static string Limit(string? value, int maxLength, string fallback)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return fallback;
        }

        return text.Length <= maxLength ? text : text[..maxLength];
    }
}