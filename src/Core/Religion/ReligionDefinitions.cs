using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Religion;

/// <summary>Ограничения и общие правила нормализации религиозных данных.</summary>
public static class ReligionLimits
{
    /// <summary>Максимум божеств и духов в одном пантеоне.</summary>
    public const int MaxDeities = 12;

    /// <summary>Максимум догматов одной религии.</summary>
    public const int MaxDogmas = 5;

    /// <summary>Максимум ценностей одной религии.</summary>
    public const int MaxValues = 5;

    /// <summary>Максимум табу одной религии.</summary>
    public const int MaxTaboos = 4;

    /// <summary>Максимум праздников в календаре религии.</summary>
    public const int MaxHolidays = 6;

    /// <summary>Максимум обрядов одной религии (по видам).</summary>
    public const int MaxRituals = 11;

    /// <summary>Длина религиозного года в днях.</summary>
    public const int DaysPerYear = 360;

    /// <summary>Максимальная длина названия религии, организации или святого.</summary>
    public const int MaxNameLength = 64;

    /// <summary>Максимальная длина описания или мифа.</summary>
    public const int MaxTextLength = 480;
}

/// <summary>Отношение одного божества к другому внутри пантеона.</summary>
public sealed class DeityRelation
{
    /// <summary>Индекс другого божества в списке пантеона.</summary>
    public int OtherIndex { get; set; }

    /// <summary>Стойка отношения.</summary>
    public ReligionRelationKind Kind { get; set; } = ReligionRelationKind.Neutral;

    /// <summary>Короткое обоснование отношения.</summary>
    public string Reason { get; set; } = string.Empty;

    /// <summary>Создаёт пустое отношение.</summary>
    public DeityRelation()
    {
    }

    /// <summary>Создаёт отношение с обоснованием.</summary>
    /// <param name="otherIndex">Индекс другого божества.</param>
    /// <param name="kind">Стойка отношения.</param>
    /// <param name="reason">Обоснование.</param>
    public DeityRelation(int otherIndex, ReligionRelationKind kind, string reason)
    {
        OtherIndex = otherIndex;
        Kind = kind;
        Reason = reason;
    }

    /// <summary>Копия отношения.</summary>
    public DeityRelation Clone() => new(OtherIndex, Kind, Reason);

    /// <summary>Нормализует отношение: индекс в допустимом диапазоне, строки и перечисление.</summary>
    /// <param name="deityCount">Число божеств в пантеоне.</param>
    public void Normalize(int deityCount)
    {
        if (!Enum.IsDefined(Kind))
        {
            Kind = ReligionRelationKind.Neutral;
        }

        OtherIndex = Math.Clamp(OtherIndex, -1, Math.Max(0, deityCount - 1));
        Reason = ReligionTextRules.Limit(Reason, 96, string.Empty);
    }
}

/// <summary>Божество, дух, святой или обожествлённый принцип пантеона.</summary>
public sealed class DeityDef
{
    /// <summary>Стабильный идентификатор внутри религии.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Имя божества.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Эпитет или титул.</summary>
    public string Epithet { get; set; } = string.Empty;

    /// <summary>Вид сущности.</summary>
    public DeityKind Kind { get; set; }

    /// <summary>Сферы влияния (1–3 домена).</summary>
    public List<DeityDomain> Domains { get; set; } = new();

    /// <summary>Условная святость 0…1000.</summary>
    public int Sanctity { get; set; }

    /// <summary>Отношения к другим божествам пантеона.</summary>
    public List<DeityRelation> Relations { get; set; } = new();

    /// <summary>Копия божества.</summary>
    public DeityDef Clone()
    {
        var copy = new DeityDef
        {
            Id = Id,
            Name = Name,
            Epithet = Epithet,
            Kind = Kind,
            Sanctity = Sanctity,
        };

        if (Domains is not null)
        {
            copy.Domains.AddRange(Domains);
        }

        if (Relations is not null)
        {
            for (int i = 0; i < Relations.Count; i++)
            {
                if (Relations[i] is not null)
                {
                    copy.Relations.Add(Relations[i].Clone());
                }
            }
        }

        return copy;
    }

    /// <summary>Нормализует божество: перечисления, домены, связи и клампы.</summary>
    /// <param name="deityCount">Число божеств в пантеоне (для связей).</param>
    /// <param name="fallbackIndex">Индекс для восстановления пустого идентификатора.</param>
    public void Normalize(int deityCount, int fallbackIndex = 0)
    {
        if (!Enum.IsDefined(Kind))
        {
            Kind = DeityKind.Spirit;
        }

        Id = ReligionTextRules.Limit(Id, 48, string.Create(CultureInfo.InvariantCulture, $"deity-{fallbackIndex}"));
        Name = ReligionTextRules.Limit(Name, ReligionLimits.MaxNameLength, "Безымянный");
        Epithet = ReligionTextRules.Limit(Epithet, 64, string.Empty);
        Sanctity = Math.Clamp(Sanctity, 0, 1000);

        var domains = new List<DeityDomain>();
        if (Domains is not null)
        {
            for (int i = 0; i < Domains.Count && domains.Count < 3; i++)
            {
                DeityDomain domain = Domains[i];
                if (!Enum.IsDefined(domain) || domains.Contains(domain))
                {
                    continue;
                }

                domains.Add(domain);
            }
        }

        if (domains.Count == 0)
        {
            domains.Add(DeityDomain.Creation);
        }

        Domains = domains;

        var relations = new List<DeityRelation>();
        var seen = new HashSet<int>();
        if (Relations is not null)
        {
            for (int i = 0; i < Relations.Count; i++)
            {
                DeityRelation? relation = Relations[i];
                if (relation is null)
                {
                    continue;
                }

                relation.Normalize(deityCount);
                if (relation.OtherIndex < 0 || relation.OtherIndex == fallbackIndex || !seen.Add(relation.OtherIndex))
                {
                    continue;
                }

                relations.Add(relation);
            }
        }

        Relations = relations;
    }
}

/// <summary>Догмат веры: короткая формула, которую нельзя оспаривать безнаказанно.</summary>
public sealed class DogmaDef
{
    /// <summary>Идентификатор догмата.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Заголовок догмата.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Текст догмата.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Строгость 0…1000: как больно за нарушение.</summary>
    public int Severity { get; set; }

    /// <summary>Копия догмата.</summary>
    public DogmaDef Clone() => new()
    {
        Id = Id,
        Title = Title,
        Text = Text,
        Severity = Severity,
    };

    /// <summary>Нормализует строки и клампы догмата.</summary>
    /// <param name="fallbackIndex">Индекс для восстановления пустого идентификатора.</param>
    public void Normalize(int fallbackIndex = 0)
    {
        Id = ReligionTextRules.Limit(Id, 48, string.Create(CultureInfo.InvariantCulture, $"dogma-{fallbackIndex}"));
        Title = ReligionTextRules.Limit(Title, 64, "Догмат");
        Text = ReligionTextRules.Limit(Text, 240, string.Empty);
        Severity = Math.Clamp(Severity, 0, 1000);
    }
}

/// <summary>Священный символ веры: глиф, палитра и значение.</summary>
public sealed class SacredSymbolDef
{
    /// <summary>Короткий глиф или словесное описание формы.</summary>
    public string Glyph { get; set; } = string.Empty;

    /// <summary>Основной цвет в формате <c>#RRGGBB</c>.</summary>
    public string PrimaryColor { get; set; } = "#E8C46A";

    /// <summary>Дополнительный цвет в формате <c>#RRGGBB</c>.</summary>
    public string SecondaryColor { get; set; } = "#1F1F26";

    /// <summary>Мотив символа (например, «крест в кольце»).</summary>
    public string Motif { get; set; } = string.Empty;

    /// <summary>Толкование символа.</summary>
    public string Meaning { get; set; } = string.Empty;

    /// <summary>Копия символа.</summary>
    public SacredSymbolDef Clone() => new()
    {
        Glyph = Glyph,
        PrimaryColor = PrimaryColor,
        SecondaryColor = SecondaryColor,
        Motif = Motif,
        Meaning = Meaning,
    };

    /// <summary>Нормализует символ: строки и допустимые hex-цвета.</summary>
    public void Normalize()
    {
        Glyph = ReligionTextRules.Limit(Glyph, 24, "◯");
        Motif = ReligionTextRules.Limit(Motif, 64, "круг");
        Meaning = ReligionTextRules.Limit(Meaning, 160, string.Empty);
        PrimaryColor = ReligionTextRules.NormalizeColor(PrimaryColor, "#E8C46A");
        SecondaryColor = ReligionTextRules.NormalizeColor(SecondaryColor, "#1F1F26");
    }
}

/// <summary>Праздник религии в календаре года.</summary>
public sealed class HolidayDef
{
    /// <summary>Идентификатор праздника.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Название праздника.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Тип праздника.</summary>
    public HolidayKind Kind { get; set; }

    /// <summary>День года 0…359.</summary>
    public int DayOfYear { get; set; }

    /// <summary>Длительность в днях (1–5).</summary>
    public int DurationDays { get; set; } = 1;

    /// <summary>Описание обряда и запретов.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Копия праздника.</summary>
    public HolidayDef Clone() => new()
    {
        Id = Id,
        Name = Name,
        Kind = Kind,
        DayOfYear = DayOfYear,
        DurationDays = DurationDays,
        Description = Description,
    };

    /// <summary>Нормализует праздник: перечисление, день года, длительность и строки.</summary>
    /// <param name="fallbackIndex">Индекс для восстановления пустого идентификатора.</param>
    public void Normalize(int fallbackIndex = 0)
    {
        if (!Enum.IsDefined(Kind))
        {
            Kind = HolidayKind.HighHolyDay;
        }

        Id = ReligionTextRules.Limit(Id, 48, string.Create(CultureInfo.InvariantCulture, $"holiday-{fallbackIndex}"));
        Name = ReligionTextRules.Limit(Name, ReligionLimits.MaxNameLength, "Праздник");
        DayOfYear = Math.Clamp(DayOfYear, 0, ReligionLimits.DaysPerYear - 1);
        DurationDays = Math.Clamp(DurationDays, 1, 5);
        Description = ReligionTextRules.Limit(Description, 240, string.Empty);
    }
}

/// <summary>Эффект обряда: вид изменения и величина.</summary>
public sealed class RitualEffect
{
    /// <summary>Вид эффекта.</summary>
    public RitualEffectKind Kind { get; set; }

    /// <summary>Величина эффекта (−1000…+1000).</summary>
    public int Amount { get; set; }

    /// <summary>Создаёт пустой эффект.</summary>
    public RitualEffect()
    {
    }

    /// <summary>Создаёт эффект с величиной.</summary>
    /// <param name="kind">Вид эффекта.</param>
    /// <param name="amount">Величина.</param>
    public RitualEffect(RitualEffectKind kind, int amount)
    {
        Kind = kind;
        Amount = amount;
    }

    /// <summary>Копия эффекта.</summary>
    public RitualEffect Clone() => new(Kind, Amount);

    /// <summary>Нормализует эффект: перечисление и кламп величины.</summary>
    public void Normalize()
    {
        if (!Enum.IsDefined(Kind))
        {
            Kind = RitualEffectKind.Morale;
        }

        Amount = Math.Clamp(Amount, -1000, 1000);
    }
}

/// <summary>Обряд религии: требования, награды и эффекты.</summary>
public sealed class RitualDef
{
    /// <summary>Идентификатор обряда внутри религии.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Тип обряда.</summary>
    public RitualKind Kind { get; set; }

    /// <summary>Название обряда.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Описание обряда.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Минимальная набожность участника 0…1000.</summary>
    public int MinPiety { get; set; }

    /// <summary>Минимальное число участников.</summary>
    public int MinParticipants { get; set; } = 1;

    /// <summary>Минимальное количество товаров/припасов.</summary>
    public int MinGoods { get; set; }

    /// <summary>Минимальная плата в кредитах.</summary>
    public int MinCredits { get; set; }

    /// <summary>Минимальная святость организации 0…1000.</summary>
    public int MinSanctity { get; set; }

    /// <summary>Нужен ли храм или святилище.</summary>
    public bool NeedsTemple { get; set; }

    /// <summary>Нужен ли праздничный день календаря.</summary>
    public bool NeedsHoliday { get; set; }

    /// <summary>Кулдаун в днях.</summary>
    public int CooldownDays { get; set; }

    /// <summary>Эффекты обряда.</summary>
    public List<RitualEffect> Effects { get; set; } = new();

    /// <summary>Копия обряда.</summary>
    public RitualDef Clone()
    {
        var copy = new RitualDef
        {
            Id = Id,
            Kind = Kind,
            Name = Name,
            Description = Description,
            MinPiety = MinPiety,
            MinParticipants = MinParticipants,
            MinGoods = MinGoods,
            MinCredits = MinCredits,
            MinSanctity = MinSanctity,
            NeedsTemple = NeedsTemple,
            NeedsHoliday = NeedsHoliday,
            CooldownDays = CooldownDays,
        };

        if (Effects is not null)
        {
            for (int i = 0; i < Effects.Count; i++)
            {
                if (Effects[i] is not null)
                {
                    copy.Effects.Add(Effects[i].Clone());
                }
            }
        }

        return copy;
    }

    /// <summary>Нормализует обряд: перечисление, клампы требований и эффектов.</summary>
    /// <param name="fallbackIndex">Индекс для восстановления пустого идентификатора.</param>
    public void Normalize(int fallbackIndex = 0)
    {
        if (!Enum.IsDefined(Kind))
        {
            Kind = RitualKind.Prayer;
        }

        Id = ReligionTextRules.Limit(Id, 48, string.Create(CultureInfo.InvariantCulture, $"ritual-{fallbackIndex}"));
        Name = ReligionTextRules.Limit(Name, ReligionLimits.MaxNameLength, "Обрядовое действие");
        Description = ReligionTextRules.Limit(Description, 240, string.Empty);
        MinPiety = Math.Clamp(MinPiety, 0, 1000);
        MinParticipants = Math.Clamp(MinParticipants, 1, 1000);
        MinGoods = Math.Clamp(MinGoods, 0, 1000);
        MinCredits = Math.Clamp(MinCredits, 0, 1_000_000);
        MinSanctity = Math.Clamp(MinSanctity, 0, 1000);
        CooldownDays = Math.Clamp(CooldownDays, 0, 360);

        var effects = new List<RitualEffect>();
        if (Effects is not null)
        {
            for (int i = 0; i < Effects.Count && effects.Count < 8; i++)
            {
                RitualEffect? effect = Effects[i];
                if (effect is null)
                {
                    continue;
                }

                effect.Normalize();
                effects.Add(effect);
            }
        }

        Effects = effects;
    }
}

/// <summary>Религия: пантеон, догматы, ценности, табу, символ, календарь и обряды.</summary>
/// <remarks>
/// Религия — чистые данные: она не зависит от сцен и узлов Godot и полностью воспроизводится
/// генератором по <c>(worldSeed, race, faction, citySeed)</c>. JSON round-trip выполняется через
/// <c>ReligionSaveState</c> с нормализацией битых значений.
/// </remarks>
public sealed class ReligionDef
{
    /// <summary>Детерминированный идентификатор религии.</summary>
    public ulong Id { get; set; }

    /// <summary>Сид генерации религии.</summary>
    public ulong Seed { get; set; }

    /// <summary>Архетип религии.</summary>
    public ReligionArchetype Archetype { get; set; }

    /// <summary>Название религии.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Эпитет религии («Хранители Тихого Груза»).</summary>
    public string Epithet { get; set; } = string.Empty;

    /// <summary>Краткое описание веры.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Миф основания.</summary>
    public string FoundingMyth { get; set; } = string.Empty;

    /// <summary>Мировой сид, от которого построена религия.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Индекс расы (0+), если вера связана с расой.</summary>
    public int RaceIndex { get; set; }

    /// <summary>Название расы.</summary>
    public string RaceName { get; set; } = string.Empty;

    /// <summary>Фракция, к которой тяготеет вера.</summary>
    public FactionId Faction { get; set; }

    /// <summary>Сид города или станции, где вера укоренилась.</summary>
    public ulong CitySeed { get; set; }

    /// <summary>Строгость веры 0…1000 (сколько требуют с верующего).</summary>
    public int Purity { get; set; }

    /// <summary>Воинственность 0…1000.</summary>
    public int Militancy { get; set; }

    /// <summary>Мистичность 0…1000.</summary>
    public int Mysticism { get; set; }

    /// <summary>Миссионерство 0…1000.</summary>
    public int Missionary { get; set; }

    /// <summary>Ставка десятины в permille от оборота верующего (0…300).</summary>
    public int TithePermille { get; set; }

    /// <summary>Пантеон (может быть пустым у научного атеизма).</summary>
    public List<DeityDef> Deities { get; set; } = new();

    /// <summary>Догматы веры.</summary>
    public List<DogmaDef> Dogmas { get; set; } = new();

    /// <summary>Ценности веры.</summary>
    public List<string> Values { get; set; } = new();

    /// <summary>Табу веры.</summary>
    public List<string> Taboos { get; set; } = new();

    /// <summary>Праздники календаря.</summary>
    public List<HolidayDef> Holidays { get; set; } = new();

    /// <summary>Обряды религии.</summary>
    public List<RitualDef> Rituals { get; set; } = new();

    /// <summary>Священный символ.</summary>
    public SacredSymbolDef Symbol { get; set; } = new();

    /// <summary>Предпочитаемые виды организаций.</summary>
    public List<ReligionOrganizationKind> PreferredOrganizations { get; set; } = new();

    /// <summary>Возвращает божество по идентификатору или <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор божества.</param>
    public DeityDef? FindDeity(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        for (int i = 0; i < Deities.Count; i++)
        {
            if (string.Equals(Deities[i].Id, id, StringComparison.Ordinal))
            {
                return Deities[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает обряд по типу или <see langword="null"/>.</summary>
    /// <param name="kind">Тип обряда.</param>
    public RitualDef? FindRitual(RitualKind kind)
    {
        for (int i = 0; i < Rituals.Count; i++)
        {
            if (Rituals[i].Kind == kind)
            {
                return Rituals[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает праздник, активный в указанный день года, или <see langword="null"/>.</summary>
    /// <param name="dayOfYear">День года 0…359.</param>
    public HolidayDef? FindActiveHoliday(int dayOfYear)
    {
        int day = ((dayOfYear % ReligionLimits.DaysPerYear) + ReligionLimits.DaysPerYear) % ReligionLimits.DaysPerYear;
        for (int i = 0; i < Holidays.Count; i++)
        {
            HolidayDef holiday = Holidays[i];
            int offset = (day - holiday.DayOfYear + ReligionLimits.DaysPerYear) % ReligionLimits.DaysPerYear;
            if (offset < holiday.DurationDays)
            {
                return holiday;
            }
        }

        return null;
    }

    /// <summary>Создаёт глубокую копию религии.</summary>
    public ReligionDef Clone()
    {
        var copy = new ReligionDef
        {
            Id = Id,
            Seed = Seed,
            Archetype = Archetype,
            Name = Name,
            Epithet = Epithet,
            Description = Description,
            FoundingMyth = FoundingMyth,
            WorldSeed = WorldSeed,
            RaceIndex = RaceIndex,
            RaceName = RaceName,
            Faction = Faction,
            CitySeed = CitySeed,
            Purity = Purity,
            Militancy = Militancy,
            Mysticism = Mysticism,
            Missionary = Missionary,
            TithePermille = TithePermille,
            Symbol = Symbol is null ? new SacredSymbolDef() : Symbol.Clone(),
        };

        if (Deities is not null)
        {
            for (int i = 0; i < Deities.Count; i++)
            {
                if (Deities[i] is not null)
                {
                    copy.Deities.Add(Deities[i].Clone());
                }
            }
        }

        if (Dogmas is not null)
        {
            for (int i = 0; i < Dogmas.Count; i++)
            {
                if (Dogmas[i] is not null)
                {
                    copy.Dogmas.Add(Dogmas[i].Clone());
                }
            }
        }

        if (Values is not null)
        {
            copy.Values.AddRange(Values);
        }

        if (Taboos is not null)
        {
            copy.Taboos.AddRange(Taboos);
        }

        if (Holidays is not null)
        {
            for (int i = 0; i < Holidays.Count; i++)
            {
                if (Holidays[i] is not null)
                {
                    copy.Holidays.Add(Holidays[i].Clone());
                }
            }
        }

        if (Rituals is not null)
        {
            for (int i = 0; i < Rituals.Count; i++)
            {
                if (Rituals[i] is not null)
                {
                    copy.Rituals.Add(Rituals[i].Clone());
                }
            }
        }

        if (PreferredOrganizations is not null)
        {
            copy.PreferredOrganizations.AddRange(PreferredOrganizations);
        }

        return copy;
    }

    /// <summary>Нормализует религию: перечисления, строки, списки, пантеон, календарь и обряды.</summary>
    public void Normalize()
    {
        if (!Enum.IsDefined(Archetype))
        {
            Archetype = ReligionArchetype.Monotheism;
        }

        if (!Enum.IsDefined(Faction))
        {
            Faction = FactionId.FreeTradersGuild;
        }

        RaceIndex = Math.Clamp(RaceIndex, 0, 4096);
        Purity = Math.Clamp(Purity, 0, 1000);
        Militancy = Math.Clamp(Militancy, 0, 1000);
        Mysticism = Math.Clamp(Mysticism, 0, 1000);
        Missionary = Math.Clamp(Missionary, 0, 1000);
        TithePermille = Math.Clamp(TithePermille, 0, 300);
        Name = ReligionTextRules.Limit(Name, ReligionLimits.MaxNameLength, "Безымянная вера");
        Epithet = ReligionTextRules.Limit(Epithet, 96, string.Empty);
        Description = ReligionTextRules.Limit(Description, ReligionLimits.MaxTextLength, string.Empty);
        FoundingMyth = ReligionTextRules.Limit(FoundingMyth, ReligionLimits.MaxTextLength, string.Empty);
        RaceName = ReligionTextRules.Limit(RaceName, 48, "неизвестная раса");

        Symbol ??= new SacredSymbolDef();
        Symbol.Normalize();

        var deities = new List<DeityDef>();
        var seenDeityIds = new HashSet<string>(StringComparer.Ordinal);
        if (Deities is not null)
        {
            for (int i = 0; i < Deities.Count && deities.Count < ReligionLimits.MaxDeities; i++)
            {
                DeityDef? deity = Deities[i];
                if (deity is null)
                {
                    continue;
                }

                deity.Normalize(Deities.Count, i);
                if (seenDeityIds.Add(deity.Id))
                {
                    deities.Add(deity);
                }
            }
        }

        Deities = deities;
        for (int i = 0; i < Deities.Count; i++)
        {
            Deities[i].Normalize(Deities.Count, i);
        }

        var dogmas = new List<DogmaDef>();
        var seenDogmaIds = new HashSet<string>(StringComparer.Ordinal);
        if (Dogmas is not null)
        {
            for (int i = 0; i < Dogmas.Count && dogmas.Count < ReligionLimits.MaxDogmas; i++)
            {
                DogmaDef? dogma = Dogmas[i];
                if (dogma is null)
                {
                    continue;
                }

                dogma.Normalize(i);
                if (seenDogmaIds.Add(dogma.Id))
                {
                    dogmas.Add(dogma);
                }
            }
        }

        Dogmas = dogmas;
        Values = ReligionTextRules.NormalizeList(Values, ReligionLimits.MaxValues, 48);
        Taboos = ReligionTextRules.NormalizeList(Taboos, ReligionLimits.MaxTaboos, 96);

        var holidays = new List<HolidayDef>();
        var seenHolidayIds = new HashSet<string>(StringComparer.Ordinal);
        if (Holidays is not null)
        {
            for (int i = 0; i < Holidays.Count && holidays.Count < ReligionLimits.MaxHolidays; i++)
            {
                HolidayDef? holiday = Holidays[i];
                if (holiday is null)
                {
                    continue;
                }

                holiday.Normalize(i);
                if (seenHolidayIds.Add(holiday.Id))
                {
                    holidays.Add(holiday);
                }
            }
        }

        holidays.Sort(static (left, right) => left.DayOfYear != right.DayOfYear
            ? left.DayOfYear.CompareTo(right.DayOfYear)
            : string.CompareOrdinal(left.Id, right.Id));
        Holidays = holidays;

        var rituals = new List<RitualDef>();
        var seenRitualKinds = new HashSet<RitualKind>();
        if (Rituals is not null)
        {
            for (int i = 0; i < Rituals.Count && rituals.Count < ReligionLimits.MaxRituals; i++)
            {
                RitualDef? ritual = Rituals[i];
                if (ritual is null)
                {
                    continue;
                }

                ritual.Normalize(i);
                if (seenRitualKinds.Add(ritual.Kind))
                {
                    rituals.Add(ritual);
                }
            }
        }

        rituals.Sort(static (left, right) => left.Kind.CompareTo(right.Kind));
        Rituals = rituals;

        var organizations = new List<ReligionOrganizationKind>();
        if (PreferredOrganizations is not null)
        {
            for (int i = 0; i < PreferredOrganizations.Count; i++)
            {
                ReligionOrganizationKind kind = PreferredOrganizations[i];
                if (Enum.IsDefined(kind) && !organizations.Contains(kind))
                {
                    organizations.Add(kind);
                }
            }
        }

        PreferredOrganizations = organizations;

        if (Id == 0UL)
        {
            Id = Seed == 0UL ? 1UL : Seed;
        }
    }
}

/// <summary>Подстановка плейсхолдеров и безопасные преобразования текста религиозного модуля.</summary>
public static class ReligionText
{
    /// <summary>
    /// Подставляет плейсхолдеры <c>{religion}</c>, <c>{deity}</c>, <c>{org}</c>, <c>{player}</c>
    /// в шаблон.
    /// </summary>
    /// <param name="template">Шаблон реплики.</param>
    /// <param name="religion">Религия (может быть <see langword="null"/>).</param>
    /// <param name="deity">Имя божества; пусто — название религии.</param>
    /// <param name="organization">Название организации.</param>
    /// <param name="player">Имя игрока; пусто — «пилот».</param>
    /// <returns>Готовая строка без незаполненных известных плейсхолдеров.</returns>
    public static string Format(
        string? template,
        ReligionDef? religion = null,
        string? deity = null,
        string? organization = null,
        string? player = null)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return string.Empty;
        }

        string religionName = religion is null ? "вера" : religion.Name;
        string deityName = string.IsNullOrWhiteSpace(deity) ? religionName : deity.Trim();
        string orgName = string.IsNullOrWhiteSpace(organization) ? religionName : organization.Trim();
        string playerName = string.IsNullOrWhiteSpace(player) ? "пилот" : player.Trim();

        string result = template
            .Replace("{religion}", religionName, StringComparison.Ordinal)
            .Replace("{deity}", deityName, StringComparison.Ordinal)
            .Replace("{org}", orgName, StringComparison.Ordinal)
            .Replace("{player}", playerName, StringComparison.Ordinal);
        return result.Trim();
    }
}

/// <summary>Внутренние правила нормализации строк, списков и цветов.</summary>
internal static class ReligionTextRules
{
    /// <summary>Обрезает строку и подставляет запасной текст для пустой.</summary>
    /// <param name="value">Исходная строка.</param>
    /// <param name="maxLength">Максимальная длина.</param>
    /// <param name="fallback">Запасной текст.</param>
    internal static string Limit(string? value, int maxLength, string fallback)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return fallback;
        }

        return text.Length <= maxLength ? text : text[..maxLength];
    }

    /// <summary>Нормализует список строк: обрезка, удаление пустых и дубликатов, лимит.</summary>
    /// <param name="source">Исходный список.</param>
    /// <param name="maxCount">Максимальное число элементов.</param>
    /// <param name="maxLength">Максимальная длина строки.</param>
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

    /// <summary>Проверяет цвет формата <c>#RRGGBB</c> и возвращает запасной при ошибке.</summary>
    /// <param name="value">Проверяемый цвет.</param>
    /// <param name="fallback">Запасной цвет.</param>
    internal static string NormalizeColor(string? value, string fallback)
    {
        string text = (value ?? string.Empty).Trim().ToUpperInvariant();
        if (text.Length != 7 || text[0] != '#')
        {
            return fallback;
        }

        for (int i = 1; i < text.Length; i++)
        {
            char c = text[i];
            bool hex = (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F');
            if (!hex)
            {
                return fallback;
            }
        }

        return text;
    }
}
