using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Npc;

/// <summary>Подстановка плейсхолдеров и локализованные имена фракций/культур для текстов NPC.</summary>
public static class NpcText
{
    /// <summary>Названия фракций для реплик (индекс = <see cref="FactionId"/>).</summary>
    private static readonly string[] FactionNames =
    {
        "Орден Хранителей",
        "Синдикат Пустоты",
        "Империя Зари",
        "Приход Великого Архитектора",
        "Гильдия вольных торговцев",
        "Свободные Кланы",
    };

    /// <summary>Возвращает название фракции для текста.</summary>
    /// <param name="faction">Фракция.</param>
    public static string FactionName(FactionId faction)
    {
        int index = (int)faction;
        return index < 0 || index >= FactionNames.Length ? "неизвестная фракция" : FactionNames[index];
    }

    /// <summary>Возвращает название типа поселения для текста.</summary>
    /// <param name="kind">Тип поселения.</param>
    public static string SettlementName(SettlementKind kind)
    {
        int index = (int)kind;
        return index < 0 || index >= NpcCatalog.SettlementDefinitions.Count
            ? "поселение"
            : NpcCatalog.SettlementDefinitions[index].Title;
    }

    /// <summary>
    /// Подставляет плейсхолдеры <c>{player}</c>, <c>{name}</c>, <c>{faction}</c>,
    /// <c>{settlement}</c>, <c>{deity}</c> в шаблон.
    /// </summary>
    /// <param name="template">Шаблон реплики.</param>
    /// <param name="profile">Профиль NPC (может быть <see langword="null"/>).</param>
    /// <param name="playerName">Имя игрока; пусто — «пилот».</param>
    /// <returns>Готовая строка без незаполненных известных плейсхолдеров.</returns>
    public static string Format(string template, NpcProfile? profile, string? playerName = null)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return string.Empty;
        }

        string player = string.IsNullOrWhiteSpace(playerName) ? "пилот" : playerName.Trim();
        string name = profile is null ? "незнакомец" : profile.Name;
        FactionId faction = profile?.Faction ?? FactionId.FreeTradersGuild;
        SettlementKind settlement = profile?.Settlement ?? SettlementKind.OrbitalStation;
        string deity = profile is not null && profile.Traits.Get(NpcTrait.Piety) >= NpcTraits.NeutralValue
            ? "Великий Архитектор"
            : "пустота";

        string result = template
            .Replace("{player}", player, StringComparison.Ordinal)
            .Replace("{name}", name, StringComparison.Ordinal)
            .Replace("{faction}", FactionName(faction), StringComparison.Ordinal)
            .Replace("{settlement}", SettlementName(settlement), StringComparison.Ordinal)
            .Replace("{deity}", deity, StringComparison.Ordinal);
        return result.Trim();
    }
}

/// <summary>Политический компас NPC: четыре оси −100…+100.</summary>
public sealed class NpcPoliticalCompass
{
    /// <summary>Ось «свобода ↔ власть»: положительное — порядок и иерархия.</summary>
    public int Authority { get; set; }

    /// <summary>Ось «прогресс ↔ традиция»: положительное — обычаи и стабильность.</summary>
    public int Tradition { get; set; }

    /// <summary>Ось «разум ↔ вера»: положительное — религия и обряд.</summary>
    public int Piety { get; set; }

    /// <summary>Ось «изоляция ↔ экспансия»: положительное — расширение влияния.</summary>
    public int Expansion { get; set; }

    /// <summary>Создаёт нейтральный компас.</summary>
    public NpcPoliticalCompass()
    {
    }

    /// <summary>Создаёт компас из четырёх осей (значения клампятся в −100…+100).</summary>
    /// <param name="authority">Ось власти.</param>
    /// <param name="tradition">Ось традиции.</param>
    /// <param name="piety">Ось веры.</param>
    /// <param name="expansion">Ось экспансии.</param>
    public NpcPoliticalCompass(int authority, int tradition, int piety, int expansion)
    {
        Authority = Math.Clamp(authority, -100, 100);
        Tradition = Math.Clamp(tradition, -100, 100);
        Piety = Math.Clamp(piety, -100, 100);
        Expansion = Math.Clamp(expansion, -100, 100);
    }

    /// <summary>Копия компаса.</summary>
    public NpcPoliticalCompass Clone() => new(Authority, Tradition, Piety, Expansion);

    /// <summary>Клампит все оси в −100…+100.</summary>
    public void Normalize()
    {
        Authority = Math.Clamp(Authority, -100, 100);
        Tradition = Math.Clamp(Tradition, -100, 100);
        Piety = Math.Clamp(Piety, -100, 100);
        Expansion = Math.Clamp(Expansion, -100, 100);
    }

    /// <summary>Возвращает текстовую метку оси по значению.</summary>
    /// <param name="value">Значение оси.</param>
    /// <param name="positive">Название положительного полюса.</param>
    /// <param name="negative">Название отрицательного полюса.</param>
    public static string DescribeAxis(int value, string positive, string negative)
        => value > 20 ? positive : value < -20 ? negative : "центр";

    /// <summary>Короткое описание компаса для биографии.</summary>
    public string Describe()
        => string.Create(
            CultureInfo.InvariantCulture,
            $"власть: {DescribeAxis(Authority, "порядок", "свобода")}, традиция: {DescribeAxis(Tradition, "обычай", "прогресс")}, вера: {DescribeAxis(Piety, "вера", "разум")}, экспансия: {DescribeAxis(Expansion, "экспансия", "изоляция")}");
}

/// <summary>Политический взгляд NPC на конкретную фракцию.</summary>
public sealed class NpcPoliticalView
{
    /// <summary>Фракция-цель.</summary>
    public FactionId Faction { get; set; }

    /// <summary>Стойка по отношению к фракции.</summary>
    public PoliticalStanceKind Stance { get; set; }

    /// <summary>Интенсивность взгляда 0…1000.</summary>
    public int Intensity { get; set; }

    /// <summary>Причина/обоснование взгляда.</summary>
    public string Reason { get; set; } = string.Empty;

    /// <summary>Копия взгляда.</summary>
    public NpcPoliticalView Clone() => new()
    {
        Faction = Faction,
        Stance = Stance,
        Intensity = Intensity,
        Reason = Reason,
    };

    /// <summary>Нормализует поля взгляда.</summary>
    public void Normalize()
    {
        if (!Enum.IsDefined(Faction))
        {
            Faction = FactionId.FreeTradersGuild;
        }

        if (!Enum.IsDefined(Stance))
        {
            Stance = PoliticalStanceKind.Neutral;
        }

        Intensity = Math.Clamp(Intensity, 0, 1000);
        Reason = (Reason ?? string.Empty).Trim();
        if (Reason.Length > 96)
        {
            Reason = Reason[..96];
        }
    }
}

/// <summary>Профиль NPC: имя, роль, характер, настроение, биография, убеждения и политика.</summary>
/// <remarks>
/// Профиль — данные: он не зависит от сцен/узлов Godot и полностью воспроизводится генератором
/// по <c>(worldSeed, faction/race, npcSeed)</c>. JSON round-trip выполняется через
/// <c>NpcProfileSaveState</c> с нормализацией битых значений.
/// </remarks>
public sealed class NpcProfile
{
    /// <summary>Детерминированный идентификатор профиля.</summary>
    public ulong NpcId { get; set; }

    /// <summary>Сид генерации профиля.</summary>
    public ulong Seed { get; set; }

    /// <summary>Имя NPC.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Позывной/прозвище.</summary>
    public string Callsign { get; set; } = string.Empty;

    /// <summary>Должность/роль в поселении.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Архетип.</summary>
    public NpcArchetype Archetype { get; set; }

    /// <summary>Фракция, к которой относится NPC.</summary>
    public FactionId Faction { get; set; }

    /// <summary>Индекс расы (0+), если раса сгенерирована процедурно.</summary>
    public int RaceIndex { get; set; }

    /// <summary>Название расы.</summary>
    public string RaceName { get; set; } = string.Empty;

    /// <summary>Тип поселения.</summary>
    public SettlementKind Settlement { get; set; }

    /// <summary>Идеология.</summary>
    public NpcIdeology Ideology { get; set; }

    /// <summary>Черты характера.</summary>
    public NpcTraits Traits { get; set; } = new();

    /// <summary>Настроение.</summary>
    public NpcMood Mood { get; set; }

    /// <summary>Интенсивность настроения 0…100.</summary>
    public int MoodIntensity { get; set; }

    /// <summary>Возраст в годах.</summary>
    public int AgeYears { get; set; }

    /// <summary>Биография в 1–2 предложения.</summary>
    public string Bio { get; set; } = string.Empty;

    /// <summary>Убеждения (1–3 записи).</summary>
    public List<string> Beliefs { get; set; } = new();

    /// <summary>Предпочтения (1–2 записи).</summary>
    public List<string> Preferences { get; set; } = new();

    /// <summary>Непредпочтения (1–2 записи).</summary>
    public List<string> Dislikes { get; set; } = new();

    /// <summary>Политический компас.</summary>
    public NpcPoliticalCompass Compass { get; set; } = new();

    /// <summary>Политические взгляды на фракции (по одному на фракцию).</summary>
    public List<NpcPoliticalView> Opinions { get; set; } = new();

    /// <summary>Сид процедурного голоса/блипов.</summary>
    public ulong VoiceSeed { get; set; }

    /// <summary>Возвращает взгляд на фракцию или <see langword="null"/>.</summary>
    /// <param name="faction">Фракция.</param>
    public NpcPoliticalView? FindOpinion(FactionId faction)
    {
        for (int i = 0; i < Opinions.Count; i++)
        {
            if (Opinions[i].Faction == faction)
            {
                return Opinions[i];
            }
        }

        return null;
    }

    /// <summary>Создаёт глубокую копию профиля.</summary>
    public NpcProfile Clone()
    {
        var copy = new NpcProfile
        {
            NpcId = NpcId,
            Seed = Seed,
            Name = Name,
            Callsign = Callsign,
            Title = Title,
            Archetype = Archetype,
            Faction = Faction,
            RaceIndex = RaceIndex,
            RaceName = RaceName,
            Settlement = Settlement,
            Ideology = Ideology,
            Traits = Traits.Clone(),
            Mood = Mood,
            MoodIntensity = MoodIntensity,
            AgeYears = AgeYears,
            Bio = Bio,
            Compass = Compass.Clone(),
            VoiceSeed = VoiceSeed,
        };

        if (Beliefs is not null)
        {
            copy.Beliefs.AddRange(Beliefs);
        }

        if (Preferences is not null)
        {
            copy.Preferences.AddRange(Preferences);
        }

        if (Dislikes is not null)
        {
            copy.Dislikes.AddRange(Dislikes);
        }

        if (Opinions is not null)
        {
            for (int i = 0; i < Opinions.Count; i++)
            {
                copy.Opinions.Add(Opinions[i].Clone());
            }
        }

        return copy;
    }

    /// <summary>Нормализует профиль: перечисления, строки, списки, черты и взгляды.</summary>
    public void Normalize()
    {
        if (!Enum.IsDefined(Archetype))
        {
            Archetype = NpcArchetype.Dockworker;
        }

        if (!Enum.IsDefined(Faction))
        {
            Faction = FactionId.FreeTradersGuild;
        }

        if (!Enum.IsDefined(Settlement))
        {
            Settlement = SettlementKind.OrbitalStation;
        }

        if (!Enum.IsDefined(Ideology))
        {
            Ideology = NpcIdeology.SecularPragmatist;
        }

        if (!Enum.IsDefined(Mood))
        {
            Mood = NpcMood.Calm;
        }

        RaceIndex = Math.Clamp(RaceIndex, 0, 4096);
        AgeYears = Math.Clamp(AgeYears, 1, 400);
        MoodIntensity = Math.Clamp(MoodIntensity, 0, 100);
        Name = Limit(Name, 48, "Безымянный");
        Callsign = Limit(Callsign, 32, "Борт");
        Title = Limit(Title, 48, "житель");
        RaceName = Limit(RaceName, 48, "неизвестная раса");
        Bio = Limit(Bio, 400, string.Empty);
        Traits ??= new NpcTraits();
        Traits.Normalize();
        Compass ??= new NpcPoliticalCompass();
        Compass.Normalize();
        Beliefs = NormalizeList(Beliefs, 3, 160);
        Preferences = NormalizeList(Preferences, 2, 96);
        Dislikes = NormalizeList(Dislikes, 2, 96);
        Opinions ??= new List<NpcPoliticalView>();
        var seen = new HashSet<FactionId>();
        var opinions = new List<NpcPoliticalView>(Opinions.Count);
        for (int i = 0; i < Opinions.Count; i++)
        {
            NpcPoliticalView? view = Opinions[i];
            if (view is null)
            {
                continue;
            }

            view.Normalize();
            if (seen.Add(view.Faction))
            {
                opinions.Add(view);
            }
        }

        Opinions = opinions;
        if (NpcId == 0UL)
        {
            NpcId = Seed == 0UL ? 1UL : Seed;
        }
    }

    internal static string Limit(string? value, int maxLength, string fallback)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return fallback;
        }

        return text.Length <= maxLength ? text : text[..maxLength];
    }

    internal static List<string> NormalizeList(List<string>? source, int maxCount, int maxLength)
    {
        var result = new List<string>();
        if (source is null)
        {
            return result;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < source.Count && result.Count < maxCount; i++)
        {
            string text = (source[i] ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                continue;
            }

            if (text.Length > maxLength)
            {
                text = text[..maxLength];
            }

            if (seen.Add(text))
            {
                result.Add(text);
            }
        }

        return result;
    }
}

/// <summary>Запрос на процедурную генерацию NPC.</summary>
public sealed class NpcGenerationRequest
{
    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Фракция, к которой относится NPC.</summary>
    public FactionId Faction { get; init; } = FactionId.FreeTradersGuild;

    /// <summary>Сид NPC (уникален внутри станции/поселения).</summary>
    public ulong NpcSeed { get; init; }

    /// <summary>Желаемый архетип; <see langword="null"/> — процедурный выбор.</summary>
    public NpcArchetype? Archetype { get; init; }

    /// <summary>Желаемое поселение; <see langword="null"/> — выбор из предпочитаемых архетипом.</summary>
    public SettlementKind? Settlement { get; init; }

    /// <summary>Индекс расы (0+).</summary>
    public int RaceIndex { get; init; }

    /// <summary>Название расы; пусто — процедурное имя расы.</summary>
    public string RaceName { get; init; } = string.Empty;
}
