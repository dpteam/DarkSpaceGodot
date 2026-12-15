using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Activities;

/// <summary>Строка таблицы счёта экипажа.</summary>
/// <param name="PlayerId">Идентификатор игрока (1..4).</param>
/// <param name="Name">Отображаемое имя.</param>
/// <param name="Points">Очки.</param>
public readonly record struct ActivityScoreEntry(int PlayerId, string Name, int Points);

/// <summary>Сортировка и объединение счёта экипажа для викторины и таблицы результатов.</summary>
public static class ActivityScoreboard
{
    /// <summary>
    /// Строит упорядоченную таблицу счёта: все игроки из ростера (с нулём, если не отвечали) плюс
    /// все, у кого есть очки; сортировка — по очкам убыванию, затем по PlayerId возрастанию.
    /// </summary>
    /// <param name="scores">Счёт из протокола/движка (PlayerId → очки).</param>
    /// <param name="rosterIds">Идентификаторы игроков комнаты (может быть пустым).</param>
    /// <param name="resolveName">Функция получения имени игрока; при пустом имени — «Игрок N».</param>
    /// <returns>Упорядоченный список; пустой, если нет ни игроков, ни очков.</returns>
    public static IReadOnlyList<ActivityScoreEntry> Rank(
        IReadOnlyDictionary<int, int>? scores,
        IEnumerable<int>? rosterIds,
        Func<int, string>? resolveName)
    {
        var pointsById = new Dictionary<int, int>();
        if (scores is not null)
        {
            foreach (KeyValuePair<int, int> pair in scores)
            {
                if (pair.Key >= 1)
                {
                    pointsById[pair.Key] = Math.Max(0, pair.Value);
                }
            }
        }

        if (rosterIds is not null)
        {
            foreach (int id in rosterIds)
            {
                if (id >= 1 && !pointsById.ContainsKey(id))
                {
                    pointsById[id] = 0;
                }
            }
        }

        var entries = new List<ActivityScoreEntry>(pointsById.Count);
        foreach (KeyValuePair<int, int> pair in pointsById)
        {
            string? raw = resolveName?.Invoke(pair.Key);
            string name = string.IsNullOrWhiteSpace(raw)
                ? "Игрок " + pair.Key.ToString(CultureInfo.InvariantCulture)
                : raw.Trim();
            entries.Add(new ActivityScoreEntry(pair.Key, name, pair.Value));
        }

        entries.Sort(static (a, b) =>
        {
            int byPoints = b.Points.CompareTo(a.Points);
            return byPoints != 0 ? byPoints : a.PlayerId.CompareTo(b.PlayerId);
        });
        return entries;
    }
}
