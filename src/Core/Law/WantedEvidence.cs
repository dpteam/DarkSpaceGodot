using System;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Law;

/// <summary>
/// Запись доказательства розыска. Сумма <see cref="RemainingMilli"/> всех записей и есть
/// текущий «жар» розыска: запись живёт до истечения срока или до полного затухания.
/// </summary>
public sealed class WantedEvidence
{
    /// <summary>Детерминированный идентификатор записи.</summary>
    public ulong EvidenceId { get; set; }

    /// <summary>Причина розыска.</summary>
    public WantedReason Reason { get; set; }

    /// <summary>Тип доказательства.</summary>
    public WantedEvidenceKind Kind { get; set; }

    /// <summary>Категория свидетеля (<see cref="WitnessKind.None"/>, если свидетелей нет).</summary>
    public WitnessKind Witness { get; set; }

    /// <summary>Место правонарушения.</summary>
    public LawAreaKind Area { get; set; }

    /// <summary>Юрисдикция, в которой записан инцидент.</summary>
    public LawJurisdictionKind Jurisdiction { get; set; }

    /// <summary>Фракция, ведущая розыск (если известна).</summary>
    public FactionId? Faction { get; set; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; set; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; set; }

    /// <summary>Метка места (станция, поселение, сектор) для журнала.</summary>
    public string LocationLabel { get; set; } = string.Empty;

    /// <summary>Базовая тяжесть записи в милли-единицах.</summary>
    public int BaseSeverityMilli { get; set; }

    /// <summary>Оставшаяся тяжесть записи в милли-единицах (уменьшается затуханием).</summary>
    public int RemainingMilli { get; set; }

    /// <summary>Число свидетелей инцидента.</summary>
    public int WitnessCount { get; set; }

    /// <summary>Число камер инцидента.</summary>
    public int CameraCount { get; set; }

    /// <summary>Игровая секунда записи.</summary>
    public long CreatedSecond { get; set; }

    /// <summary>Игровая секунда истечения записи (включительно до неё запись живёт).</summary>
    public long ExpiresSecond { get; set; }

    /// <summary>Создаёт глубокую копию записи.</summary>
    public WantedEvidence Clone() => new()
    {
        EvidenceId = EvidenceId,
        Reason = Reason,
        Kind = Kind,
        Witness = Witness,
        Area = Area,
        Jurisdiction = Jurisdiction,
        Faction = Faction,
        GalaxyIndex = GalaxyIndex,
        SystemIndex = SystemIndex,
        LocationLabel = LocationLabel,
        BaseSeverityMilli = BaseSeverityMilli,
        RemainingMilli = RemainingMilli,
        WitnessCount = WitnessCount,
        CameraCount = CameraCount,
        CreatedSecond = CreatedSecond,
        ExpiresSecond = ExpiresSecond,
    };

    /// <summary>Нормализует поля записи: клампы тяжести/индексов/метки, порядок создания.</summary>
    public void Normalize()
    {
        if (!Enum.IsDefined(Reason))
        {
            Reason = WantedReason.Trespassing;
        }

        if (!Enum.IsDefined(Kind))
        {
            Kind = WantedEvidenceKind.StationLog;
        }

        if (!Enum.IsDefined(Witness))
        {
            Witness = WitnessKind.None;
        }

        if (!Enum.IsDefined(Area))
        {
            Area = LawAreaKind.SystemSpace;
        }

        if (!Enum.IsDefined(Jurisdiction))
        {
            Jurisdiction = LawJurisdictionKind.Frontier;
        }

        if (Faction.HasValue && !Enum.IsDefined(Faction.Value))
        {
            Faction = null;
        }

        GalaxyIndex = Math.Max(0, GalaxyIndex);
        SystemIndex = Math.Max(0, SystemIndex);
        LocationLabel = (LocationLabel ?? string.Empty).Trim();
        if (LocationLabel.Length > 64)
        {
            LocationLabel = LocationLabel[..64];
        }

        BaseSeverityMilli = Math.Clamp(BaseSeverityMilli, 0, (int)WantedConfig.MaxHeatMilli);
        RemainingMilli = Math.Clamp(RemainingMilli, 0, BaseSeverityMilli);
        WitnessCount = Math.Clamp(WitnessCount, 0, 256);
        CameraCount = Math.Clamp(CameraCount, 0, 256);
        CreatedSecond = Math.Max(0L, CreatedSecond);
        ExpiresSecond = Math.Max(CreatedSecond, ExpiresSecond);
    }
}
