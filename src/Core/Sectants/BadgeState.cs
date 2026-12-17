using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Sectants;

/// <summary>Сохранённая степень одного знака отличия.</summary>
public sealed class BadgeDegreeEntry
{
    /// <summary>Идентификатор знака.</summary>
    public string BadgeId { get; set; } = string.Empty;

    /// <summary>Достигнутая степень (1…<see cref="BadgeDefinition.MaxDegree"/>).</summary>
    public int Degree { get; set; }

    /// <summary>Возвращает копию записи.</summary>
    public BadgeDegreeEntry Clone() => new()
    {
        BadgeId = BadgeId ?? string.Empty,
        Degree = Degree,
    };
}

/// <summary>Состояние знаков отличия: баллы и степени (data-only DTO).</summary>
/// <remarks>
/// Нормализация отбрасывает неизвестные знаки, дубликаты и степени вне диапазона,
/// сортирует записи в порядке каталога и зажимает баллы отличия.
/// </remarks>
public sealed class BadgeState
{
    /// <summary>Максимальное число баллов отличия (защита от повреждённых сохранений).</summary>
    public const int MaxDistinctionPoints = 1_000_000;

    /// <summary>Накопленные баллы отличия.</summary>
    public int DistinctionPoints { get; set; }

    /// <summary>Степени знаков в порядке каталога.</summary>
    public List<BadgeDegreeEntry> Degrees { get; set; } = new();

    /// <summary>Возвращает нормализованную глубокую копию состояния.</summary>
    public BadgeState Clone()
    {
        var copy = new BadgeState { DistinctionPoints = DistinctionPoints };
        if (Degrees is not null)
        {
            foreach (BadgeDegreeEntry entry in Degrees)
            {
                if (entry is not null)
                {
                    copy.Degrees.Add(entry.Clone());
                }
            }
        }

        copy.Normalize();
        return copy;
    }

    /// <summary>Возвращает достигнутую степень знака (0 — не получен).</summary>
    /// <param name="badgeId">Идентификатор знака.</param>
    public int GetDegree(string? badgeId)
    {
        if (string.IsNullOrEmpty(badgeId) || Degrees is null)
        {
            return 0;
        }

        for (int i = 0; i < Degrees.Count; i++)
        {
            BadgeDegreeEntry entry = Degrees[i];
            if (entry is not null && string.Equals(entry.BadgeId, badgeId, StringComparison.Ordinal))
            {
                return entry.Degree;
            }
        }

        return 0;
    }

    /// <summary>Устанавливает степень знака (без выдачи баллов).</summary>
    /// <param name="badgeId">Идентификатор знака.</param>
    /// <param name="degree">Степень; 0 удаляет запись.</param>
    public void SetDegree(string badgeId, int degree)
    {
        ArgumentNullException.ThrowIfNull(badgeId);
        BadgeDefinition? def = BadgeCatalog.Find(badgeId);
        if (def is null)
        {
            return;
        }

        int safe = Math.Clamp(degree, 0, def.MaxDegree);
        Degrees ??= new List<BadgeDegreeEntry>();
        for (int i = 0; i < Degrees.Count; i++)
        {
            BadgeDegreeEntry entry = Degrees[i];
            if (entry is not null && string.Equals(entry.BadgeId, badgeId, StringComparison.Ordinal))
            {
                if (safe == 0)
                {
                    Degrees.RemoveAt(i);
                }
                else
                {
                    entry.Degree = safe;
                }

                return;
            }
        }

        if (safe > 0)
        {
            Degrees.Add(new BadgeDegreeEntry { BadgeId = badgeId, Degree = safe });
        }
    }

    /// <summary>Приводит состояние к допустимому виду.</summary>
    public void Normalize()
    {
        DistinctionPoints = Math.Clamp(DistinctionPoints, 0, MaxDistinctionPoints);
        var byId = new Dictionary<string, int>(StringComparer.Ordinal);
        if (Degrees is not null)
        {
            foreach (BadgeDegreeEntry entry in Degrees)
            {
                if (entry is null || string.IsNullOrEmpty(entry.BadgeId))
                {
                    continue;
                }

                BadgeDefinition? def = BadgeCatalog.Find(entry.BadgeId);
                if (def is null || entry.Degree < 1)
                {
                    continue;
                }

                int degree = Math.Clamp(entry.Degree, 1, def.MaxDegree);
                if (!byId.TryGetValue(entry.BadgeId, out int existing) || degree > existing)
                {
                    byId[entry.BadgeId] = degree;
                }
            }
        }

        var normalized = new List<BadgeDegreeEntry>(byId.Count);
        for (int i = 0; i < BadgeCatalog.Count; i++)
        {
            BadgeDefinition def = BadgeCatalog.All[i];
            if (byId.TryGetValue(def.Id, out int degree))
            {
                normalized.Add(new BadgeDegreeEntry { BadgeId = def.Id, Degree = degree });
            }
        }

        Degrees = normalized;
    }
}