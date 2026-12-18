namespace DarkSpace.Core.Liquids;

/// <summary>
/// Ячейка 3D-сетки жидкости: сколько и какой жидкости в ней, твёрдая ли она и является ли
/// частью океана/фона.
/// </summary>
/// <remarks>
/// <para>
/// Ячейка — «значение», а не ссылка: <see cref="LiquidGrid3D"/> хранит их плоским массивом,
/// поэтому копирование дешёвое, а снимок мира — это просто копия массива. Уровень измеряется
/// в целых единицах объёма: <c>Full</c> — обычная вместимость, <c>Max</c> — предел сжатия
/// столбом жидкости (см. <see cref="LiquidSettings"/>).
/// </para>
/// <para>
/// <see cref="Solid"/> блокирует любой переток: и сама ячейка, и её соседи видят в ней стену.
/// <see cref="Background"/> — «фоновая» материя (то, что стоит за проходимым слоем), она не
/// мешает жидкости течь, но сохраняется при записи блоков, чтобы представление потом знало,
/// что рисовать позади. <see cref="Ocean"/> — бесконечный источник уровня <c>Full</c>,
/// <see cref="OceanPressure"/> — добавочный напор берега в единицах за тик.
/// </para>
/// </remarks>
public readonly record struct LiquidCell
{
    /// <summary>Пустая проходимая ячейка (без жидкости и без материи).</summary>
    public static LiquidCell Empty => default;

    /// <summary>Идентификатор жидкости; <see cref="LiquidId.None"/>, если жидкости нет.</summary>
    public LiquidId LiquidId { get; init; }

    /// <summary>Объём жидкости в ячейке в целых единицах (0 — сухо).</summary>
    public ushort Level { get; init; }

    /// <summary>Твёрдый блок: жидкость сквозь него не течёт.</summary>
    public bool Solid { get; init; }

    /// <summary>Фоновая материя за проходимым слоем (сохраняется при записи блоков).</summary>
    public bool Background { get; init; }

    /// <summary>Ячейка океана: бесконечный источник, всегда доливается до <c>Full</c>.</summary>
    public bool Ocean { get; init; }

    /// <summary>Напор океана: сколько единиц за тик ячейка дополнительно вдавливает в соседей.</summary>
    public ushort OceanPressure { get; init; }

    /// <summary>В ячейке есть жидкость, и она проходима.</summary>
    public bool IsLiquid => !Solid && Level > 0 && LiquidId.IsLiquid;

    /// <summary>Ячейка пуста: ни жидкости, ни материи.</summary>
    public bool IsEmpty => !Solid && Level == 0;

    /// <summary>Твёрдый блок с необязательной фоновой материей.</summary>
    /// <param name="background">Сохранить ли фоновый слой.</param>
    public static LiquidCell SolidTile(bool background = false)
        => new() { Solid = true, Background = background };

    /// <summary>Копия ячейки с другим уровнем; нулевой уровень сбрасывает и идентификатор жидкости.</summary>
    /// <param name="level">Новый уровень в единицах.</param>
    public LiquidCell WithLevel(ushort level)
        => level == 0
            ? this with { Level = 0, LiquidId = LiquidId.None }
            : this with { Level = level };

    /// <summary>Копия ячейки с идентификатором жидкости (уровень не меняется).</summary>
    /// <param name="liquidId">Новая жидкость.</param>
    public LiquidCell WithLiquid(LiquidId liquidId) => this with { LiquidId = liquidId };
}