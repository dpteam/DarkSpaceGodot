using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Combat;

/// <summary>Общие числовые правила боевой подсистемы Phase 0.</summary>
/// <remarks>
/// Все константы — часть детерминированной модели; при изменении баланса меняйте их осознанно
/// и сопровождайте тестами инвариантов <c>Combat*Tests</c>.
/// </remarks>
public static class CombatRules
{
    /// <summary>Доля базовой точности, теряемая при стрельбе у самой границы сектора обстрела.</summary>
    public const double AimPenalty = 0.35;

    /// <summary>Максимальное суммарное уклонение цели (0..1), учитываемое в броске попадания.</summary>
    public const double MaxEvasion = 0.8;

    /// <summary>Множитель точности прямого огня по цели с активным ECM.</summary>
    public const double EcmAccuracyMultiplier = 0.6;

    /// <summary>Добавка к уклонению от ракет при активном ECM цели.</summary>
    public const double EcmMissileEvasionBonus = 0.4;

    /// <summary>Минимальное число пипсов на шине (0 — шина всё ещё медленно восстанавливается).</summary>
    public const int MinPips = 0;

    /// <summary>Максимальное число пипсов на одной шине.</summary>
    public const int MaxPips = 4;

    /// <summary>
    /// Множитель регенерации шины от числа пипсов: 0 пипсов — 0.5×, 1 — 1.0×, 4 — 2.5×.
    /// </summary>
    /// <param name="pips">Число пипсов на шине (отрицательные значения считаются нулём).</param>
    public static double PipScale(int pips) => 0.5 + (0.5 * Math.Max(0, pips));

    /// <summary>Ограничивает значение в диапазоне [<paramref name="min"/>; <paramref name="max"/>].</summary>
    /// <param name="value">Значение.</param>
    /// <param name="min">Нижняя граница.</param>
    /// <param name="max">Верхняя граница.</param>
    public static double Clamp(double value, double min, double max)
        => double.IsFinite(value) ? Math.Min(max, Math.Max(min, value)) : min;
}

/// <summary>Геометрия корабля в боевом шаге: позиция, направление носа и верх.</summary>
/// <param name="Position">Позиция в условных единицах боевой сцены.</param>
/// <param name="Forward">Направление носа (нормализуется при использовании).</param>
/// <param name="Up">Направление верха (для разбиения на левый/правый борт).</param>
public readonly record struct CombatGeometry(Vector3D Position, Vector3D Forward, Vector3D Up)
{
    /// <summary>Создаёт геометрию с вектором верха по умолчанию (0, 1, 0).</summary>
    /// <param name="position">Позиция.</param>
    /// <param name="forward">Направление носа.</param>
    public static CombatGeometry FromPosition(Vector3D position, Vector3D forward)
        => new(position, forward, new Vector3D(0.0, 1.0, 0.0));

    /// <summary>Единичное направление носа (или нулевой вектор, если оно не задано).</summary>
    public Vector3D NormalizedForward => Forward.Normalized();

    /// <summary>Единичное направление правого борта (Up × Forward).</summary>
    public Vector3D Right => Vector3D.Cross(Up, Forward).Normalized();

    /// <summary>Евклидово расстояние до другой геометрии в условных единицах.</summary>
    /// <param name="other">Другая геометрия.</param>
    public double DistanceTo(CombatGeometry other) => (other.Position - Position).Length;

    /// <summary>Угол между носом и направлением на другую геометрию, градусы 0..180.</summary>
    /// <param name="other">Другая геометрия.</param>
    /// <remarks>При совпадающих позициях возвращает 0; при нулевом векторе носа — 180.</remarks>
    public double AngleDegreesTo(CombatGeometry other)
    {
        Vector3D delta = other.Position - Position;
        double distance = delta.Length;
        if (distance <= 1e-9)
        {
            return 0.0;
        }

        Vector3D forward = Forward.Normalized();
        if (forward.Length <= 1e-9)
        {
            return 180.0;
        }

        double dot = Vector3D.Dot(forward, delta * (1.0 / distance));
        dot = Math.Min(1.0, Math.Max(-1.0, dot));
        return Math.Acos(dot) * (180.0 / Math.PI);
    }
}

/// <summary>Контекст боевого шага: геометрия своего корабля и цели плюс modifiers среды.</summary>
/// <param name="Self">Позиция/ориентация своего корабля.</param>
/// <param name="Target">Позиция/ориентация цели (используется при <c>TargetId != 0</c>).</param>
/// <param name="AmbientCoolingMultiplier">Множитель охлаждения среды (1 — вакуум/норма; 0 — нет охлаждения).</param>
/// <param name="EngineLoad">Нагрузка двигателя 0..1: расход энергии ENG и нагрев двигателя.</param>
/// <param name="TargetEvasion">Уклонение цели 0..1 (см. <see cref="CombatSystem.EvasionOf"/>).</param>
/// <param name="TargetEcmActive">Активен ли ECM цели (глушит захват, точность и ракеты).</param>
/// <param name="RngSeed">Сид столкновения; из него и номера шага выводится детерминированный поток.</param>
public readonly record struct CombatContext(
    CombatGeometry Self,
    CombatGeometry Target,
    double AmbientCoolingMultiplier = 1.0,
    double EngineLoad = 0.0,
    double TargetEvasion = 0.0,
    bool TargetEcmActive = false,
    ulong RngSeed = 0);

/// <summary>Геометрические правила щитовых дуг и углов.</summary>
public static class ShieldGeometry
{
    /// <summary>Проверяет допустимость числа секторов щита (3 или 4).</summary>
    /// <param name="arcCount">Число секторов.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если число секторов не равно 3 или 4.</exception>
    public static int ValidateArcCount(int arcCount)
    {
        if (arcCount is not (3 or 4))
        {
            throw new ArgumentOutOfRangeException(nameof(arcCount), arcCount, "Число секторов щита должно быть 3 или 4.");
        }

        return arcCount;
    }

    /// <summary>
    /// Приводит сектор к схеме корабля: для трёхсекторной схемы правый борт входит в объединённый
    /// сектор <see cref="ShieldArc.Port"/>.
    /// </summary>
    /// <param name="arc">Исходный сектор.</param>
    /// <param name="arcCount">Число секторов корабля (3 или 4).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если сектор неизвестен или число секторов не 3/4.</exception>
    public static ShieldArc NormalizeArc(ShieldArc arc, int arcCount)
    {
        ValidateArcCount(arcCount);
        if (arc is < ShieldArc.Fore or > ShieldArc.Starboard)
        {
            throw new ArgumentOutOfRangeException(nameof(arc), arc, "Неизвестный сектор щита.");
        }

        if (arcCount == 3 && arc == ShieldArc.Starboard)
        {
            return ShieldArc.Port;
        }

        return arc;
    }

    /// <summary>
    /// Определяет сектор щита защищающегося корабля, в который пришёл удар с точки атакующего.
    /// </summary>
    /// <param name="defender">Геометрия защищающегося корабля.</param>
    /// <param name="attackerPosition">Позиция атакующего (источника урона).</param>
    /// <param name="arcCount">Число секторов корабля (3 или 4).</param>
    /// <returns>Нормированный сектор щита.</returns>
    public static ShieldArc ResolveArc(CombatGeometry defender, Vector3D attackerPosition, int arcCount)
    {
        ValidateArcCount(arcCount);
        Vector3D delta = attackerPosition - defender.Position;
        double length = delta.Length;
        Vector3D forward = defender.Forward.Normalized();
        if (length <= 1e-9 || forward.Length <= 1e-9)
        {
            return ShieldArc.Fore;
        }

        Vector3D bearing = delta * (1.0 / length);
        Vector3D up = defender.Up.Normalized();
        Vector3D right = Vector3D.Cross(up, forward).Normalized();
        if (right.Length <= 1e-9)
        {
            right = new Vector3D(1.0, 0.0, 0.0);
        }

        double forwardDot = Vector3D.Dot(bearing, forward);
        double sideDot = Vector3D.Dot(bearing, right);
        if (Math.Abs(forwardDot) >= Math.Abs(sideDot))
        {
            return forwardDot >= 0.0 ? ShieldArc.Fore : ShieldArc.Aft;
        }

        if (arcCount == 3)
        {
            return ShieldArc.Port;
        }

        return sideDot >= 0.0 ? ShieldArc.Starboard : ShieldArc.Port;
    }

    /// <summary>Индекс сектора в массиве состояния щитов (0..3).</summary>
    /// <param name="arc">Нормированный сектор.</param>
    public static int ArcIndex(ShieldArc arc) => (int)arc;

    /// <summary>Сектор по индексу массива.</summary>
    /// <param name="index">Индекс 0..3.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс вне диапазона 0..3.</exception>
    public static ShieldArc ArcFromIndex(int index)
    {
        if (index is < 0 or > 3)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Индекс сектора щита вне диапазона 0..3.");
        }

        return (ShieldArc)index;
    }
}
