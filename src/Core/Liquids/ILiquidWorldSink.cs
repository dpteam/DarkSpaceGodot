namespace DarkSpace.Core.Liquids;

/// <summary>
/// Мост между симуляцией жидкости и миром: запись материала блока и уведомление о изменённом
/// регионе. Реализуется слоем поверхности/рендера (следующая фаза), поэтому интерфейс не знает
/// про Godot, меши и воксельные чанки.
/// </summary>
/// <remarks>
/// <para>
/// Вызывается только из <see cref="LiquidFlowSolver"/> и только при фактическом изменении мира:
/// <see cref="WriteTileMaterial"/> — когда жидкость оставила блок или реакция схлопнула пару
/// жидкостей в блок; <see cref="VisitRegion"/> — один раз за тик с границами всех изменённых
/// ячеек, чтобы представление перестроило только затронутые чанки (бюджет LowSpec).
/// </para>
/// <para>
/// Реализация обязана быть быстрой и без исключений: она вызывается на тике симуляции.
/// </para>
/// </remarks>
public interface ILiquidWorldSink
{
    /// <summary>Записывает материал блока в ячейку мира.</summary>
    /// <param name="x">Координата X.</param>
    /// <param name="y">Координата Y (вверх).</param>
    /// <param name="z">Координата Z.</param>
    /// <param name="materialId">Материал из <see cref="LiquidBlockMaterials"/>.</param>
    void WriteTileMaterial(int x, int y, int z, int materialId);

    /// <summary>Сообщает, что в регионе изменились ячейки (для перестроения меша/коллизий).</summary>
    /// <param name="bounds">Границы изменённого региона.</param>
    void VisitRegion(LiquidBounds bounds);
}

/// <summary>
/// Пустой приёмник мира: удобен для тестов и для симуляции без представления (headless, сервер).
/// </summary>
public sealed class NullLiquidWorldSink : ILiquidWorldSink
{
    /// <summary>Единственный экземпляр.</summary>
    public static NullLiquidWorldSink Instance { get; } = new();

    private NullLiquidWorldSink()
    {
    }

    /// <inheritdoc />
    public void WriteTileMaterial(int x, int y, int z, int materialId)
    {
    }

    /// <inheritdoc />
    public void VisitRegion(LiquidBounds bounds)
    {
    }
}