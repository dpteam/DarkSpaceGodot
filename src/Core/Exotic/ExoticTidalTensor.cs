using DarkSpace.Core.Data;

namespace DarkSpace.Core.Exotic;

/// <summary>
/// Приливный тензор ньютоновского точечного поля в точке: T_ij = μ·(3·n_i·n_j − δ_ij)/r³.
/// </summary>
/// <remarks>
/// Приливное ускорение на разнесении <c>s</c> равно <c>T·s</c>: вдоль радиального направления
/// растяжение <c>+2μ/r³</c>, в поперечных направлениях сжатие <c>−μ/r³</c>. След тензора равен нулю
/// (в вакууме поле приливных сил без дивергенции). Единицы — AU/с² на единицу разнесения в AU.
/// </remarks>
/// <param name="XX">Компонента (X, X).</param>
/// <param name="XY">Компонента (X, Y).</param>
/// <param name="XZ">Компонента (X, Z).</param>
/// <param name="YX">Компонента (Y, X).</param>
/// <param name="YY">Компонента (Y, Y).</param>
/// <param name="YZ">Компонента (Y, Z).</param>
/// <param name="ZX">Компонента (Z, X).</param>
/// <param name="ZY">Компонента (Z, Y).</param>
/// <param name="ZZ">Компонента (Z, Z).</param>
public readonly record struct ExoticTidalTensor(
    double XX,
    double XY,
    double XZ,
    double YX,
    double YY,
    double YZ,
    double ZX,
    double ZY,
    double ZZ)
{
    /// <summary>Нулевой приливный тензор.</summary>
    public static ExoticTidalTensor Zero => default;

    /// <summary>След тензора (для вакуумного поля равен нулю).</summary>
    public double Trace => XX + YY + ZZ;

    /// <summary>Применяет тензор к вектору разнесения: возвращает относительное приливное ускорение.</summary>
    /// <param name="offset">Вектор разнесения между двумя точками, AU.</param>
    public Vector3D Apply(Vector3D offset)
    {
        return new Vector3D(
            (XX * offset.X) + (XY * offset.Y) + (XZ * offset.Z),
            (YX * offset.X) + (YY * offset.Y) + (YZ * offset.Z),
            (ZX * offset.X) + (ZY * offset.Y) + (ZZ * offset.Z));
    }

    /// <summary>Радиальное приливное растяжение вдоль единичного направления <paramref name="radialUnit"/>.</summary>
    /// <param name="radialUnit">Единичный радиальный вектор от объекта к точке.</param>
    public double RadialStretch(Vector3D radialUnit) => Vector3D.Dot(Apply(radialUnit), radialUnit);
}
