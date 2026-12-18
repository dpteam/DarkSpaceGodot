using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Unique;

/// <summary>
/// Стабильные идентификаторы рисков срезов необычных механик. Риски — только данные:
/// они попадают в результат и панель, но не меняют мир напрямую.
/// </summary>
public static class UniqueRiskCatalog
{
    /// <summary>Потеря корпуса при пролёте ниже поверхности тела.</summary>
    public const string HullLoss = "hull-loss";

    /// <summary>Перегрев/разрушение при пролёте в атмосфере.</summary>
    public const string BurnUp = "burn-up";

    /// <summary>Манёвр не дал разгона (геометрия пролёта выбрана неудачно).</summary>
    public const string WastedManeuver = "wasted-maneuver";

    /// <summary>Шумовой след пинга слышен дольше, чем длится срез.</summary>
    public const string NoiseWake = "noise-wake";

    /// <summary>Шум привлёк фауну.</summary>
    public const string FaunaAttracted = "fauna-attracted";

    /// <summary>Прогноз цены оказался неверным.</summary>
    public const string BadForecast = "bad-forecast";

    /// <summary>Слишком крупная ставка при неверном прогнозе.</summary>
    public const string MarginCall = "margin-call";

    /// <summary>Слишком много уточняющих сигналов — информация съела прибыль.</summary>
    public const string OverAnalysis = "over-analysis";

    /// <summary>Полости не найдены в отведённое число пингов.</summary>
    public const string MissedTarget = "missed-target";

    private static readonly string[] Known =
    {
        HullLoss,
        BurnUp,
        WastedManeuver,
        NoiseWake,
        FaunaAttracted,
        BadForecast,
        MarginCall,
        OverAnalysis,
        MissedTarget,
    };

    /// <summary>Все известные идентификаторы рисков в стабильном порядке.</summary>
    public static IReadOnlyList<string> All { get; } = Array.AsReadOnly(Known);

    /// <summary>Проверяет, известен ли идентификатор риска (регистрозависимо).</summary>
    /// <param name="id">Идентификатор риска.</param>
    public static bool IsKnown(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return false;
        }

        foreach (string known in Known)
        {
            if (string.Equals(known, id, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
