using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.Systems.Planets;

/// <summary>Детерминированная посадочная площадка на поверхности планеты.</summary>
/// <param name="LatitudeDeg">Широта в градусах (−90…90).</param>
/// <param name="LongitudeDeg">Долгота в градусах (−180…180).</param>
/// <param name="HeadingDeg">Курс посадки (0…359°), нос корабля на поверхности.</param>
/// <param name="Direction">Единичное направление от центра планеты к площадке.</param>
/// <param name="ElevationKm">Высота рельефа над опорной сферой R, км (0…0.35).</param>
/// <param name="Seed">Сид площадки (из сида планеты и ячейки lat/lon).</param>
/// <param name="Kind">Тип площадки (открытый грунт или платформа над водой).</param>
public readonly record struct LandingSite(
    double LatitudeDeg,
    double LongitudeDeg,
    double HeadingDeg,
    Vector3D Direction,
    double ElevationKm,
    ulong Seed,
    LandingSiteKind Kind)
{
    /// <summary>Высота рельефа над опорной сферой R в AU.</summary>
    public double ElevationAu => ElevationKm / ScaleModelV2.AuKm;
}
