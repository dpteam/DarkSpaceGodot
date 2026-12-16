using System;

namespace DarkSpace.Core.UniverseMap;

/// <summary>Правила технологических гейтов и тексты причин отказа для маршрутов карты.</summary>
/// <remarks>
/// Гейты по технологии: внутри галактики достаточно обычного прыжка; межгалактические маршруты
/// (другая галактика, группа, скопление, вселенная) требуют «взлома физики» — снятия предела
/// скорости света. «Частичный обман скорости света» ускоряет и удлиняет маршруты внутри галактики,
/// но не открывает межгалактику.
/// </remarks>
public static class UniverseRouteRules
{
    /// <summary>Минимальная технология для масштаба маршрута.</summary>
    /// <param name="scope">Масштаб маршрута.</param>
    /// <returns>Требуемая технология.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если масштаб неизвестен.</exception>
    public static JumpTech RequiredTechFor(UniverseRouteScope scope) => scope switch
    {
        UniverseRouteScope.SameSystem => JumpTech.Standard,
        UniverseRouteScope.SameGalaxy => JumpTech.Standard,
        UniverseRouteScope.SameGroup => JumpTech.PhysicsHack,
        UniverseRouteScope.SameCluster => JumpTech.PhysicsHack,
        UniverseRouteScope.SameUniverse => JumpTech.PhysicsHack,
        _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, "Неизвестный масштаб маршрута."),
    };

    /// <summary>Человекочитаемое название технологии (для сообщений об отказе и UI).</summary>
    /// <param name="tech">Технология путешествий.</param>
    /// <returns>Название на русском языке.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если технология неизвестна.</exception>
    public static string DescribeTech(JumpTech tech) => tech switch
    {
        JumpTech.Standard => "обычный прыжок",
        JumpTech.PartialLightCheat => "«частичный обман скорости света»",
        JumpTech.PhysicsHack => "«Взлом физики»",
        _ => throw new ArgumentOutOfRangeException(nameof(tech), tech, "Неизвестная технология путешествий."),
    };

    /// <summary>Объяснение причины отказа на русском языке.</summary>
    /// <param name="reason">Причина отказа.</param>
    /// <returns>Текст для журнала/подсказки карты.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если причина неизвестна.</exception>
    public static string DescribeDenial(RouteDenialReason reason) => reason switch
    {
        RouteDenialReason.None => "Маршрут построен.",
        RouteDenialReason.SameNode => "Начальный и конечный узлы совпадают.",
        RouteDenialReason.UnknownNode => "Узел не найден на карте мироздания.",
        RouteDenialReason.TechLocked => "Недостаточно технологии для такого масштаба маршрута.",
        RouteDenialReason.NoPath => "Маршрут не найден в пределах бюджета поиска.",
        RouteDenialReason.RangeExceeded => "Участок слишком длинный для текущей дальности прыжка.",
        RouteDenialReason.FuelInsufficient => "Не хватает топлива с учётом обязательного резерва.",
        RouteDenialReason.TimeExceeded => "Маршрут дольше допустимого бюджета времени.",
        RouteDenialReason.RiskTooHigh => "Суммарный риск маршрута выше допустимого.",
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Неизвестная причина отказа."),
    };
}
