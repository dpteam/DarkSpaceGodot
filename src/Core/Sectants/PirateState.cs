using System;

namespace DarkSpace.Core.Sectants;

/// <summary>
/// Состояние пиратских остатков уничтоженных империй (data-only DTO для сейва и снимков).
/// </summary>
/// <remarks>
/// Пиратов нельзя полностью уничтожить или сделать союзниками: нормализация держит минимальную
/// силу флота и сбрасывает невозможные флаги. Все счётчики неотрицательны.
/// </remarks>
public sealed class PirateState
{
    /// <summary>Текущая сила флота (не меньше 1).</summary>
    public int FleetStrength { get; set; } = 6;

    /// <summary>Число пиратских баз.</summary>
    public int BaseCount { get; set; } = 3;

    /// <summary>Число чёрных рынков.</summary>
    public int BlackMarketCount { get; set; } = 2;

    /// <summary>Всего налётов.</summary>
    public int Raids { get; set; }

    /// <summary>Всего миграций баз.</summary>
    public int Migrations { get; set; }

    /// <summary>Всего респавнов флота.</summary>
    public int Respawns { get; set; }

    /// <summary>Украдено кредитов всего.</summary>
    public long StolenCredits { get; set; }

    /// <summary>Украдено единиц пряности всего.</summary>
    public long StolenSpiceUnits { get; set; }

    /// <summary>Украдено артефактов всего.</summary>
    public long StolenArtifacts { get; set; }

    /// <summary>Игровая секунда последнего налёта.</summary>
    public long LastRaidSecond { get; set; }

    /// <summary>Игровая секунда, после которой флот восстановится (0 — не ждёт).</summary>
    public long RespawnAtSecond { get; set; }

    /// <summary>Последнее влияние на торговлю в permille (отрицательное — ухудшение).</summary>
    public int LastTradeImpactPermille { get; set; }

    /// <summary>Дополнительный риск розыска от активности пиратов.</summary>
    public int WantedRisk { get; set; }

    /// <summary>Возвращает нормализованную глубокую копию состояния.</summary>
    public PirateState Clone()
    {
        var copy = new PirateState
        {
            FleetStrength = FleetStrength,
            BaseCount = BaseCount,
            BlackMarketCount = BlackMarketCount,
            Raids = Raids,
            Migrations = Migrations,
            Respawns = Respawns,
            StolenCredits = StolenCredits,
            StolenSpiceUnits = StolenSpiceUnits,
            StolenArtifacts = StolenArtifacts,
            LastRaidSecond = LastRaidSecond,
            RespawnAtSecond = RespawnAtSecond,
            LastTradeImpactPermille = LastTradeImpactPermille,
            WantedRisk = WantedRisk,
        };
        copy.Normalize();
        return copy;
    }

    /// <summary>Приводит состояние к допустимому виду.</summary>
    public void Normalize()
    {
        FleetStrength = Math.Clamp(FleetStrength, 1, 64);
        BaseCount = Math.Clamp(BaseCount, 1, 16);
        BlackMarketCount = Math.Clamp(BlackMarketCount, 0, 16);
        Raids = Math.Max(0, Raids);
        Migrations = Math.Max(0, Migrations);
        Respawns = Math.Max(0, Respawns);
        StolenCredits = Math.Max(0L, StolenCredits);
        StolenSpiceUnits = Math.Max(0L, StolenSpiceUnits);
        StolenArtifacts = Math.Max(0L, StolenArtifacts);
        LastRaidSecond = Math.Max(0L, LastRaidSecond);
        RespawnAtSecond = Math.Max(0L, RespawnAtSecond);
        LastTradeImpactPermille = Math.Clamp(LastTradeImpactPermille, -1000, 1000);
        WantedRisk = Math.Clamp(WantedRisk, 0, 5);
    }
}