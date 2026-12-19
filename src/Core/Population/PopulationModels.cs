using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Population;

/// <summary>
/// Входные параметры населённого места для планирования населения.
/// </summary>
/// <remarks>
/// Все поля — данные; <see cref="PopulationRules.BuildPlan"/> нормализует диапазоны и выводит
/// <see cref="SiteSeed"/> из <see cref="WorldSeed"/> и параметров, если он не задан явно.
/// Один и тот же запрос всегда даёт идентичный <see cref="PopulationPlan"/>.
/// </remarks>
public sealed class PopulationSiteRequest
{
    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Явный сид места; 0 — вывести из параметров запроса детерминированно.</summary>
    public ulong SiteSeed { get; init; }

    /// <summary>Стабильный строковый ключ места (например, имя станции или id города).</summary>
    public string SiteId { get; init; } = string.Empty;

    /// <summary>Отображаемое название места для карточек/UI; пусто — выводится из типа.</summary>
    public string SiteName { get; init; } = string.Empty;

    /// <summary>Тип населённого места.</summary>
    public PopulationSiteKind SiteKind { get; init; } = PopulationSiteKind.Station;

    /// <summary>Специализация станции/города (может быть <see cref="PopulationStationType.None"/>).</summary>
    public PopulationStationType StationType { get; init; } = PopulationStationType.None;

    /// <summary>Правящая/основная фракция места.</summary>
    public FactionId FactionId { get; init; } = FactionId.FreeTradersGuild;

    /// <summary>Индекс культуры/диалекта (0+, клампится в 0…4095).</summary>
    public int CultureId { get; init; }

    /// <summary>Индекс религии/прихода (0+, клампится в 0…4095).</summary>
    public int ReligionId { get; init; }

    /// <summary>Технологический уровень места 0…10 (клампится).</summary>
    public int TechLevel { get; init; } = 5;

    /// <summary>Биом планеты-хозяина/окружения.</summary>
    public PlanetType Biome { get; init; } = PlanetType.Rocky;

    /// <summary>Характер атмосферы/среды.</summary>
    public PopulationAtmosphere Atmosphere { get; init; } = PopulationAtmosphere.Breathable;

    /// <summary>Богатство места 0…100 (клампится).</summary>
    public int Wealth { get; init; } = 50;

    /// <summary>Торговая активность 0…100 (клампится).</summary>
    public int Trade { get; init; } = 50;

    /// <summary>Открытость миграции/притоку чужих 0…100 (клампится).</summary>
    public int Migration { get; init; } = 25;

    /// <summary>Идентификатор основного квартала для фокуса (отрицательный — все кварталы).</summary>
    public int PrimaryDistrictId { get; init; } = -1;

    /// <summary>Признак закрытого/карантинного места (снижает число рас и визитёров).</summary>
    public bool IsClosed { get; init; }

    /// <summary>
    /// Множитель плотности населения: 0 — <see cref="PopulationDensity.DefaultMultiplier"/> (~200×),
    /// 1 — legacy-состав (24/48/96 слотов) без тирового множителя.
    /// </summary>
    public int ResidentMultiplier { get; init; }
}

/// <summary>Доля расы в населении места и связанные с ней языковые/общинные данные.</summary>
public sealed class PopulationRaceShare
{
    internal PopulationRaceShare(
        RaceArchetype archetype,
        int raceIndex,
        string raceName,
        string label,
        int sharePermille,
        bool isDominant,
        PopulationPresence presence,
        int languageId,
        ulong languageSeed,
        string languageTag,
        string languageName,
        string cultureNote,
        int preferredDistrictId,
        IReadOnlyList<string> personNames,
        string note)
    {
        Archetype = archetype;
        RaceIndex = raceIndex;
        RaceName = raceName;
        Label = label;
        SharePermille = sharePermille;
        IsDominant = isDominant;
        Presence = presence;
        LanguageId = languageId;
        LanguageSeed = languageSeed;
        LanguageTag = languageTag;
        LanguageName = languageName;
        CultureNote = cultureNote;
        PreferredDistrictId = preferredDistrictId;
        PersonNames = personNames;
        Note = note;
    }

    /// <summary>Архетип расы.</summary>
    public RaceArchetype Archetype { get; }

    /// <summary>Индекс расы (совместим с сидом языка/расы).</summary>
    public int RaceIndex { get; }

    /// <summary>Процедурное название расы.</summary>
    public string RaceName { get; }

    /// <summary>Русская подпись архетипа/расы для UI.</summary>
    public string Label { get; }

    /// <summary>Доля в населении в промилле (сумма по всем расам = 1000).</summary>
    public int SharePermille { get; }

    /// <summary>Доминирующая ли раса в месте.</summary>
    public bool IsDominant { get; }

    /// <summary>Тип присутствия (местная, меньшинство, диаспора, посольство, паломники и т.п.).</summary>
    public PopulationPresence Presence { get; }

    /// <summary>Индекс языка (совпадает с <c>(int)Archetype</c>).</summary>
    public int LanguageId { get; }

    /// <summary>Финальный сид языка расы для языкового модуля.</summary>
    public ulong LanguageSeed { get; }

    /// <summary>Тег языка для Markov/UI (например, <c>xeno-1-1</c>).</summary>
    public string LanguageTag { get; }

    /// <summary>Русское название наречия расы.</summary>
    public string LanguageName { get; }

    /// <summary>Безопасная культурная заметка (обычаи, ремёсла, без стереотипов).</summary>
    public string CultureNote { get; }

    /// <summary>Идентификатор квартала, где раса представлена сильнее всего (−1 — нет).</summary>
    public int PreferredDistrictId { get; }

    /// <summary>Пул личных имён из языкового генератора расы.</summary>
    public IReadOnlyList<string> PersonNames { get; }

    /// <summary>Пояснение присутствия для UI (без оценок «лучше/хуже»).</summary>
    public string Note { get; }
}

/// <summary>Доля культуры/диалекта в населении места.</summary>
public sealed class PopulationCultureShare
{
    internal PopulationCultureShare(int cultureId, string name, int sharePermille, bool isDominant, string note)
    {
        CultureId = cultureId;
        Name = name;
        SharePermille = sharePermille;
        IsDominant = isDominant;
        Note = note;
    }

    /// <summary>Индекс культуры.</summary>
    public int CultureId { get; }

    /// <summary>Название культуры для UI.</summary>
    public string Name { get; }

    /// <summary>Доля в промилле.</summary>
    public int SharePermille { get; }

    /// <summary>Доминирующая ли культура.</summary>
    public bool IsDominant { get; }

    /// <summary>Безопасная заметка о культуре.</summary>
    public string Note { get; }
}

/// <summary>Доля фракции/политической силы в населении места.</summary>
public sealed class PopulationFactionShare
{
    internal PopulationFactionShare(
        FactionId faction,
        string name,
        int sharePermille,
        bool isRuling,
        PopulationPresence presence,
        string note)
    {
        Faction = faction;
        Name = name;
        SharePermille = sharePermille;
        IsRuling = isRuling;
        Presence = presence;
        Note = note;
    }

    /// <summary>Фракция.</summary>
    public FactionId Faction { get; }

    /// <summary>Название фракции для UI.</summary>
    public string Name { get; }

    /// <summary>Доля влияния/присутствия в промилле.</summary>
    public int SharePermille { get; }

    /// <summary>Является ли фракция основной/правящей в месте.</summary>
    public bool IsRuling { get; }

    /// <summary>Тип присутствия фракции.</summary>
    public PopulationPresence Presence { get; }

    /// <summary>Пояснение для UI.</summary>
    public string Note { get; }
}

/// <summary>Квартал/зона населённого места.</summary>
public sealed class PopulationDistrict
{
    internal PopulationDistrict(
        int id,
        string key,
        string siteKey,
        PopulationDistrictKind kind,
        string name,
        string description,
        int sharePermille,
        RaceArchetype dominantRace,
        string dominantRaceName,
        int floor,
        bool isEnclave,
        int slotStart,
        int slotCount)
    {
        Id = id;
        Key = key;
        SiteKey = siteKey;
        Kind = kind;
        Name = name;
        Description = description;
        SharePermille = sharePermille;
        DominantRace = dominantRace;
        DominantRaceName = dominantRaceName;
        Floor = floor;
        IsEnclave = isEnclave;
        SlotStart = slotStart;
        SlotCount = slotCount;
    }

    /// <summary>Числовой идентификатор квартала внутри места.</summary>
    public int Id { get; }

    /// <summary>Стабильный строковый ключ квартала (для сохранения/состояния).</summary>
    public string Key { get; }

    /// <summary>Ключ населённого места.</summary>
    public string SiteKey { get; }

    /// <summary>Тип квартала.</summary>
    public PopulationDistrictKind Kind { get; }

    /// <summary>Название квартала для UI.</summary>
    public string Name { get; }

    /// <summary>Краткое описание атмосферы квартала.</summary>
    public string Description { get; }

    /// <summary>Доля населения квартала в промилле.</summary>
    public int SharePermille { get; }

    /// <summary>Раса, сильнее всего представленная в квартале.</summary>
    public RaceArchetype DominantRace { get; }

    /// <summary>Название этой расы.</summary>
    public string DominantRaceName { get; }

    /// <summary>Этаж/уровень (0 — нижний; для станций — палуба).</summary>
    public int Floor { get; }

    /// <summary>Является ли квартал общинным анклавом (диаспора/посольство/храм/рынок).</summary>
    public bool IsEnclave { get; }

    /// <summary>Индекс первого слота населения в квартале.</summary>
    public int SlotStart { get; }

    /// <summary>Число слотов населения в квартале.</summary>
    public int SlotCount { get; }

    /// <summary>Число жителей квартала (то же, что <see cref="SlotCount"/>, в терминах плотности).</summary>
    public int ResidentCount => SlotCount;
}

/// <summary>Общинный анклав: диаспора, посольство, храм, рынок или торговый квартал.</summary>
public sealed class PopulationEnclave
{
    internal PopulationEnclave(
        string key,
        PopulationEnclaveKind kind,
        RaceArchetype race,
        string raceName,
        int districtId,
        string districtKey,
        string name,
        string description,
        int influence)
    {
        Key = key;
        Kind = kind;
        Race = race;
        RaceName = raceName;
        DistrictId = districtId;
        DistrictKey = districtKey;
        Name = name;
        Description = description;
        Influence = influence;
    }

    /// <summary>Стабильный ключ анклава для состояния/UI.</summary>
    public string Key { get; }

    /// <summary>Тип анклава.</summary>
    public PopulationEnclaveKind Kind { get; }

    /// <summary>Раса/община анклава.</summary>
    public RaceArchetype Race { get; }

    /// <summary>Название расы/общины.</summary>
    public string RaceName { get; }

    /// <summary>Идентификатор квартала-носителя.</summary>
    public int DistrictId { get; }

    /// <summary>Ключ квартала-носителя.</summary>
    public string DistrictKey { get; }

    /// <summary>Название анклава для UI.</summary>
    public string Name { get; }

    /// <summary>Описание анклава (без токсичных стереотипов).</summary>
    public string Description { get; }

    /// <summary>Влияние/заметность анклава 0…100.</summary>
    public int Influence { get; }
}

/// <summary>Группа гостей/визитёров: паломники, торговцы, сезонные мигранты, редкие или враждебные.</summary>
public sealed class PopulationVisitorGroup
{
    internal PopulationVisitorGroup(
        PopulationPresence presence,
        RaceArchetype race,
        string raceName,
        int count,
        string description,
        string reason)
    {
        Presence = presence;
        Race = race;
        RaceName = raceName;
        Count = count;
        Description = description;
        Reason = reason;
    }

    /// <summary>Тип присутствия группы.</summary>
    public PopulationPresence Presence { get; }

    /// <summary>Раса группы.</summary>
    public RaceArchetype Race { get; }

    /// <summary>Название расы.</summary>
    public string RaceName { get; }

    /// <summary>Оценка численности группы.</summary>
    public int Count { get; }

    /// <summary>Описание группы.</summary>
    public string Description { get; }

    /// <summary>Безопасная причина присутствия (торговля/пилигримы/политика/криминал, не «раса плохая»).</summary>
    public string Reason { get; }
}

/// <summary>Тема культурной/политической/религиозной напряжённости с безопасной формулировкой.</summary>
public sealed class PopulationTension
{
    internal PopulationTension(string topic, string text, string safeCategory, int severity)
    {
        Topic = topic;
        Text = text;
        SafeCategory = safeCategory;
        Severity = severity;
    }

    /// <summary>Краткий ключ темы.</summary>
    public string Topic { get; }

    /// <summary>Безопасный текст для слухов/UI.</summary>
    public string Text { get; }

    /// <summary>Категория: Cultural, Political, Religious или Economic.</summary>
    public string SafeCategory { get; }

    /// <summary>Условная значимость 0…100.</summary>
    public int Severity { get; }
}

/// <summary>Полный демографический план населённого места.</summary>
public sealed class PopulationPlan
{
    internal PopulationPlan(
        ulong rootSeed,
        ulong seed,
        PopulationSiteRequest request,
        string siteKey,
        string siteName,
        PopulationSizeClass sizeClass,
        int slotCount,
        int densityMultiplier,
        int densityTierPermille,
        int floorCount,
        IReadOnlyList<PopulationRaceShare> races,
        IReadOnlyList<PopulationCultureShare> cultures,
        IReadOnlyList<PopulationFactionShare> factions,
        IReadOnlyList<PopulationDistrict> districts,
        IReadOnlyList<PopulationEnclave> enclaves,
        IReadOnlyList<PopulationVisitorGroup> visitorGroups,
        IReadOnlyList<PopulationTension> tensions,
        IReadOnlyList<PopulationNotableKind> notableKinds)
    {
        RootSeed = rootSeed;
        Seed = seed;
        Request = request;
        SiteKey = siteKey;
        SiteName = siteName;
        SizeClass = sizeClass;
        SlotCount = slotCount;
        DensityMultiplier = densityMultiplier;
        DensityTierPermille = densityTierPermille;
        FloorCount = floorCount;
        Races = races;
        Cultures = cultures;
        Factions = factions;
        Districts = districts;
        Enclaves = enclaves;
        VisitorGroups = visitorGroups;
        Tensions = tensions;
        NotableKinds = notableKinds;
    }

    /// <summary>Корневой сид модуля населения.</summary>
    public ulong RootSeed { get; }

    /// <summary>Сид населённого места.</summary>
    public ulong Seed { get; }

    /// <summary>Исходный запрос (нормализованные поля доступны через свойства ниже).</summary>
    public PopulationSiteRequest Request { get; }

    /// <summary>Стабильный ключ места.</summary>
    public string SiteKey { get; }

    /// <summary>Отображаемое название места.</summary>
    public string SiteName { get; }

    /// <summary>Условный размер места.</summary>
    public PopulationSizeClass SizeClass { get; }

    /// <summary>Число слотов населения (полный набор не хранится в памяти — генерируется по слоту).</summary>
    public int SlotCount { get; }

    /// <summary>
    /// Число жителей места (адресуемых слотов): сотни/тысячи при плотности по умолчанию.
    /// Полный состав не хранится — LOD/стриминг материализует только ближних NPC.
    /// </summary>
    public int ResidentCount => SlotCount;

    /// <summary>Эффективный множитель плотности населения (200 — по умолчанию, 1 — legacy).</summary>
    public int DensityMultiplier { get; }

    /// <summary>Тировый множитель плотности в промилле (1000 в legacy-режиме).</summary>
    public int DensityTierPermille { get; }

    /// <summary>True, если план собран в legacy-плотности (24/48/96 слотов).</summary>
    public bool IsLegacyDensity => DensityMultiplier == PopulationDensity.LegacyMultiplier;

    /// <summary>Число этажей/палуб/уровней.</summary>
    public int FloorCount { get; }

    /// <summary>Расы места в порядке убывания доли.</summary>
    public IReadOnlyList<PopulationRaceShare> Races { get; }

    /// <summary>Культуры/диалекты места.</summary>
    public IReadOnlyList<PopulationCultureShare> Cultures { get; }

    /// <summary>Фракции/политические силы места.</summary>
    public IReadOnlyList<PopulationFactionShare> Factions { get; }

    /// <summary>Кварталы/зоны места.</summary>
    public IReadOnlyList<PopulationDistrict> Districts { get; }

    /// <summary>Общинные анклавы (диаспоры/посольства/храмы/рынки/торговые кварталы).</summary>
    public IReadOnlyList<PopulationEnclave> Enclaves { get; }

    /// <summary>Группы визитёров (паломники/торговцы/сезонные/редкие/враждебные).</summary>
    public IReadOnlyList<PopulationVisitorGroup> VisitorGroups { get; }

    /// <summary>Культурные/политические/религиозные темы напряжённости с безопасными формулировками.</summary>
    public IReadOnlyList<PopulationTension> Tensions { get; }

    /// <summary>Доступные особые роли (посол, жрец, контрабандист, редкий визитёр и т.п.).</summary>
    public IReadOnlyList<PopulationNotableKind> NotableKinds { get; }

    /// <summary>Тип населённого места.</summary>
    public PopulationSiteKind SiteKind => Request.SiteKind;

    /// <summary>Основная фракция места.</summary>
    public FactionId FactionId => Request.FactionId;

    /// <summary>Нормализованный технологический уровень 0…10.</summary>
    public int TechLevel => Math.Clamp(Request.TechLevel, 0, 10);

    /// <summary>Нормализованный биом.</summary>
    public PlanetType Biome => Request.Biome;

    /// <summary>Нормализованная атмосфера.</summary>
    public PopulationAtmosphere Atmosphere => Request.Atmosphere;

    /// <summary>Богатство 0…100.</summary>
    public int Wealth => Math.Clamp(Request.Wealth, 0, 100);

    /// <summary>Торговая активность 0…100.</summary>
    public int Trade => Math.Clamp(Request.Trade, 0, 100);

    /// <summary>Открытость миграции 0…100.</summary>
    public int Migration => Math.Clamp(Request.Migration, 0, 100);

    /// <summary>Доминирующая раса (первая в <see cref="Races"/>).</summary>
    public PopulationRaceShare DominantRace => Races[0];

    /// <summary>Находит долю расы по архетипу или возвращает <see langword="null"/>.</summary>
    /// <param name="archetype">Архетип расы.</param>
    public PopulationRaceShare? FindRace(RaceArchetype archetype)
    {
        for (int i = 0; i < Races.Count; i++)
        {
            if (Races[i].Archetype == archetype)
            {
                return Races[i];
            }
        }

        return null;
    }

    /// <summary>Находит квартал по числовому id или возвращает <see langword="null"/>.</summary>
    /// <param name="districtId">Идентификатор квартала.</param>
    public PopulationDistrict? FindDistrict(int districtId)
    {
        for (int i = 0; i < Districts.Count; i++)
        {
            if (Districts[i].Id == districtId)
            {
                return Districts[i];
            }
        }

        return null;
    }

    /// <summary>Находит квартал по стабильному ключу или возвращает <see langword="null"/>.</summary>
    /// <param name="key">Ключ квартала.</param>
    public PopulationDistrict? FindDistrictByKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        for (int i = 0; i < Districts.Count; i++)
        {
            if (string.Equals(Districts[i].Key, key, StringComparison.Ordinal))
            {
                return Districts[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает группы визитёров указанного типа присутствия.</summary>
    /// <param name="presence">Тип присутствия.</param>
    public IReadOnlyList<PopulationVisitorGroup> VisitorGroupsOf(PopulationPresence presence)
    {
        var result = new List<PopulationVisitorGroup>();
        for (int i = 0; i < VisitorGroups.Count; i++)
        {
            if (VisitorGroups[i].Presence == presence)
            {
                result.Add(VisitorGroups[i]);
            }
        }

        return result.AsReadOnly();
    }

    /// <summary>Находит анклав по ключу или возвращает <see langword="null"/>.</summary>
    /// <param name="key">Ключ анклава.</param>
    public PopulationEnclave? FindEnclave(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        for (int i = 0; i < Enclaves.Count; i++)
        {
            if (string.Equals(Enclaves[i].Key, key, StringComparison.Ordinal))
            {
                return Enclaves[i];
            }
        }

        return null;
    }
}
