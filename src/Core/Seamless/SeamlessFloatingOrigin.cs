using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Seamless;

/// <summary>Сдвиг начала координат (floating origin) между двумя кадрами/состояниями.</summary>
/// <param name="FromOriginAu">Старое начало координат в системе, а.е.</param>
/// <param name="ToOriginAu">Новое начало координат в системе, а.е.</param>
public readonly record struct OriginShift(Vector3D FromOriginAu, Vector3D ToOriginAu)
{
    /// <summary>Вектор переноса начала: <c>To − From</c>, а.е.</summary>
    public Vector3D DeltaAu => ToOriginAu - FromOriginAu;

    /// <summary>Нулевой сдвиг вокруг указанного начала.</summary>
    /// <param name="originAu">Начало координат, а.е.</param>
    public static OriginShift Zero(Vector3D originAu) => new(originAu, originAu);

    /// <summary>
    /// Пересчитывает render-space позицию после смены начала: <c>r' = r − (To − From)</c>.
    /// </summary>
    /// <param name="renderPositionAu">Позиция относительно старого начала, а.е.</param>
    public Vector3D ApplyToRenderPosition(Vector3D renderPositionAu) => renderPositionAu - DeltaAu;

    /// <summary>Пересчитывает render-space трансформ после смены начала (ориентация не меняется).</summary>
    /// <param name="renderTransform">Трансформ относительно старого начала.</param>
    public WorldTransform ApplyToRenderTransform(WorldTransform renderTransform)
        => renderTransform.WithPositionAu(renderTransform.PositionAu - DeltaAu);

    /// <summary>Переводит системную позицию сразу в новое render-space.</summary>
    /// <param name="systemPositionAu">Системная позиция, а.е.</param>
    public Vector3D SystemToNewRenderPosition(Vector3D systemPositionAu) => systemPositionAu - ToOriginAu;
}

/// <summary>Позиция для GPU/движка в одинарной точности (render-space, а.е.).</summary>
/// <param name="X">X в а.е. относительно floating origin.</param>
/// <param name="Y">Y в а.е. относительно floating origin.</param>
/// <param name="Z">Z в а.е. относительно floating origin.</param>
public readonly record struct RenderVector3F(float X, float Y, float Z)
{
    /// <summary>Переводит double-позицию render-space в float-представление.</summary>
    /// <param name="renderPositionAu">Позиция относительно начала, а.е.</param>
    public static RenderVector3F FromAu(Vector3D renderPositionAu)
        => new((float)renderPositionAu.X, (float)renderPositionAu.Y, (float)renderPositionAu.Z);

    /// <summary>Обратное преобразование во Vector3D (double).</summary>
    public Vector3D ToVector3D() => new(X, Y, Z);

    /// <summary>Максимальная абсолютная ошибка округления float относительно точной render-позиции, а.е.</summary>
    /// <param name="exactRenderAu">Точная render-позиция в double.</param>
    public double MaxErrorAu(Vector3D exactRenderAu)
    {
        double ex = Math.Abs((double)X - exactRenderAu.X);
        double ey = Math.Abs((double)Y - exactRenderAu.Y);
        double ez = Math.Abs((double)Z - exactRenderAu.Z);
        return Math.Max(ex, Math.Max(ey, ez));
    }
}

/// <summary>
/// Floating origin бесшовного мира: выбор ячейки/центра рендера, перебазирование без дрейфа
/// и перевод между системными координатами (double) и render-space (double/float).
/// </summary>
/// <remarks>
/// <para>
/// Render-space позиция всегда равна <c>system − Origin</c>. При перебазировании
/// <c>Origin'</c> вычисляется как центр ячейки сетки, содержащей камеру; сдвиг
/// <c>Δ = Origin' − Origin</c> применяется ко всем render-позициям как <c>r' = r − Δ</c>.
/// Разности между объектами при этом сохраняются с точностью double: дрейф отсутствует,
/// а скачок камеры компенсируется ровно на ту же величину.
/// </para>
/// <para>
/// Сетка задаётся размером ячейки в а.е. Для орбиты, планеты, посадки и интерьера рекомендуются
/// разные размеры ячеек (<see cref="OrbitCellSizeAu"/>, <see cref="PlanetCellSizeAu"/>,
/// <see cref="LandingCellSizeAu"/>, <see cref="InteriorCellSizeAu"/>): чем меньше ячейка,
/// тем меньше максимальная render-координата и тем выше точность float на GPU.
/// </para>
/// </remarks>
public sealed class SeamlessFloatingOrigin
{
    /// <summary>Рекомендуемая ячейка орбитального масштаба: 1e-4 а.е. ≈ 14 960 км.</summary>
    public const double OrbitCellSizeAu = 1.0e-4;

    /// <summary>Рекомендуемая ячейка планетарного масштаба: 10 км в а.е.</summary>
    public static readonly double PlanetCellSizeAu = SeamlessUnits.KilometersToAu(10.0);

    /// <summary>Рекомендуемая ячейка посадки/поверхности: 100 м в а.е.</summary>
    public static readonly double LandingCellSizeAu = SeamlessUnits.MetersToAu(100.0);

    /// <summary>Рекомендуемая ячейка интерьера: 2 м в а.е.</summary>
    public static readonly double InteriorCellSizeAu = SeamlessUnits.MetersToAu(2.0);

    /// <summary>Создаёт floating origin с заданным размером ячейки и начальным началом координат.</summary>
    /// <param name="cellSizeAu">Размер ячейки сетки в а.е. (конечный, положительный).</param>
    /// <param name="initialOriginAu">Начальное начало координат в системе, а.е.; по умолчанию ноль.</param>
    /// <exception cref="ArgumentOutOfRangeException">Некорректный размер ячейки или начало.</exception>
    public SeamlessFloatingOrigin(double cellSizeAu, Vector3D? initialOriginAu = null)
    {
        if (!double.IsFinite(cellSizeAu) || cellSizeAu <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(cellSizeAu),
                cellSizeAu,
                "Размер ячейки floating origin должен быть конечным и положительным.");
        }

        Vector3D origin = initialOriginAu ?? Vector3D.Zero;
        RequireFinite(origin, nameof(initialOriginAu));
        CellSizeAu = cellSizeAu;
        OriginAu = origin;
    }

    /// <summary>Размер ячейки сетки, а.е.</summary>
    public double CellSizeAu { get; }

    /// <summary>Текущее начало координат (render-space ноль) в системных координатах, а.е.</summary>
    public Vector3D OriginAu { get; private set; }

    /// <summary>Сколько раз начало координат фактически менялось.</summary>
    public int RebaseCount { get; private set; }

    /// <summary>Последний сдвиг начала координат (в том числе нулевой).</summary>
    public OriginShift LastShift { get; private set; }

    /// <summary>Индекс ячейки, в которой лежит текущее начало координат.</summary>
    public (long X, long Y, long Z) OriginCell => CellOf(OriginAu);

    /// <summary>Создаёт floating origin с началом в центре ячейки, содержащей точку.</summary>
    /// <param name="systemPositionAu">Системная позиция (например, камера/корабль), а.е.</param>
    /// <param name="cellSizeAu">Размер ячейки, а.е.</param>
    public static SeamlessFloatingOrigin AroundCell(Vector3D systemPositionAu, double cellSizeAu)
    {
        var probe = new SeamlessFloatingOrigin(cellSizeAu);
        (long x, long y, long z) = probe.CellOf(systemPositionAu);
        Vector3D center = probe.CellCenterAu(x, y, z);
        return new SeamlessFloatingOrigin(cellSizeAu, center);
    }

    /// <summary>Возвращает индекс ячейки сетки для системной позиции (детерминированный floor).</summary>
    /// <param name="systemPositionAu">Системная позиция, а.е.</param>
    public (long X, long Y, long Z) CellOf(Vector3D systemPositionAu)
    {
        RequireFinite(systemPositionAu, nameof(systemPositionAu));
        return (
            FloorToLong(systemPositionAu.X / CellSizeAu),
            FloorToLong(systemPositionAu.Y / CellSizeAu),
            FloorToLong(systemPositionAu.Z / CellSizeAu));
    }

    /// <summary>Возвращает системные координаты центра ячейки по её индексу.</summary>
    /// <param name="cellX">Индекс ячейки по X.</param>
    /// <param name="cellY">Индекс ячейки по Y.</param>
    /// <param name="cellZ">Индекс ячейки по Z.</param>
    public Vector3D CellCenterAu(long cellX, long cellY, long cellZ)
        => new(
            (cellX + 0.5) * CellSizeAu,
            (cellY + 0.5) * CellSizeAu,
            (cellZ + 0.5) * CellSizeAu);

    /// <summary>Переводит системную позицию в render-space текущего начала.</summary>
    /// <param name="systemPositionAu">Системная позиция, а.е.</param>
    public Vector3D SystemToRender(Vector3D systemPositionAu)
    {
        RequireFinite(systemPositionAu, nameof(systemPositionAu));
        return systemPositionAu - OriginAu;
    }

    /// <summary>Переводит render-space позицию обратно в системные координаты.</summary>
    /// <param name="renderPositionAu">Позиция относительно текущего начала, а.е.</param>
    public Vector3D RenderToSystem(Vector3D renderPositionAu)
    {
        RequireFinite(renderPositionAu, nameof(renderPositionAu));
        return renderPositionAu + OriginAu;
    }

    /// <summary>Переводит системную позицию в float render-space (для границы с движком).</summary>
    /// <param name="systemPositionAu">Системная позиция, а.е.</param>
    public RenderVector3F SystemToRenderFloat(Vector3D systemPositionAu)
        => RenderVector3F.FromAu(SystemToRender(systemPositionAu));

    /// <summary>Переводит системный трансформ в render-space трансформ.</summary>
    /// <param name="systemTransform">Трансформ в системе.</param>
    public WorldTransform SystemToRenderTransform(WorldTransform systemTransform)
    {
        RequireFinite(systemTransform.PositionAu, nameof(systemTransform));
        return systemTransform.WithPositionAu(systemTransform.PositionAu - OriginAu);
    }

    /// <summary>Переводит render-space трансформ обратно в системный.</summary>
    /// <param name="renderTransform">Трансформ относительно текущего начала.</param>
    public WorldTransform RenderToSystemTransform(WorldTransform renderTransform)
    {
        RequireFinite(renderTransform.PositionAu, nameof(renderTransform));
        return renderTransform.WithPositionAu(renderTransform.PositionAu + OriginAu);
    }

    /// <summary>
    /// Переносит начало координат в заданную системную точку и возвращает сдвиг для
    /// пересчёта уже отрисованных render-позиций.
    /// </summary>
    /// <param name="newOriginAu">Новое начало координат в системе, а.е.</param>
    /// <returns>Сдвиг <c>From → To</c>; при совпадении начала — нулевой сдвиг.</returns>
    public OriginShift RebaseTo(Vector3D newOriginAu)
    {
        RequireFinite(newOriginAu, nameof(newOriginAu));
        Vector3D oldOrigin = OriginAu;
        var shift = new OriginShift(oldOrigin, newOriginAu);
        OriginAu = newOriginAu;
        LastShift = shift;
        if (newOriginAu.X != oldOrigin.X || newOriginAu.Y != oldOrigin.Y || newOriginAu.Z != oldOrigin.Z)
        {
            RebaseCount++;
        }

        return shift;
    }

    /// <summary>Переносит начало координат в центр ячейки, содержащей указанную системную точку.</summary>
    /// <param name="systemPositionAu">Системная точка (обычно камера), а.е.</param>
    public OriginShift RebaseToCellCenter(Vector3D systemPositionAu)
    {
        (long x, long y, long z) = CellOf(systemPositionAu);
        return RebaseTo(CellCenterAu(x, y, z));
    }

    /// <summary>
    /// Проверяет, вышла ли камера из текущей ячейки начала координат, и при необходимости
    /// перебазирует начало в центр новой ячейки.
    /// </summary>
    /// <param name="cameraSystemAu">Системная позиция камеры, а.е.</param>
    /// <param name="shift">Сдвиг начала координат (нулевой, если перебазирование не требовалось).</param>
    /// <returns><see langword="true"/>, если начало координат было перенесено.</returns>
    public bool TryRebaseForCamera(Vector3D cameraSystemAu, out OriginShift shift)
    {
        (long cx, long cy, long cz) = CellOf(cameraSystemAu);
        (long ox, long oy, long oz) = OriginCell;
        if (cx == ox && cy == oy && cz == oz)
        {
            shift = OriginShift.Zero(OriginAu);
            LastShift = shift;
            return false;
        }

        shift = RebaseTo(CellCenterAu(cx, cy, cz));
        return true;
    }

    /// <summary>Вариант <see cref="TryRebaseForCamera"/> без out-параметра: сдвиг или <see langword="null"/>.</summary>
    /// <param name="cameraSystemAu">Системная позиция камеры, а.е.</param>
    public OriginShift? RebaseForCamera(Vector3D cameraSystemAu)
        => TryRebaseForCamera(cameraSystemAu, out OriginShift shift) ? shift : null;

    private static long FloorToLong(double value)
    {
        double floored = Math.Floor(value);
        if (floored >= 9.0e18 || floored <= -9.0e18)
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "Координата выходит за диапазон индексов ячеек.");
        }

        return (long)floored;
    }

    private static void RequireFinite(Vector3D value, string parameterName)
    {
        if (!double.IsFinite(value.X) || !double.IsFinite(value.Y) || !double.IsFinite(value.Z))
        {
            throw new ArgumentOutOfRangeException(parameterName, value, "Координата должна быть конечной.");
        }
    }
}
