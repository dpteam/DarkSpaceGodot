using System;
using System.Collections.Generic;

namespace DarkSpace.Core.UI;

/// <summary>Строка информационной карточки станции в хабе.</summary>
public enum HubCardRowKind
{
    /// <summary>Идентичность станции (название, тир, население).</summary>
    Title = 0,

    /// <summary>Параметры плана (палубы, комнаты, службы, тайны, якоря).</summary>
    Detail = 1,

    /// <summary>Подсказка «КАРТА СТАНЦИИ».</summary>
    MapPrompt = 2,

    /// <summary>Статус игрока (кредиты, топливо, печать души).</summary>
    Status = 3,

    /// <summary>Текущая цель в хабе.</summary>
    Objective = 4,

    /// <summary>Активный или принятый контракт.</summary>
    Contract = 5,

    /// <summary>Настроение станции и слух рынка.</summary>
    Living = 6,
}

/// <summary>
/// Запрос на строку карточки: сколько строк текста готов дать вид и какой высоты каждая строка.
/// </summary>
/// <param name="Kind">Смысл строки (влияет на приоритет при нехватке места).</param>
/// <param name="Lines">Сколько физических строк занимает текст (0 — строки нет).</param>
/// <param name="LineHeight">Высота одной строки, логические пиксели.</param>
public readonly record struct HubCardRowRequest(HubCardRowKind Kind, int Lines, float LineHeight);

/// <summary>Итоговая строка карточки после подгонки под доступную высоту.</summary>
/// <param name="Kind">Смысл строки.</param>
/// <param name="Lines">Сколько физических строк реально рисуется.</param>
/// <param name="Height">Высота текста строки без зазора, логические пиксели.</param>
public readonly record struct HubCardRowPlan(HubCardRowKind Kind, int Lines, float Height);

/// <summary>
/// Чистая раскладка информационной карточки станции: какие строки и в сколько строк рисовать,
/// чтобы карточка не вылезала из безопасной зоны 640×480.
/// </summary>
/// <remarks>
/// <para>
/// Вид сначала переносит каждую строку по словам (<see cref="HudTextLayout"/>) и сообщает сюда
/// число строк и высоту строки; эта политика решает, что урезать, если суммарная высота больше
/// лимита. Приоритет: название → цель → статус → параметры плана → контракт → настроение → карта.
/// Нижеприоритетные строки сначала теряют лишние строки переноса, затем скрываются целиком;
/// название станции не исчезает никогда.
/// </para>
/// <para>
/// Раньше длинные строки просто обрезались одной строкой с многоточием, а высота карточки
/// упиралась в 112 px: «настроение/слух» и цель теряли половину текста. Теперь перенос по словам
/// получает вертикальный бюджет до баннера/чата и не наезжает на соседние элементы.
/// </para>
/// </remarks>
public static class HubCardLayout
{
    /// <summary>Вертикальный зазор между строками карточки, логические пиксели.</summary>
    public const float RowGap = 2f;

    /// <summary>Максимум строк для названия станции.</summary>
    public const int MaxTitleLines = 2;

    /// <summary>Максимум строк для остальных переносимых строк (цель, настроение, контракт).</summary>
    public const int MaxBodyLines = 2;

    /// <summary>Приоритет строки: больше — важнее и позже урезается.</summary>
    /// <param name="kind">Смысл строки.</param>
    /// <returns>Числовой приоритет.</returns>
    public static int Priority(HubCardRowKind kind) => kind switch
    {
        HubCardRowKind.Title => 100,
        HubCardRowKind.Objective => 90,
        HubCardRowKind.Status => 70,
        HubCardRowKind.Detail => 60,
        HubCardRowKind.Contract => 50,
        HubCardRowKind.Living => 40,
        HubCardRowKind.MapPrompt => 30,
        _ => 0,
    };

    /// <summary>Максимум строк переноса для типа строки.</summary>
    /// <param name="kind">Смысл строки.</param>
    /// <returns>2 для названия/цели/параметров/контракта/настроения, 1 для статуса и подсказки карты.</returns>
    public static int MaxLines(HubCardRowKind kind) => kind switch
    {
        HubCardRowKind.Title => MaxTitleLines,
        HubCardRowKind.Objective => MaxBodyLines,
        HubCardRowKind.Detail => MaxBodyLines,
        HubCardRowKind.Contract => MaxBodyLines,
        HubCardRowKind.Living => MaxBodyLines,
        _ => 1,
    };

    /// <summary>Суммарная высота готовых строк вместе с зазорами.</summary>
    /// <param name="rows">Строки карточки (может быть пустым).</param>
    /// <returns>Высота в логических пикселях (0 для пустого списка).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="rows"/> равен <see langword="null"/>.</exception>
    public static float TotalHeight(IReadOnlyList<HubCardRowPlan> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0)
        {
            return 0f;
        }

        float height = RowGap * (rows.Count - 1);
        for (int i = 0; i < rows.Count; i++)
        {
            height += Math.Max(0f, rows[i].Height);
        }

        return height;
    }

    /// <summary>
    /// Подгоняет строки карточки под доступную высоту: урезает переносы и скрывает
    /// нижеприоритетные строки, сохраняя название станции и (по возможности) цель.
    /// </summary>
    /// <param name="requests">Строки, которые вид готов нарисовать.</param>
    /// <param name="maxHeight">Доступная высота текстового блока, логические пиксели.</param>
    /// <returns>Строки в исходном порядке без пустых; суммарная высота не больше лимита.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="requests"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<HubCardRowPlan> Plan(IReadOnlyList<HubCardRowRequest> requests, float maxHeight)
    {
        ArgumentNullException.ThrowIfNull(requests);
        var rows = new List<HubCardRowRequest>(requests.Count);
        for (int i = 0; i < requests.Count; i++)
        {
            HubCardRowRequest request = requests[i];
            if (request.Lines > 0 && float.IsFinite(request.LineHeight) && request.LineHeight > 0f)
            {
                rows.Add(request);
            }
        }

        if (rows.Count == 0)
        {
            return Array.Empty<HubCardRowPlan>();
        }

        float limit = float.IsFinite(maxHeight) ? Math.Max(0f, maxHeight) : 0f;
        while (Height(rows) > limit)
        {
            int candidate = FindTrimCandidate(rows);
            if (candidate < 0)
            {
                break;
            }

            HubCardRowRequest row = rows[candidate];
            if (row.Lines > 1)
            {
                rows[candidate] = row with { Lines = row.Lines - 1 };
            }
            else
            {
                rows.RemoveAt(candidate);
            }
        }

        var plans = new HubCardRowPlan[rows.Count];
        for (int i = 0; i < rows.Count; i++)
        {
            HubCardRowRequest row = rows[i];
            plans[i] = new HubCardRowPlan(row.Kind, row.Lines, row.Lines * row.LineHeight);
        }

        return plans;
    }

    /// <summary>
    /// Индекс строки, которую дешевле всего урезать: самый низкий приоритет, у которой есть
    /// запас строк или которую можно скрыть целиком.
    /// </summary>
    private static int FindTrimCandidate(List<HubCardRowRequest> rows)
    {
        int best = -1;
        int bestPriority = int.MaxValue;
        for (int i = 0; i < rows.Count; i++)
        {
            HubCardRowRequest row = rows[i];
            bool canTrim = row.Lines > 1 || row.Kind != HubCardRowKind.Title;
            if (!canTrim)
            {
                continue;
            }

            int priority = Priority(row.Kind);
            if (priority < bestPriority)
            {
                bestPriority = priority;
                best = i;
            }
        }

        return best;
    }

    private static float Height(List<HubCardRowRequest> rows)
    {
        if (rows.Count == 0)
        {
            return 0f;
        }

        float height = RowGap * (rows.Count - 1);
        for (int i = 0; i < rows.Count; i++)
        {
            height += Math.Max(0f, rows[i].Lines * rows[i].LineHeight);
        }

        return height;
    }
}