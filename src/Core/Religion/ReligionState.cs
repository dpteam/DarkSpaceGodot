using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Religion;

/// <summary>Сводка состояния религий мира для будущего снимка и сети.</summary>
/// <param name="WorldSeed">Мировой сид.</param>
/// <param name="EpochDay">Абсолютный день мира.</param>
/// <param name="ContentVersion">Версия контента каталога.</param>
/// <param name="ReligionCount">Число религий.</param>
/// <param name="OrganizationCount">Число организаций.</param>
/// <param name="FaithProfileCount">Число профилей веры.</param>
/// <param name="RelationCount">Число записей матрицы отношений.</param>
/// <param name="Digest">Детерминированный дайджест состояния для сравнения.</param>
public sealed record ReligionSnapshot(
    ulong WorldSeed,
    long EpochDay,
    int ContentVersion,
    int ReligionCount,
    int OrganizationCount,
    int FaithProfileCount,
    int RelationCount,
    ulong Digest);

/// <summary>
/// Состояние религий мира: религии, организации, матрица отношений и профили веры.
/// </summary>
/// <remarks>
/// Контейнер — чистые данные: он не связан с тиком симуляции мира, снимками полёта, UI и сетью.
/// Полностью восстанавливается из <c>ReligionSaveState</c> (JSON, схема 1).
/// </remarks>
public sealed class ReligionState
{
    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Версия контента каталога.</summary>
    public int ContentVersion { get; set; } = ReligionSeeds.ContentVersion;

    /// <summary>Абсолютный день мира.</summary>
    public long EpochDay { get; set; }

    /// <summary>Религии мира.</summary>
    public List<ReligionDef> Religions { get; set; } = new();

    /// <summary>Религиозные организации.</summary>
    public List<ReligionOrg> Organizations { get; set; } = new();

    /// <summary>Матрица отношений между религиями.</summary>
    public ReligionRelations Relations { get; set; } = new();

    /// <summary>Профили веры NPC и жителей.</summary>
    public List<FaithProfile> FaithProfiles { get; set; } = new();

    /// <summary>Находит религию по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор религии.</param>
    public ReligionDef? FindReligion(ulong id)
    {
        for (int i = 0; i < Religions.Count; i++)
        {
            if (Religions[i].Id == id)
            {
                return Religions[i];
            }
        }

        return null;
    }

    /// <summary>Находит организацию по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор организации.</param>
    public ReligionOrg? FindOrganization(ulong id)
    {
        for (int i = 0; i < Organizations.Count; i++)
        {
            if (Organizations[i].OrgId == id)
            {
                return Organizations[i];
            }
        }

        return null;
    }

    /// <summary>Находит профиль веры по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор профиля.</param>
    public FaithProfile? FindFaith(ulong id)
    {
        for (int i = 0; i < FaithProfiles.Count; i++)
        {
            if (FaithProfiles[i].ProfileId == id)
            {
                return FaithProfiles[i];
            }
        }

        return null;
    }

    /// <summary>Добавляет религию, отклоняя дубликат идентификатора.</summary>
    /// <param name="religion">Религия.</param>
    /// <returns>Результат со значением или отказ <see cref="ReligionErrorCode.InvalidParameter"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="religion"/> равен <see langword="null"/>.</exception>
    public ReligionResult<ReligionDef> AddReligion(ReligionDef religion)
    {
        ArgumentNullException.ThrowIfNull(religion);
        religion.Normalize();
        if (FindReligion(religion.Id) is not null)
        {
            return ReligionResult<ReligionDef>.Fail(
                ReligionErrorCode.InvalidParameter,
                "Религия с таким идентификатором уже добавлена.");
        }

        Religions.Add(religion);
        return ReligionResult<ReligionDef>.Ok(religion);
    }

    /// <summary>Регистрирует организацию, отклоняя дубликат идентификатора.</summary>
    /// <param name="organization">Организация.</param>
    /// <returns>Результат со значением или отказ <see cref="ReligionErrorCode.InvalidParameter"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="organization"/> равен <see langword="null"/>.</exception>
    public ReligionResult<ReligionOrg> RegisterOrganization(ReligionOrg organization)
    {
        ArgumentNullException.ThrowIfNull(organization);
        organization.Normalize();
        if (FindOrganization(organization.OrgId) is not null)
        {
            return ReligionResult<ReligionOrg>.Fail(
                ReligionErrorCode.InvalidParameter,
                "Организация с таким идентификатором уже зарегистрирована.");
        }

        Organizations.Add(organization);
        return ReligionResult<ReligionOrg>.Ok(organization);
    }

    /// <summary>Прикрепляет профиль веры, отклоняя дубликат идентификатора.</summary>
    /// <param name="profile">Профиль веры.</param>
    /// <returns>Результат со значением или отказ <see cref="ReligionErrorCode.InvalidParameter"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="profile"/> равен <see langword="null"/>.</exception>
    public ReligionResult<FaithProfile> AttachFaith(FaithProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        profile.Normalize();
        if (FindFaith(profile.ProfileId) is not null)
        {
            return ReligionResult<FaithProfile>.Fail(
                ReligionErrorCode.InvalidParameter,
                "Профиль веры с таким идентификатором уже добавлен.");
        }

        FaithProfiles.Add(profile);
        return ReligionResult<FaithProfile>.Ok(profile);
    }

    /// <summary>Продвигает абсолютный день мира на указанное число дней (не меньше нуля).</summary>
    /// <param name="days">Число дней (может быть отрицательным).</param>
    public void AdvanceDays(int days)
    {
        EpochDay = Math.Max(0L, EpochDay + days);
    }

    /// <summary>
    /// Достраивает матрицу отношений для всех пар религий мира и обновляет союзы и конфликты организаций.
    /// </summary>
    public void RefreshDiplomacy()
    {
        for (int i = 0; i < Religions.Count; i++)
        {
            for (int j = i + 1; j < Religions.Count; j++)
            {
                ReligionDef first = Religions[i];
                ReligionDef second = Religions[j];
                if (first.Id == second.Id)
                {
                    continue;
                }

                if (Relations.Get(first.Id, second.Id) is null)
                {
                    int score = ReligionRelationsRules.BaseScore(first.Archetype, second.Archetype);
                    ReligionRelationKind kind = ReligionRelationsRules.KindFromScore(score);
                    Relations.Set(first.Id, second.Id, score, ReligionRelationsRules.ReasonFor(kind), EpochDay);
                }
            }
        }

        for (int i = 0; i < Organizations.Count; i++)
        {
            ReligionOrg organization = Organizations[i];
            organization.Politics.Allies.Clear();
            organization.Politics.Conflicts.Clear();
            for (int j = 0; j < Religions.Count; j++)
            {
                ReligionDef other = Religions[j];
                if (other.Id == organization.ReligionId)
                {
                    continue;
                }

                ReligionRelationKind kind = Relations.GetKind(organization.ReligionId, other.Id);
                if (kind == ReligionRelationKind.Allied)
                {
                    organization.Politics.Allies.Add(other.Id);
                }
                else if (kind is ReligionRelationKind.Hostile or ReligionRelationKind.Anathema)
                {
                    organization.Politics.Conflicts.Add(other.Id);
                }
            }

            organization.Politics.Normalize();
        }
    }

    /// <summary>Создаёт сводку состояния с детерминированным дайджестом.</summary>
    public ReligionSnapshot CaptureSnapshot()
    {
        ulong digest = SeedHelper.Combine(
            WorldSeed,
            (ulong)EpochDay,
            (ulong)(uint)ContentVersion,
            (ulong)(uint)Religions.Count,
            (ulong)(uint)Organizations.Count,
            (ulong)(uint)FaithProfiles.Count,
            (ulong)(uint)Relations.Count);
        for (int i = 0; i < Religions.Count; i++)
        {
            digest = ReligionSeeds.Mix(digest ^ ReligionSeeds.Mix(Religions[i].Id + (ulong)(uint)i));
        }

        for (int i = 0; i < Organizations.Count; i++)
        {
            digest = ReligionSeeds.Mix(digest ^ ReligionSeeds.Mix(Organizations[i].OrgId + ((ulong)(uint)i << 1)));
        }

        for (int i = 0; i < FaithProfiles.Count; i++)
        {
            digest = ReligionSeeds.Mix(digest ^ ReligionSeeds.Mix(FaithProfiles[i].ProfileId + ((ulong)(uint)i << 2)));
        }

        return new ReligionSnapshot(
            WorldSeed,
            EpochDay,
            ContentVersion,
            Religions.Count,
            Organizations.Count,
            FaithProfiles.Count,
            Relations.Count,
            digest == 0UL ? 1UL : digest);
    }

    /// <summary>Создаёт глубокую нормализованную копию состояния.</summary>
    public ReligionState Clone()
    {
        var copy = new ReligionState
        {
            WorldSeed = WorldSeed,
            ContentVersion = ContentVersion,
            EpochDay = EpochDay,
            Relations = Relations is null ? new ReligionRelations() : Relations.Clone(),
        };
        if (Religions is not null)
        {
            for (int i = 0; i < Religions.Count; i++)
            {
                if (Religions[i] is not null)
                {
                    copy.Religions.Add(Religions[i].Clone());
                }
            }
        }

        if (Organizations is not null)
        {
            for (int i = 0; i < Organizations.Count; i++)
            {
                if (Organizations[i] is not null)
                {
                    copy.Organizations.Add(Organizations[i].Clone());
                }
            }
        }

        if (FaithProfiles is not null)
        {
            for (int i = 0; i < FaithProfiles.Count; i++)
            {
                if (FaithProfiles[i] is not null)
                {
                    copy.FaithProfiles.Add(FaithProfiles[i].Clone());
                }
            }
        }

        copy.Normalize();
        return copy;
    }

    /// <summary>Нормализует состояние: коллекции, дубликаты, лимиты и матрицу отношений.</summary>
    public void Normalize()
    {
        ContentVersion = ReligionSeeds.ContentVersion;
        EpochDay = Math.Max(0L, EpochDay);
        Relations ??= new ReligionRelations();
        Relations.Normalize();

        var religions = new List<ReligionDef>();
        var seenReligions = new HashSet<ulong>();
        if (Religions is not null)
        {
            for (int i = 0; i < Religions.Count; i++)
            {
                ReligionDef? religion = Religions[i];
                if (religion is null)
                {
                    continue;
                }

                religion.Normalize();
                if (seenReligions.Add(religion.Id))
                {
                    religions.Add(religion);
                }
            }
        }

        Religions = religions;

        var organizations = new List<ReligionOrg>();
        var seenOrgs = new HashSet<ulong>();
        if (Organizations is not null)
        {
            for (int i = 0; i < Organizations.Count; i++)
            {
                ReligionOrg? organization = Organizations[i];
                if (organization is null)
                {
                    continue;
                }

                organization.Normalize();
                if (seenOrgs.Add(organization.OrgId))
                {
                    organizations.Add(organization);
                }
            }
        }

        Organizations = organizations;

        var profiles = new List<FaithProfile>();
        var seenProfiles = new HashSet<ulong>();
        if (FaithProfiles is not null)
        {
            for (int i = 0; i < FaithProfiles.Count; i++)
            {
                FaithProfile? profile = FaithProfiles[i];
                if (profile is null)
                {
                    continue;
                }

                profile.Normalize();
                if (seenProfiles.Add(profile.ProfileId))
                {
                    profiles.Add(profile);
                }
            }
        }

        FaithProfiles = profiles;
    }
}

/// <summary>Детерминированная фабрика базового состояния религий мира.</summary>
public static class ReligionStateFactory
{
    private const int FactionCount = 6;
    private const int FaithsPerReligion = 2;

    /// <summary>
    /// Создаёт базовое состояние: по одной религии и организации на фракцию, матрицу отношений,
    /// союзы/конфликты организаций и по два профиля веры на религию.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <returns>Новое нормализованное состояние.</returns>
    public static ReligionState Create(ulong worldSeed)
    {
        ulong root = ReligionSeeds.Root(worldSeed, ReligionSeeds.ContentVersion);
        var state = new ReligionState
        {
            WorldSeed = worldSeed,
            ContentVersion = ReligionSeeds.ContentVersion,
            EpochDay = 0L,
        };

        for (int i = 0; i < FactionCount; i++)
        {
            FactionId faction = (FactionId)i;
            ulong factionKey = (ulong)(uint)(i + 1);
            ulong religionSeed = NonZero(ReligionSeeds.For(root, ReligionSeedPurpose.ReligionId, factionKey, 100L, 0));
            ulong citySeed = ReligionSeeds.For(root, ReligionSeedPurpose.NamePick, factionKey, 200L, 0);
            ReligionDef religion = ReligionGenerator.Generate(new ReligionGenerationRequest
            {
                WorldSeed = worldSeed,
                ReligionSeed = religionSeed,
                RaceIndex = i,
                Faction = faction,
                CitySeed = citySeed,
            });
            state.AddReligion(religion);

            ulong orgSeed = NonZero(ReligionSeeds.For(root, ReligionSeedPurpose.OrgId, religion.Id, 0L, 0));
            ReligionOrg organization = ReligionOrgGenerator.Generate(new ReligionOrgGenerationRequest
            {
                WorldSeed = worldSeed,
                Religion = religion,
                CitySeed = citySeed,
                OrgSeed = orgSeed,
            });
            state.RegisterOrganization(organization);

            for (int k = 0; k < FaithsPerReligion; k++)
            {
                ulong faithSeed = NonZero(ReligionSeeds.For(root, ReligionSeedPurpose.FaithId, religion.Id, k, 0));
                FaithProfile profile = FaithProfileGenerator.Generate(new FaithGenerationRequest
                {
                    WorldSeed = worldSeed,
                    FaithSeed = faithSeed,
                    Religion = religion,
                    RaceIndex = (religion.RaceIndex + k) % 97,
                });
                state.AttachFaith(profile);
            }
        }

        state.Relations = ReligionRelations.Build(state.Religions);
        state.RefreshDiplomacy();
        state.Normalize();
        return state;
    }

    private static ulong NonZero(ulong value) => value == 0UL ? 1UL : value;
}

/// <summary>Краткое текстовое описание религии для логов и летописи.</summary>
public static class ReligionSummary
{
    /// <summary>Возвращает строку вида «Название (архетип): божества, обряды, праздники».</summary>
    /// <param name="religion">Религия.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="religion"/> равен <see langword="null"/>.</exception>
    public static string Describe(ReligionDef religion)
    {
        ArgumentNullException.ThrowIfNull(religion);
        string deityNames = religion.Deities.Count == 0
            ? "без божеств"
            : string.Join(", ", CollectDeityNames(religion));
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{religion.Name} ({religion.Archetype}): {deityNames}; обрядов: {religion.Rituals.Count}; праздников: {religion.Holidays.Count}");
    }

    private static List<string> CollectDeityNames(ReligionDef religion)
    {
        var names = new List<string>();
        for (int i = 0; i < religion.Deities.Count && i < 4; i++)
        {
            names.Add(religion.Deities[i].Name);
        }

        return names;
    }
}
