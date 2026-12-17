using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Sectants;

/// <summary>Запас одного сорта пряности.</summary>
public sealed class SpiceStockEntry
{
    /// <summary>Идентификатор пряности.</summary>
    public string SpiceId { get; set; } = string.Empty;

    /// <summary>Текущий запас в единицах.</summary>
    public int Stock { get; set; }

    /// <summary>Всего украдено единиц.</summary>
    public int Stolen { get; set; }

    /// <summary>Всего продано/куплено единиц.</summary>
    public int Traded { get; set; }

    /// <summary>Возвращает копию записи.</summary>
    public SpiceStockEntry Clone() => new()
    {
        SpiceId = SpiceId ?? string.Empty,
        Stock = Stock,
        Stolen = Stolen,
        Traded = Traded,
    };
}

/// <summary>Состояние пряности как ресурса-валюты (data-only DTO).</summary>
public sealed class SpiceState
{
    /// <summary>Максимальный запас одного сорта (защита от повреждённых сохранений).</summary>
    public const int MaxStockPerSpice = 1_000_000;

    /// <summary>Запасы пряности в порядке каталога.</summary>
    public List<SpiceStockEntry> Stock { get; set; } = new();

    /// <summary>Кредитов получено продажей пряности всего.</summary>
    public long CreditsEarned { get; set; }

    /// <summary>Изъято контрабандной пряности всего.</summary>
    public int SeizedUnits { get; set; }

    /// <summary>Всего актов добычи.</summary>
    public int Harvests { get; set; }

    /// <summary>Возвращает нормализованную глубокую копию состояния.</summary>
    public SpiceState Clone()
    {
        var copy = new SpiceState
        {
            CreditsEarned = CreditsEarned,
            SeizedUnits = SeizedUnits,
            Harvests = Harvests,
        };
        if (Stock is not null)
        {
            foreach (SpiceStockEntry entry in Stock)
            {
                if (entry is not null)
                {
                    copy.Stock.Add(entry.Clone());
                }
            }
        }

        copy.Normalize();
        return copy;
    }

    /// <summary>Находит запись о пряности или <see langword="null"/>.</summary>
    public SpiceStockEntry? Find(string? spiceId)
    {
        if (string.IsNullOrEmpty(spiceId) || Stock is null)
        {
            return null;
        }

        for (int i = 0; i < Stock.Count; i++)
        {
            SpiceStockEntry entry = Stock[i];
            if (entry is not null && string.Equals(entry.SpiceId, spiceId, StringComparison.Ordinal))
            {
                return entry;
            }
        }

        return null;
    }

    /// <summary>Приводит состояние к допустимому виду.</summary>
    public void Normalize()
    {
        CreditsEarned = Math.Clamp(CreditsEarned, 0L, 1_000_000_000_000L);
        SeizedUnits = Math.Clamp(SeizedUnits, 0, int.MaxValue);
        Harvests = Math.Clamp(Harvests, 0, int.MaxValue);

        var byId = new Dictionary<string, SpiceStockEntry>(StringComparer.Ordinal);
        if (Stock is not null)
        {
            foreach (SpiceStockEntry entry in Stock)
            {
                if (entry is null || SpiceCatalog.Find(entry.SpiceId) is null)
                {
                    continue;
                }

                entry.SpiceId ??= string.Empty;
                entry.Stock = Math.Clamp(entry.Stock, 0, MaxStockPerSpice);
                entry.Stolen = Math.Clamp(entry.Stolen, 0, int.MaxValue);
                entry.Traded = Math.Clamp(entry.Traded, 0, int.MaxValue);
                if (!byId.ContainsKey(entry.SpiceId))
                {
                    byId[entry.SpiceId] = entry;
                }
            }
        }

        var normalized = new List<SpiceStockEntry>(byId.Count);
        for (int i = 0; i < SpiceCatalog.Count; i++)
        {
            SpiceDefinition def = SpiceCatalog.All[i];
            if (byId.TryGetValue(def.Id, out SpiceStockEntry? entry))
            {
                normalized.Add(entry);
            }
        }

        Stock = normalized;
    }
}