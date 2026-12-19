using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Npc;

namespace DarkSpace.Core.Population;

/// <summary>
/// LOD-агрегат населения ячейки/квартала: сколько жителей, кем и в какую смену они являются.
/// </summary>
/// <remarks>
/// Агрегат считается по весам рас/ролей квартала — без создания объектов NPC. Используется
/// для дальнего LOD (сотни/тысячи жителей) и для честного UI («сколько людей в отсеке»),
/// когда полный состав около игрока материализуется построчно (<see cref="PopulationPlanner"/>).
/// </remarks>
public sealed class PopulationCellAggregate
{
    internal PopulationCellAggregate(
        PopulationCell cell,
        int residentCount,
        IReadOnlyList<int> raceCounts,
        IReadOnlyList<int> archetypeCounts,
        int dawnCount,
        int dayCount,
        int eveningCount,
        int nightCount,
        int restCount,
        int sampleSlot)
    {
        CellIndex = cell.Index;
        CellKey = cell.Key;
        DistrictId = cell.DistrictId;
        DistrictKey = cell.DistrictKey;
        DistrictName = cell.DistrictName;
        Floor = cell.Floor;
        ResidentCount = residentCount;
        RaceCounts = raceCounts;
        ArchetypeCounts = archetypeCounts;
        DawnCount = dawnCount;
        DayCount = dayCount;
        EveningCount = eveningCount;
        NightCount = nightCount;
        RestCount = restCount;
        SampleSlot = sampleSlot;
    }

    /// <summary>Индекс ячейки в плане.</summary>
    public int CellIndex { get; }

    /// <summary>Стабильный ключ ячейки (комната/квартал+этаж).</summary>
    public string CellKey { get; }

    /// <summary>Идентификатор квартала.</summary>
    public int DistrictId { get; }

    /// <summary>Ключ квартала.</summary>
    public string DistrictKey { get; }

    /// <summary>Название квартала для UI.</summary>
    public string DistrictName { get; }

    /// <summary>Этаж/палуба.</summary>
    public int Floor { get; }

    /// <summary>Всего жителей в ячейке.</summary>
    public int ResidentCount { get; }

    /// <summary>Число жителей по расам плана (индекс совпадает с <see cref="PopulationPlan.Races"/>).</summary>
    public IReadOnlyList<int> RaceCounts { get; }

    /// <summary>Число жителей по архетипам (индекс совпадает с <see cref="NpcArchetype"/>).</summary>
    public IReadOnlyList<int> ArchetypeCounts { get; }

    /// <summary>Жители утренней смены.</summary>
    public int DawnCount { get; }

    /// <summary>Жители дневной смены.</summary>
    public int DayCount { get; }

    /// <summary>Жители вечерней смены.</summary>
    public int EveningCount { get; }

    /// <summary>Жители ночной смены.</summary>
    public int NightCount { get; }

    /// <summary>Отдыхающие/не работающие в этот час.</summary>
    public int RestCount { get; }

    /// <summary>Детерминированный «представитель» ячейки для дальнего LOD/подсказки.</summary>
    public int SampleSlot { get; }

    /// <summary>Число жителей архетипа.</summary>
    /// <param name="archetype">Архетип NPC.</param>
    public int CountOf(NpcArchetype archetype)
    {
        int index = (int)archetype;
        return index >= 0 && index < ArchetypeCounts.Count ? ArchetypeCounts[index] : 0;
    }

    /// <summary>Число жителей расы по архетипу расы.</summary>
    /// <param name="archetype">Архетип расы.</param>
    /// <param name="plan">План места (для сопоставления индексов рас).</param>
    public int CountOfRace(RaceArchetype archetype, PopulationPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        for (int i = 0; i < plan.Races.Count && i < RaceCounts.Count; i++)
        {
            if (plan.Races[i].Archetype == archetype)
            {
                return RaceCounts[i];
            }
        }

        return 0;
    }

    /// <summary>Короткая строка для HUD/QA: «жителей 2 130 · день 900 · отдых 190».</summary>
    public string ShortLine => string.Create(
        CultureInfo.InvariantCulture,
        $"жителей {ResidentCount} · день {DayCount} · вечер {EveningCount} · ночь {NightCount} · отдых {RestCount}");
}

/// <summary>Считает LOD-агрегаты ячеек по весам рас/ролей без материализации NPC.</summary>
internal static class PopulationAggregateCalculator
{
    private static readonly int ArchetypeCount = Enum.GetValues<NpcArchetype>().Length;

    /// <summary>Строит агрегат ячейки.</summary>
    /// <param name="plan">План места.</param>
    /// <param name="cell">Ячейка/квартал.</param>
    internal static PopulationCellAggregate Build(PopulationPlan plan, PopulationCell cell)
    {
        PopulationDistrict? district = plan.FindDistrict(cell.DistrictId) ?? plan.Districts[0];
        int residents = Math.Max(0, cell.SlotCount);
        int[] raceCounts = residents == 0
            ? new int[plan.Races.Count]
            : PopulationRules.AllocateIntegerShares(residents, PopulationMemberGenerator.RaceWeights(plan, district), 0);
        int[] archetypeCounts = residents == 0
            ? new int[ArchetypeCount]
            : PopulationRules.AllocateIntegerShares(residents, PopulationMemberGenerator.ArchetypeWeights(plan, district), 0);

        int dawn = 0;
        int day = 0;
        int evening = 0;
        int night = 0;
        int rest = 0;
        for (int i = 0; i < archetypeCounts.Length; i++)
        {
            int count = archetypeCounts[i];
            if (count <= 0)
            {
                continue;
            }

            var archetype = (NpcArchetype)i;
            int resting = PopulationMemberGenerator.RestShare(archetype, count);
            rest += resting;
            int working = count - resting;
            switch (PopulationMemberGenerator.ShiftForRole(PopulationCatalog.Role(archetype)))
            {
                case PopulationShift.Dawn:
                    dawn += working;
                    break;
                case PopulationShift.Day:
                    day += working;
                    break;
                case PopulationShift.Evening:
                    evening += working;
                    break;
                default:
                    night += working;
                    break;
            }
        }

        // Представитель ячейки: детерминированное смещение от ключа, чтобы дальний LOD
        // мог материализовать одного жителя без обхода всей ячейки.
        ulong hash = PopulationSeeds.For(
            plan.RootSeed,
            PopulationSeedPurpose.LodPick,
            plan.Seed,
            cell.Index,
            cell.DistrictId);
        int sampleSlot = residents <= 0 ? cell.SlotStart : cell.SlotStart + (int)(hash % (ulong)residents);
        return new PopulationCellAggregate(
            cell,
            residents,
            raceCounts,
            archetypeCounts,
            dawn,
            day,
            evening,
            night,
            rest,
            sampleSlot);
    }
}