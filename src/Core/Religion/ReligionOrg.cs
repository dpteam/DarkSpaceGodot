using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Religion;

/// <summary>Слот духовенства: ранг, численность и влияние внутри организации.</summary>
public sealed class ClergySlot
{
    /// <summary>Ранг.</summary>
    public ClergyRank Rank { get; set; }

    /// <summary>Численность служителей ранга.</summary>
    public int Count { get; set; }

    /// <summary>Влияние ранга внутри организации 0…1000.</summary>
    public int Influence { get; set; }

    /// <summary>Копия слота.</summary>
    public ClergySlot Clone() => new() { Rank = Rank, Count = Count, Influence = Influence };

    /// <summary>Нормализует слот: перечисление и клампы.</summary>
    public void Normalize()
    {
        if (!Enum.IsDefined(Rank))
        {
            Rank = ClergyRank.Novice;
        }

        Count = Math.Clamp(Count, 0, 1_000_000);
        Influence = Math.Clamp(Influence, 0, 1000);
    }
}

/// <summary>Экономика религиозной организации: десятина, пожертвования, земли и расходы.</summary>
public sealed class ReligionEconomy
{
    /// <summary>Ставка десятины в permille (0…300).</summary>
    public int TithePermille { get; set; }

    /// <summary>Казна в кредитах.</summary>
    public int TreasuryCredits { get; set; }

    /// <summary>Пожертвования за месяц в кредитах.</summary>
    public int DonationsPerMonth { get; set; }

    /// <summary>Земли и угодья в условных участках (0…1000).</summary>
    public int LandHoldings { get; set; }

    /// <summary>Доход от торговли и ремесла за месяц в кредитах.</summary>
    public int TradeIncome { get; set; }

    /// <summary>Расходы на содержание за месяц в кредитах.</summary>
    public int Upkeep { get; set; }

    /// <summary>Чистый месячный доход.</summary>
    public int NetIncome => DonationsPerMonth + TradeIncome - Upkeep;

    /// <summary>Копия экономики.</summary>
    public ReligionEconomy Clone() => new()
    {
        TithePermille = TithePermille,
        TreasuryCredits = TreasuryCredits,
        DonationsPerMonth = DonationsPerMonth,
        LandHoldings = LandHoldings,
        TradeIncome = TradeIncome,
        Upkeep = Upkeep,
    };

    /// <summary>Нормализует экономику: клампы величин.</summary>
    public void Normalize()
    {
        TithePermille = Math.Clamp(TithePermille, 0, 300);
        TreasuryCredits = Math.Clamp(TreasuryCredits, 0, 100_000_000);
        DonationsPerMonth = Math.Clamp(DonationsPerMonth, 0, 10_000_000);
        LandHoldings = Math.Clamp(LandHoldings, 0, 1000);
        TradeIncome = Math.Clamp(TradeIncome, 0, 10_000_000);
        Upkeep = Math.Clamp(Upkeep, 0, 10_000_000);
    }
}

/// <summary>Политика религиозной организации: влияние, союзы и конфликты.</summary>
public sealed class ReligionPolitics
{
    /// <summary>Влияние на фракцию и город 0…1000.</summary>
    public int Influence { get; set; }

    /// <summary>Согласие с линией фракции −1000…+1000.</summary>
    public int FactionAlignment { get; set; }

    /// <summary>Влияние в конкретном городе или на станции 0…1000.</summary>
    public int CityInfluence { get; set; }

    /// <summary>Религии-союзники (идентификаторы).</summary>
    public List<ulong> Allies { get; set; } = new();

    /// <summary>Религии-конфликты (идентификаторы).</summary>
    public List<ulong> Conflicts { get; set; } = new();

    /// <summary>Признание организации властью.</summary>
    public bool IsEstablished { get; set; }

    /// <summary>Копия политики.</summary>
    public ReligionPolitics Clone()
    {
        var copy = new ReligionPolitics
        {
            Influence = Influence,
            FactionAlignment = FactionAlignment,
            CityInfluence = CityInfluence,
            IsEstablished = IsEstablished,
        };
        if (Allies is not null)
        {
            copy.Allies.AddRange(Allies);
        }

        if (Conflicts is not null)
        {
            copy.Conflicts.AddRange(Conflicts);
        }

        return copy;
    }

    /// <summary>Нормализует политику: клампы и упорядоченные уникальные списки.</summary>
    public void Normalize()
    {
        Influence = Math.Clamp(Influence, 0, 1000);
        FactionAlignment = Math.Clamp(FactionAlignment, -1000, 1000);
        CityInfluence = Math.Clamp(CityInfluence, 0, 1000);
        Allies = NormalizeIds(Allies);
        Conflicts = NormalizeIds(Conflicts);
        for (int i = Allies.Count - 1; i >= 0; i--)
        {
            if (Conflicts.Contains(Allies[i]))
            {
                Allies.RemoveAt(i);
            }
        }
    }

    private static List<ulong> NormalizeIds(List<ulong>? source)
    {
        var result = new List<ulong>();
        if (source is null)
        {
            return result;
        }

        var seen = new HashSet<ulong>();
        for (int i = 0; i < source.Count && result.Count < 64; i++)
        {
            if (source[i] != 0UL && seen.Add(source[i]))
            {
                result.Add(source[i]);
            }
        }

        result.Sort();
        return result;
    }
}

/// <summary>Запись о скандале: тяжесть, день и попытка замять.</summary>
public sealed class ReligionScandal
{
    /// <summary>Идентификатор записи.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Заголовок скандала.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Подробности.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>День мира.</summary>
    public long Day { get; set; }

    /// <summary>Тяжесть 0…1000.</summary>
    public int Severity { get; set; }

    /// <summary>Скандал замят (правда скрыта от общины).</summary>
    public bool CoveredUp { get; set; }

    /// <summary>Копия записи.</summary>
    public ReligionScandal Clone() => new()
    {
        Id = Id,
        Title = Title,
        Text = Text,
        Day = Day,
        Severity = Severity,
        CoveredUp = CoveredUp,
    };

    /// <summary>Нормализует запись: строки и клампы.</summary>
    /// <param name="fallbackIndex">Индекс для восстановления пустого идентификатора.</param>
    public void Normalize(int fallbackIndex = 0)
    {
        Id = ReligionTextRules.Limit(Id, 48, string.Create(CultureInfo.InvariantCulture, $"scandal-{fallbackIndex}"));
        Title = ReligionTextRules.Limit(Title, 96, "Скандал");
        Text = ReligionTextRules.Limit(Text, 240, string.Empty);
        Severity = Math.Clamp(Severity, 0, 1000);
    }
}

/// <summary>Отношение организации к расе.</summary>
public sealed class RaceFaithView
{
    /// <summary>Индекс расы.</summary>
    public int RaceIndex { get; set; }

    /// <summary>Название расы.</summary>
    public string RaceName { get; set; } = string.Empty;

    /// <summary>Отношение −1000…+1000.</summary>
    public int Attitude { get; set; }

    /// <summary>Заметка о причинах отношения.</summary>
    public string Note { get; set; } = string.Empty;

    /// <summary>Копия отношения.</summary>
    public RaceFaithView Clone() => new()
    {
        RaceIndex = RaceIndex,
        RaceName = RaceName,
        Attitude = Attitude,
        Note = Note,
    };

    /// <summary>Нормализует отношение: клампы и строки.</summary>
    public void Normalize()
    {
        RaceIndex = Math.Clamp(RaceIndex, 0, 4096);
        RaceName = ReligionTextRules.Limit(RaceName, 48, "неизвестная раса");
        Attitude = Math.Clamp(Attitude, -1000, 1000);
        Note = ReligionTextRules.Limit(Note, 96, string.Empty);
    }
}

/// <summary>
/// Религиозная организация: храм, собор, монастырь, секта или миссионерский орден.
/// </summary>
/// <remarks>
/// Организация — данные: духовенство, экономика, политика, святость, скандалы и отношения к расам.
/// Она не связана с узлами Godot и воспроизводится генератором по <c>(worldSeed, religion, citySeed)</c>.
/// </remarks>
public sealed class ReligionOrg
{
    /// <summary>Детерминированный идентификатор организации.</summary>
    public ulong OrgId { get; set; }

    /// <summary>Сид генерации организации.</summary>
    public ulong Seed { get; set; }

    /// <summary>Идентификатор религии.</summary>
    public ulong ReligionId { get; set; }

    /// <summary>Название религии для текста.</summary>
    public string ReligionName { get; set; } = string.Empty;

    /// <summary>Вид организации.</summary>
    public ReligionOrganizationKind Kind { get; set; }

    /// <summary>Название организации.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Сид города или станции.</summary>
    public ulong CitySeed { get; set; }

    /// <summary>Фракция, на земле которой стоит организация.</summary>
    public FactionId Faction { get; set; }

    /// <summary>Число прихожан.</summary>
    public int Followers { get; set; }

    /// <summary>Число послушников вне рангов.</summary>
    public int Novices { get; set; }

    /// <summary>Структура духовенства по рангам.</summary>
    public List<ClergySlot> Clergy { get; set; } = new();

    /// <summary>Экономика организации.</summary>
    public ReligionEconomy Economy { get; set; } = new();

    /// <summary>Политика организации.</summary>
    public ReligionPolitics Politics { get; set; } = new();

    /// <summary>Святость 0…1000.</summary>
    public int Sanctity { get; set; }

    /// <summary>Коррупция 0…1000.</summary>
    public int Corruption { get; set; }

    /// <summary>Организация открыта для новых верующих.</summary>
    public bool IsOpen { get; set; }

    /// <summary>Миссионерская активность 0…1000.</summary>
    public int MissionaryActivity { get; set; }

    /// <summary>Политика по отношению к разыскиваемому игроку.</summary>
    public WantedFaithPolicy WantedPolicy { get; set; }

    /// <summary>Отношение к игроку −1000…+1000.</summary>
    public int AttitudeToPlayer { get; set; }

    /// <summary>Отношения к расам.</summary>
    public List<RaceFaithView> RaceViews { get; set; } = new();

    /// <summary>Скандалы и расследования.</summary>
    public List<ReligionScandal> Scandals { get; set; } = new();

    /// <summary>Общая численность духовенства всех рангов.</summary>
    public int TotalClergy
    {
        get
        {
            int total = 0;
            for (int i = 0; i < Clergy.Count; i++)
            {
                total += Clergy[i].Count;
            }

            return total;
        }
    }

    /// <summary>Возвращает численность служителей указанного ранга.</summary>
    /// <param name="rank">Ранг.</param>
    public int GetClergyCount(ClergyRank rank)
    {
        for (int i = 0; i < Clergy.Count; i++)
        {
            if (Clergy[i].Rank == rank)
            {
                return Clergy[i].Count;
            }
        }

        return 0;
    }

    /// <summary>Добавляет скандал и применяет его последствия к святости и коррупции.</summary>
    /// <param name="scandal">Запись скандала.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="scandal"/> равен <see langword="null"/>.</exception>
    public void AddScandal(ReligionScandal scandal)
    {
        ArgumentNullException.ThrowIfNull(scandal);
        scandal.Normalize(Scandals.Count);
        Scandals.Add(scandal);
        if (Scandals.Count > ReligionOrgRules.MaxScandals)
        {
            Scandals.RemoveAt(0);
        }

        ReligionOrgRules.ApplyScandal(this, scandal);
    }

    /// <summary>Копия организации.</summary>
    public ReligionOrg Clone()
    {
        var copy = new ReligionOrg
        {
            OrgId = OrgId,
            Seed = Seed,
            ReligionId = ReligionId,
            ReligionName = ReligionName,
            Kind = Kind,
            Name = Name,
            CitySeed = CitySeed,
            Faction = Faction,
            Followers = Followers,
            Novices = Novices,
            Economy = Economy is null ? new ReligionEconomy() : Economy.Clone(),
            Politics = Politics is null ? new ReligionPolitics() : Politics.Clone(),
            Sanctity = Sanctity,
            Corruption = Corruption,
            IsOpen = IsOpen,
            MissionaryActivity = MissionaryActivity,
            WantedPolicy = WantedPolicy,
            AttitudeToPlayer = AttitudeToPlayer,
        };

        if (Clergy is not null)
        {
            for (int i = 0; i < Clergy.Count; i++)
            {
                if (Clergy[i] is not null)
                {
                    copy.Clergy.Add(Clergy[i].Clone());
                }
            }
        }

        if (RaceViews is not null)
        {
            for (int i = 0; i < RaceViews.Count; i++)
            {
                if (RaceViews[i] is not null)
                {
                    copy.RaceViews.Add(RaceViews[i].Clone());
                }
            }
        }

        if (Scandals is not null)
        {
            for (int i = 0; i < Scandals.Count; i++)
            {
                if (Scandals[i] is not null)
                {
                    copy.Scandals.Add(Scandals[i].Clone());
                }
            }
        }

        return copy;
    }

    /// <summary>Нормализует организацию: перечисления, строки, списки и клампы.</summary>
    public void Normalize()
    {
        if (!Enum.IsDefined(Kind))
        {
            Kind = ReligionOrganizationKind.Shrine;
        }

        if (!Enum.IsDefined(Faction))
        {
            Faction = FactionId.FreeTradersGuild;
        }

        if (!Enum.IsDefined(WantedPolicy))
        {
            WantedPolicy = WantedFaithPolicy.Neutral;
        }

        Name = ReligionTextRules.Limit(Name, ReligionLimits.MaxNameLength, "Безымянный храм");
        ReligionName = ReligionTextRules.Limit(ReligionName, ReligionLimits.MaxNameLength, "вера");
        Followers = Math.Clamp(Followers, 0, 10_000_000);
        Novices = Math.Clamp(Novices, 0, 1_000_000);
        Sanctity = Math.Clamp(Sanctity, 0, 1000);
        Corruption = Math.Clamp(Corruption, 0, 1000);
        MissionaryActivity = Math.Clamp(MissionaryActivity, 0, 1000);
        AttitudeToPlayer = Math.Clamp(AttitudeToPlayer, -1000, 1000);
        Economy ??= new ReligionEconomy();
        Economy.Normalize();
        Politics ??= new ReligionPolitics();
        Politics.Normalize();

        var clergy = new List<ClergySlot>();
        var seenRanks = new HashSet<ClergyRank>();
        if (Clergy is not null)
        {
            for (int i = 0; i < Clergy.Count; i++)
            {
                ClergySlot? slot = Clergy[i];
                if (slot is null)
                {
                    continue;
                }

                slot.Normalize();
                if (seenRanks.Add(slot.Rank))
                {
                    clergy.Add(slot);
                }
            }
        }

        clergy.Sort(static (left, right) => left.Rank.CompareTo(right.Rank));
        Clergy = clergy;

        var views = new List<RaceFaithView>();
        var seenRaces = new HashSet<int>();
        if (RaceViews is not null)
        {
            for (int i = 0; i < RaceViews.Count && views.Count < 64; i++)
            {
                RaceFaithView? view = RaceViews[i];
                if (view is null)
                {
                    continue;
                }

                view.Normalize();
                if (seenRaces.Add(view.RaceIndex))
                {
                    views.Add(view);
                }
            }
        }

        views.Sort(static (left, right) => left.RaceIndex.CompareTo(right.RaceIndex));
        RaceViews = views;

        var scandals = new List<ReligionScandal>();
        if (Scandals is not null)
        {
            for (int i = 0; i < Scandals.Count; i++)
            {
                ReligionScandal? scandal = Scandals[i];
                if (scandal is null)
                {
                    continue;
                }

                scandal.Normalize(i);
                scandals.Add(scandal);
            }
        }

        if (scandals.Count > ReligionOrgRules.MaxScandals)
        {
            scandals.RemoveRange(0, scandals.Count - ReligionOrgRules.MaxScandals);
        }

        Scandals = scandals;
        if (OrgId == 0UL)
        {
            OrgId = Seed == 0UL ? 1UL : Seed;
        }
    }
}

/// <summary>Правила экономики, политики и скандалов религиозных организаций.</summary>
public static class ReligionOrgRules
{
    /// <summary>Максимальное число записей о скандалах, хранимых организацией.</summary>
    public const int MaxScandals = 24;

    /// <summary>Считает десятину с оборота в кредитах.</summary>
    /// <param name="credits">Оборот или сумма сделки.</param>
    /// <param name="tithePermille">Ставка десятины в permille.</param>
    public static int TitheAmount(int credits, int tithePermille)
    {
        int safeCredits = Math.Clamp(credits, 0, 100_000_000);
        int safeRate = Math.Clamp(tithePermille, 0, 300);
        return safeCredits * safeRate / 1000;
    }

    /// <summary>Применяет скандал к святости и коррупции организации.</summary>
    /// <param name="organization">Организация.</param>
    /// <param name="scandal">Скандал.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="organization"/> или <paramref name="scandal"/> равны <see langword="null"/>.</exception>
    public static void ApplyScandal(ReligionOrg organization, ReligionScandal scandal)
    {
        ArgumentNullException.ThrowIfNull(organization);
        ArgumentNullException.ThrowIfNull(scandal);
        int severity = Math.Clamp(scandal.Severity, 0, 1000);
        if (scandal.CoveredUp)
        {
            organization.Sanctity = Math.Clamp(organization.Sanctity - (severity / 4), 0, 1000);
            organization.Corruption = Math.Clamp(organization.Corruption + (severity / 2), 0, 1000);
        }
        else
        {
            organization.Sanctity = Math.Clamp(organization.Sanctity - (severity / 2), 0, 1000);
            organization.Corruption = Math.Clamp(organization.Corruption + (severity / 3), 0, 1000);
        }
    }

    /// <summary>Выводит политику организации по отношению к разыскиваемому игроку.</summary>
    /// <param name="religion">Религия.</param>
    /// <param name="sanctity">Святость организации 0…1000.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="religion"/> равен <see langword="null"/>.</exception>
    public static WantedFaithPolicy WantedPolicyFor(ReligionDef religion, int sanctity)
    {
        ArgumentNullException.ThrowIfNull(religion);
        int holy = Math.Clamp(sanctity, 0, 1000);
        if (religion.Militancy >= 700 && holy >= 500)
        {
            return WantedFaithPolicy.Hunt;
        }

        if (religion.Militancy >= 500 && holy >= 300)
        {
            return WantedFaithPolicy.Report;
        }

        if (religion.Mysticism >= 600
            || religion.Archetype is ReligionArchetype.VoidCult or ReligionArchetype.Syncretism or ReligionArchetype.PilgrimWay)
        {
            return WantedFaithPolicy.Shelter;
        }

        return WantedFaithPolicy.Neutral;
    }

    /// <summary>Считает отношение организации к игроку по вере и розыску.</summary>
    /// <param name="religion">Религия.</param>
    /// <param name="believer">Профиль веры игрока или NPC.</param>
    /// <param name="playerWantedLevel">Уровень розыска игрока (0…6).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="religion"/> или <paramref name="believer"/> равны <see langword="null"/>.</exception>
    public static int AttitudeToPlayer(ReligionDef religion, FaithProfile believer, int playerWantedLevel)
    {
        ArgumentNullException.ThrowIfNull(religion);
        ArgumentNullException.ThrowIfNull(believer);
        int shared = believer.ReligionId == religion.Id ? 250 : 0;
        int devotion = believer.EffectiveDevotion / 5;
        int purity = (1000 - religion.Purity) / 10;
        int wanted = Math.Clamp(playerWantedLevel, 0, 6) * 90;
        int heresy = believer.IsHeretic ? -150 : 0;
        return Math.Clamp(shared + devotion + purity - wanted + heresy, -1000, 1000);
    }

    /// <summary>Считает святость по коррупции и последнему скандалу.</summary>
    /// <param name="baseSanctity">Базовая святость.</param>
    /// <param name="corruption">Коррупция 0…1000.</param>
    /// <param name="scandalSeverity">Тяжесть последнего скандала 0…1000.</param>
    public static int SanctityAfter(int baseSanctity, int corruption, int scandalSeverity)
        => Math.Clamp(
            baseSanctity - (Math.Clamp(corruption, 0, 1000) / 2) - (Math.Clamp(scandalSeverity, 0, 1000) / 4),
            0,
            1000);

    /// <summary>Считает месячное пожертвование с прихожан.</summary>
    /// <param name="followers">Число прихожан.</param>
    /// <param name="tithePermille">Ставка десятины в permille.</param>
    public static int MonthlyDonations(int followers, int tithePermille)
    {
        int people = Math.Clamp(followers, 0, 10_000_000);
        int rate = Math.Clamp(tithePermille, 0, 300);
        return people * rate / 100;
    }

    /// <summary>Распределяет духовенство по рангам каталога.</summary>
    /// <param name="totalClergy">Общее число служителей.</param>
    /// <param name="influenceBase">Базовое влияние организации 0…1000.</param>
    /// <returns>Новый список слотов в порядке рангов.</returns>
    public static List<ClergySlot> DistributeClergy(int totalClergy, int influenceBase)
    {
        int total = Math.Clamp(totalClergy, 0, 1_000_000);
        int influence = Math.Clamp(influenceBase, 0, 1000);
        var slots = new List<ClergySlot>(ReligionCatalog.ClergyRanks.Count);
        for (int i = 0; i < ReligionCatalog.ClergyRanks.Count; i++)
        {
            ClergyRankDefinition definition = ReligionCatalog.ClergyRanks[i];
            int count = total == 0 ? 0 : Math.Max(1, total * definition.SharePermille / 1000);
            slots.Add(new ClergySlot
            {
                Rank = definition.Rank,
                Count = count,
                Influence = Math.Clamp(influence + definition.InfluenceBias * 4, 0, 1000),
            });
        }

        return slots;
    }
}
