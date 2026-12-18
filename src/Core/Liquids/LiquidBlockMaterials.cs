namespace DarkSpace.Core.Liquids;

/// <summary>
/// Идентификаторы материалов, которые жидкость записывает в мир через
/// <see cref="ILiquidWorldSink.WriteTileMaterial"/>.
/// </summary>
/// <remarks>
/// <para>
/// Это не «настоящие» материалы поверхности, а стабильные номера для моста: адаптер поверхности
/// (следующая фаза) сопоставляет их со своими воксельными материалами/атласом. Держим их в ядре
/// числами, чтобы симуляция не зависела от Godot и от рендер-данных.
/// </para>
/// <para>Значения фиксированы: менять нельзя без миграции снимков и сейвов.</para>
/// </remarks>
public static class LiquidBlockMaterials
{
    /// <summary>Материала нет (жидкость блоков не оставляет).</summary>
    public const int None = 0;

    /// <summary>Камень: застывшая лава, осадок кислоты.</summary>
    public const int Stone = 1;

    /// <summary>Базальт/обсидиан: лава, остывшая на воздухе.</summary>
    public const int Basalt = 2;

    /// <summary>Кристалл/соль: медленный осадок кислоты.</summary>
    public const int Crystal = 3;

    /// <summary>Ил/грязь: вода с примесью.</summary>
    public const int Silt = 4;
}