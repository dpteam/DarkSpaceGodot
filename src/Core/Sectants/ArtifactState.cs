using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Sectants;

/// <summary>Сохранённая запись об артефакте.</summary>
public sealed class ArtifactRecord
{
    /// <summary>Идентификатор артефакта.</summary>
    public string ArtifactId { get; set; } = string.Empty;

    /// <summary>Владелец до находки/кражи.</summary>
    public ArtifactOwnerKind Owner { get; set; } = ArtifactOwnerKind.Neutral;

    /// <summary>Артефакт добыт кражей.</summary>
    public bool IsStolen { get; set; }

    /// <summary>Артефакт выставлен трофеем в колонии или базе.</summary>
    public bool IsTrophy { get; set; }

    /// <summary>Артефакт продан.</summary>
    public bool IsSold { get; set; }

    /// <summary>Идентификатор колонии/базы для трофея.</summary>
    public string ColonyId { get; set; } = string.Empty;

    /// <summary>Игровая секунда находки/кражи.</summary>
    public long DiscoveredSecond { get; set; }

    /// <summary>Возвращает копию записи.</summary>
    public ArtifactRecord Clone() => new()
    {
        ArtifactId = ArtifactId ?? string.Empty,
        Owner = Owner,
        IsStolen = IsStolen,
        IsTrophy = IsTrophy,
        IsSold = IsSold,
        ColonyId = ColonyId ?? string.Empty,
        DiscoveredSecond = DiscoveredSecond,
    };

    /// <summary>Нормализует запись.</summary>
    public void Normalize()
    {
        ArtifactId ??= string.Empty;
        ColonyId ??= string.Empty;
        DiscoveredSecond = Math.Max(0L, DiscoveredSecond);
        if (!Enum.IsDefined(Owner))
        {
            Owner = ArtifactOwnerKind.Neutral;
        }

        if (IsSold)
        {
            IsTrophy = false;
            ColonyId = string.Empty;
        }
    }
}

/// <summary>Состояние артефактов, трофеев и засад (data-only DTO).</summary>
public sealed class ArtifactState
{
    /// <summary>Максимальное число хранимых записей об артефактах.</summary>
    public const int MaxRecords = 256;

    /// <summary>Записи об артефактах в порядке каталога.</summary>
    public List<ArtifactRecord> Records { get; set; } = new();

    /// <summary>Всего украдено артефактов.</summary>
    public int StolenCount { get; set; }

    /// <summary>Всего выставлено трофеев.</summary>
    public int TrophyCount { get; set; }

    /// <summary>Всего найдено засад пиратов.</summary>
    public int AmbushCount { get; set; }

    /// <summary>Всего сканирований планет.</summary>
    public int ScanCount { get; set; }

    /// <summary>Возвращает нормализованную глубокую копию состояния.</summary>
    public ArtifactState Clone()
    {
        var copy = new ArtifactState
        {
            StolenCount = StolenCount,
            TrophyCount = TrophyCount,
            AmbushCount = AmbushCount,
            ScanCount = ScanCount,
        };
        if (Records is not null)
        {
            foreach (ArtifactRecord record in Records)
            {
                if (record is not null)
                {
                    copy.Records.Add(record.Clone());
                }
            }
        }

        copy.Normalize();
        return copy;
    }

    /// <summary>Находит запись об артефакте или <see langword="null"/>.</summary>
    public ArtifactRecord? Find(string? artifactId)
    {
        if (string.IsNullOrEmpty(artifactId) || Records is null)
        {
            return null;
        }

        for (int i = 0; i < Records.Count; i++)
        {
            ArtifactRecord record = Records[i];
            if (record is not null && string.Equals(record.ArtifactId, artifactId, StringComparison.Ordinal))
            {
                return record;
            }
        }

        return null;
    }

    /// <summary>Приводит состояние к допустимому виду.</summary>
    public void Normalize()
    {
        StolenCount = Math.Clamp(StolenCount, 0, int.MaxValue);
        TrophyCount = Math.Clamp(TrophyCount, 0, int.MaxValue);
        AmbushCount = Math.Clamp(AmbushCount, 0, int.MaxValue);
        ScanCount = Math.Clamp(ScanCount, 0, int.MaxValue);

        var byId = new Dictionary<string, ArtifactRecord>(StringComparer.Ordinal);
        if (Records is not null)
        {
            foreach (ArtifactRecord record in Records)
            {
                if (record is null)
                {
                    continue;
                }

                record.Normalize();
                if (ArtifactCatalog.Find(record.ArtifactId) is null)
                {
                    continue;
                }

                if (!byId.ContainsKey(record.ArtifactId))
                {
                    byId[record.ArtifactId] = record;
                }
            }
        }

        var normalized = new List<ArtifactRecord>(byId.Count);
        for (int i = 0; i < ArtifactCatalog.Count; i++)
        {
            ArtifactDefinition def = ArtifactCatalog.All[i];
            if (byId.TryGetValue(def.Id, out ArtifactRecord? record))
            {
                normalized.Add(record);
            }
        }

        while (normalized.Count > MaxRecords)
        {
            normalized.RemoveAt(normalized.Count - 1);
        }

        Records = normalized;
    }
}