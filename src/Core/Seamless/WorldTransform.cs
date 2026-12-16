using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Physics;

namespace DarkSpace.Core.Seamless;

/// <summary>
/// Мировой/локальный трансформ с двойной точностью: позиция в а.е. и кватернион ориентации.
/// </summary>
/// <remarks>
/// Каноническая позиция хранится в а.е. (<see cref="PositionAu"/>): этого достаточно для интерьеров
/// (1 м ≈ 6.6846e-12 а.е.) и для межпланетных расстояний 0.3–40+ а.е. Фабрики <see cref="FromKilometers"/>,
/// <see cref="FromMeters"/> и свойства <see cref="PositionKilometers"/>, <see cref="PositionMeters"/>
/// дают явные км/м на границах представления.
/// </remarks>
/// <param name="PositionAu">Позиция в а.е.</param>
/// <param name="Orientation">Кватернион ориентации (нормализуется при композиции).</param>
public readonly record struct WorldTransform(Vector3D PositionAu, Quaternion Orientation)
{
    /// <summary>Тождественный трансформ: нулевая позиция и единичный кватернион.</summary>
    public static WorldTransform Identity => new(Vector3D.Zero, Quaternion.Identity);

    /// <summary>Позиция в километрах.</summary>
    public Vector3D PositionKilometers => PositionAu * SeamlessUnits.AuKm;

    /// <summary>Позиция в метрах.</summary>
    public Vector3D PositionMeters => PositionAu * SeamlessUnits.MetersPerAu;

    /// <summary>Конечность всех компонент (позиция и кватернион).</summary>
    public bool IsFinite
        => double.IsFinite(PositionAu.X) && double.IsFinite(PositionAu.Y) && double.IsFinite(PositionAu.Z)
            && double.IsFinite(Orientation.W) && double.IsFinite(Orientation.X)
            && double.IsFinite(Orientation.Y) && double.IsFinite(Orientation.Z);

    /// <summary>Создаёт трансформ из позиции в километрах.</summary>
    /// <param name="positionKilometers">Позиция в км.</param>
    /// <param name="orientation">Ориентация; по умолчанию единичная.</param>
    public static WorldTransform FromKilometers(Vector3D positionKilometers, Quaternion? orientation = null)
        => new(positionKilometers * (1.0 / SeamlessUnits.AuKm), (orientation ?? Quaternion.Identity).Normalized());

    /// <summary>Создаёт трансформ из позиции в метрах.</summary>
    /// <param name="positionMeters">Позиция в метрах.</param>
    /// <param name="orientation">Ориентация; по умолчанию единичная.</param>
    public static WorldTransform FromMeters(Vector3D positionMeters, Quaternion? orientation = null)
        => new(positionMeters * (1.0 / SeamlessUnits.MetersPerAu), (orientation ?? Quaternion.Identity).Normalized());

    /// <summary>Создаёт трансформ из позиции в указанных единицах.</summary>
    /// <param name="position">Позиция в единицах <paramref name="unit"/>.</param>
    /// <param name="unit">Единица измерения.</param>
    /// <param name="orientation">Ориентация; по умолчанию единичная.</param>
    public static WorldTransform FromPosition(Vector3D position, SeamlessDistanceUnit unit, Quaternion? orientation = null)
        => new(
            position * SeamlessUnits.ToAu(1.0, unit),
            (orientation ?? Quaternion.Identity).Normalized());

    /// <summary>Возвращает копию с новой позицией в а.е.</summary>
    /// <param name="positionAu">Новая позиция в а.е.</param>
    public WorldTransform WithPositionAu(Vector3D positionAu) => this with { PositionAu = positionAu };

    /// <summary>Возвращает копию с новой ориентацией (нормализованной).</summary>
    /// <param name="orientation">Новый кватернион.</param>
    public WorldTransform WithOrientation(Quaternion orientation) => this with { Orientation = orientation.Normalized() };

    /// <summary>Поворачивает локальное направление без переноса.</summary>
    /// <param name="localDirection">Направление в локальной системе.</param>
    public Vector3D TransformDirection(Vector3D localDirection)
        => Orientation.Normalized().Rotate(localDirection);

    /// <summary>Преобразует локальную точку (в а.е.) в родительскую систему.</summary>
    /// <param name="localPointAu">Точка в локальной системе, а.е.</param>
    public Vector3D TransformPoint(Vector3D localPointAu)
        => PositionAu + TransformDirection(localPointAu);

    /// <summary>
    /// Композиция трансформов: <c>parent * local</c> (сначала local, затем parent).
    /// </summary>
    /// <param name="parent">Родительский трансформ.</param>
    /// <param name="local">Локальный трансформ относительно родителя.</param>
    public static WorldTransform Compose(WorldTransform parent, WorldTransform local)
        => new(
            parent.TransformPoint(local.PositionAu),
            (parent.Orientation.Normalized() * local.Orientation.Normalized()).Normalized());

    /// <summary>Оператор композиции, эквивалентный <see cref="Compose"/>.</summary>
    /// <param name="parent">Родительский трансформ.</param>
    /// <param name="local">Локальный трансформ.</param>
    public static WorldTransform operator *(WorldTransform parent, WorldTransform local) => Compose(parent, local);

    /// <summary>Обратный трансформ (для перевода из родительской системы в локальную).</summary>
    public WorldTransform Inverse()
    {
        Quaternion orientation = Orientation.Normalized();
        var conjugate = new Quaternion(orientation.W, -orientation.X, -orientation.Y, -orientation.Z);
        Vector3D inversePosition = conjugate.Rotate(PositionAu) * -1.0;
        return new WorldTransform(inversePosition, conjugate);
    }

    /// <summary>Расстояние между позициями двух трансформов в а.е.</summary>
    /// <param name="other">Другой трансформ.</param>
    public double DistanceAuTo(WorldTransform other) => (PositionAu - other.PositionAu).Length;

    /// <summary>Проверяет конечность и нормализует ориентацию; бросает исключение при некорректных числах.</summary>
    /// <exception cref="ArgumentException">Если позиция или кватернион содержат NaN/бесконечность.</exception>
    public WorldTransform Validated()
    {
        if (!IsFinite)
        {
            throw new ArgumentException("Трансформ содержит неконечные компоненты.", nameof(PositionAu));
        }

        return new WorldTransform(PositionAu, Orientation.Normalized());
    }
}
