using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace DarkSpace.Core.Romance;

/// <summary>Сохраняемое состояние модуля романтики (схема 1).</summary>
/// <remarks>
/// <para>
/// JSON сериализуется в camelCase с инвариантной культурой, перечисления — строками.
/// Схема версионируется отдельно от <c>SimulationSnapshot</c> и <c>SaveGame</c>.
/// </para>
/// <para>
/// <see cref="Normalize"/> чинит null-коллекции, дубликаты, отрицательные счётчики,
/// клампит шкалы и длины; битые связи отбрасываются. Битые данные не роняют загрузку:
/// <see cref="TryFromJson"/> возвращает <see langword="false"/>.
/// </para>
/// </remarks>
public sealed class RomanceSaveState
{
    /// <summary>Текущая версия схемы.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимум связей в сохранении.</summary>
    public const int MaxBonds = 256;

    /// <summary>Версия схемы.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Версия контента.</summary>
    public int ContentVersion { get; set; } = RomanceSeeds.ContentVersion;

    /// <summary>Версия правил.</summary>
    public int RulesetVersion { get; set; } = RomanceSeeds.RulesetVersion;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Текущая игровая секунда.</summary>
    public long CurrentSecond { get; set; }

    /// <summary>Всего действий.</summary>
    public int TotalActions { get; set; }

    /// <summary>Всего подарков.</summary>
    public int TotalGifts { get; set; }

    /// <summary>Всего свиданий.</summary>
    public int TotalDates { get; set; }

    /// <summary>Всего разрывов.</summary>
    public int TotalBreakups { get; set; }

    /// <summary>Всего браков.</summary>
    public int TotalMarriages { get; set; }

    /// <summary>Всего кооперативных приглашений.</summary>
    public int TotalInvites { get; set; }

    /// <summary>Романтические связи.</summary>
    public List<RomanceRelationship> Bonds { get; set; } = new();

    /// <summary>Кооперативное состояние.</summary>
    public RomanceCoopState Coop { get; set; } = new();

    /// <summary>Возвращает копию состояния.</summary>
    public RomanceSaveState Clone()
    {
        var copy = new RomanceSaveState
        {
            SchemaVersion = SchemaVersion,
            ContentVersion = ContentVersion,
            RulesetVersion = RulesetVersion,
            WorldSeed = WorldSeed,
            CurrentSecond = CurrentSecond,
            TotalActions = TotalActions,
            TotalGifts = TotalGifts,
            TotalDates = TotalDates,
            TotalBreakups = TotalBreakups,
            TotalMarriages = TotalMarriages,
            TotalInvites = TotalInvites,
            Coop = Coop.Clone(),
        };
        for (int i = 0; i < Bonds.Count; i++)
        {
            copy.Bonds.Add(Bonds[i].Clone());
        }

        return copy;
    }

    /// <summary>Возвращает нормализованную копию (для ремонта при загрузке).</summary>
    public RomanceSaveState Clamped()
    {
        RomanceSaveState copy = Clone();
        copy.Normalize();
        return copy;
    }

    /// <summary>Нормализует состояние: версии, счётчики, связи, кооп.</summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        ContentVersion = ContentVersion <= 0 ? RomanceSeeds.ContentVersion : ContentVersion;
        RulesetVersion = RulesetVersion <= 0 ? RomanceSeeds.RulesetVersion : RulesetVersion;
        CurrentSecond = Math.Max(0L, CurrentSecond);
        TotalActions = RomanceJson.Clamp(TotalActions, 0, 100000000);
        TotalGifts = RomanceJson.Clamp(TotalGifts, 0, 100000000);
        TotalDates = RomanceJson.Clamp(TotalDates, 0, 100000000);
        TotalBreakups = RomanceJson.Clamp(TotalBreakups, 0, 100000000);
        TotalMarriages = RomanceJson.Clamp(TotalMarriages, 0, 100000000);
        TotalInvites = RomanceJson.Clamp(TotalInvites, 0, 100000000);

        Bonds ??= new List<RomanceRelationship>();
        var bonds = new List<RomanceRelationship>(Bonds.Count);
        var seen = new HashSet<ulong>();
        for (int i = 0; i < Bonds.Count && bonds.Count < MaxBonds; i++)
        {
            RomanceRelationship? bond = Bonds[i];
            if (bond is null || bond.TargetId == 0UL)
            {
                continue;
            }

            bond.Normalize();
            ulong key = SeedKey(bond.OwnerId, bond.TargetId);
            if (!seen.Add(key))
            {
                continue;
            }

            bonds.Add(bond);
        }

        Bonds = bonds;
        Coop ??= new RomanceCoopState();
        Coop.Normalize();
        if (Coop.CurrentSecond > CurrentSecond)
        {
            CurrentSecond = Coop.CurrentSecond;
        }
    }

    /// <summary>Возвращает связь по владельцу и цели или <see langword="null"/>.</summary>
    /// <param name="ownerId">Владелец.</param>
    /// <param name="targetId">Цель.</param>
    public RomanceRelationship? FindBond(ulong ownerId, ulong targetId)
    {
        for (int i = 0; i < Bonds.Count; i++)
        {
            if (Bonds[i].OwnerId == ownerId && Bonds[i].TargetId == targetId)
            {
                return Bonds[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает связь, создавая её при отсутствии.</summary>
    /// <param name="ownerId">Владелец.</param>
    /// <param name="targetId">Цель.</param>
    /// <param name="targetKind">Тип цели.</param>
    /// <param name="targetName">Имя цели.</param>
    /// <param name="second">Игровая секунда.</param>
    public RomanceRelationship GetOrCreateBond(
        ulong ownerId,
        ulong targetId,
        RomanceTargetKind targetKind,
        string targetName,
        long second)
    {
        RomanceRelationship? existing = FindBond(ownerId, targetId);
        if (existing is not null)
        {
            return existing;
        }

        if (Bonds.Count >= MaxBonds)
        {
            Bonds.RemoveAt(0);
        }

        var bond = new RomanceRelationship(
            ownerId,
            targetId,
            targetKind,
            targetName,
            SeedKey(ownerId, targetId))
        {
            CreatedSecond = Math.Max(0L, second),
            LastTickSecond = Math.Max(0L, second),
        };
        bond.Normalize();
        Bonds.Add(bond);
        return bond;
    }

    /// <summary>Сериализует состояние в JSON.</summary>
    /// <param name="state">Состояние.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(RomanceSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state, RomanceJson.Options);
    }

    /// <summary>Десериализует состояние из JSON с проверкой схемы.</summary>
    /// <param name="json">JSON.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON битый или схема не поддерживается.</exception>
    public static RomanceSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое состояние романтики.");
        }

        RomanceSaveState? state;
        try
        {
            state = JsonSerializer.Deserialize<RomanceSaveState>(json, RomanceJson.Options);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Состояние романтики повреждено.", ex);
        }

        if (state is null)
        {
            throw new InvalidDataException("Состояние романтики не удалось прочитать.");
        }

        if (state.SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException("Неподдерживаемая версия схемы романтики.");
        }

        state.Normalize();
        return state;
    }

    /// <summary>Пытается загрузить состояние, возвращая <see langword="false"/> для битых данных.</summary>
    /// <param name="json">JSON (может быть <see langword="null"/>).</param>
    /// <param name="state">Восстановленное состояние или <see langword="null"/>.</param>
    public static bool TryFromJson(string? json, out RomanceSaveState? state)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            state = FromJson(json);
            return true;
        }
        catch (InvalidDataException)
        {
            state = null;
            return false;
        }
        catch (NotSupportedException)
        {
            state = null;
            return false;
        }
    }

    private static ulong SeedKey(ulong ownerId, ulong targetId)
    {
        ulong key = DarkSpace.Core.Utils.SeedHelper.Combine(ownerId, targetId);
        return key == 0UL ? 1UL : key;
    }
}
