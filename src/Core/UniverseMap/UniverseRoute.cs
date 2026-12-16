namespace DarkSpace.Core.UniverseMap;

/// <summary>Участок маршрута между двумя соседними узлами графа карты.</summary>
/// <param name="FromId">Идентификатор начального узла участка.</param>
/// <param name="ToId">Идентификатор конечного узла участка.</param>
/// <param name="Kind">Тип участка (местная звезда, межзвёздный или иерархический).</param>
/// <param name="DistanceLy">Геометрическая дистанция участка, св. лет.</param>
/// <param name="EffectiveDistanceLy">Эффективная дистанция с учётом сокращения пути, св. лет.</param>
/// <param name="Jumps">Число прыжков на участке.</param>
/// <param name="FuelCost">Расход топлива, условные единицы.</param>
/// <param name="EtaSeconds">Время участка, игровые секунды.</param>
/// <param name="Risk">Риск участка в диапазоне [0; 1).</param>
public sealed record UniverseRouteLeg(
    string FromId,
    string ToId,
    UniverseRouteLegKind Kind,
    double DistanceLy,
    double EffectiveDistanceLy,
    int Jumps,
    double FuelCost,
    double EtaSeconds,
    double Risk);

/// <summary>Построенный маршрут между двумя узлами карты мироздания.</summary>
/// <param name="FromId">Идентификатор начального узла.</param>
/// <param name="ToId">Идентификатор конечного узла.</param>
/// <param name="Scope">Масштаб маршрута.</param>
/// <param name="RequiredTech">Минимальная технология, необходимая для такого масштаба.</param>
/// <param name="Legs">Участки маршрута в порядке прохождения.</param>
/// <param name="DistanceLy">Суммарная геометрическая дистанция, св. лет.</param>
/// <param name="JumpCount">Суммарное число прыжков.</param>
/// <param name="FuelCost">Суммарный расход топлива.</param>
/// <param name="EtaSeconds">Суммарное время, игровые секунды.</param>
/// <param name="Risk">Суммарный риск в диапазоне [0; 1).</param>
public sealed record UniverseRoute(
    string FromId,
    string ToId,
    UniverseRouteScope Scope,
    JumpTech RequiredTech,
    IReadOnlyList<UniverseRouteLeg> Legs,
    double DistanceLy,
    int JumpCount,
    double FuelCost,
    double EtaSeconds,
    double Risk);

/// <summary>Результат планирования маршрута: либо готовый маршрут, либо отказ с причиной и текстом.</summary>
/// <param name="FromId">Идентификатор начального узла (как передан в планировщик).</param>
/// <param name="ToId">Идентификатор конечного узла (как передан в планировщик).</param>
/// <param name="IsFeasible">Построен ли маршрут.</param>
/// <param name="DenialReason">Причина отказа (<see cref="RouteDenialReason.None"/> при успехе).</param>
/// <param name="Message">Понятное человеку объяснение на русском языке.</param>
/// <param name="Route">Построенный маршрут или <see langword="null"/> при отказе.</param>
/// <param name="Capability">Нормализованные характеристики корабля, с которыми считался план.</param>
public sealed record UniverseRoutePlan(
    string FromId,
    string ToId,
    bool IsFeasible,
    RouteDenialReason DenialReason,
    string Message,
    UniverseRoute? Route,
    TravelCapability Capability)
{
    /// <summary>Маршрут отклонён (<see cref="IsFeasible"/> = <see langword="false"/>).</summary>
    public bool IsDenied => !IsFeasible;

    /// <summary>Участки маршрута или пустой список при отказе.</summary>
    public IReadOnlyList<UniverseRouteLeg> Legs => Route?.Legs ?? System.Array.Empty<UniverseRouteLeg>();
}
