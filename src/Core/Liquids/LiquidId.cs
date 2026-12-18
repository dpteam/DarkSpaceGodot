using System;

namespace DarkSpace.Core.Liquids;

/// <summary>
/// Идентификатор жидкости в 3D-ядре симуляции.
/// </summary>
/// <remarks>
/// <para>
/// Идентификатор — это не «тип движения», а ключ в <see cref="LiquidCatalog"/>: поведение
/// (скорости, пороги, блоки, испарение, взаимодействия) задаётся настройками каталога и может
/// подменяться данными без правки кода. Значения 1..3 закреплены за дефолтными жидкостями
/// (<see cref="Water"/>, <see cref="Lava"/>, <see cref="Acid"/>), остальные свободны для контента.
/// </para>
/// <para>
/// Порт идеи <c>FlowingLiquidAgent</c> (DarkSpaceCpp): там жидкость тоже описывалась числами
/// настроек, а не отдельным классом на каждый вид. Ноль — «жидкости нет» и он никогда не
/// участвует в перетоках.
/// </para>
/// </remarks>
public readonly record struct LiquidId(int Value) : IComparable<LiquidId>
{
    /// <summary>Отсутствие жидкости (пустая ячейка или твёрдый блок).</summary>
    public static LiquidId None => new(0);

    /// <summary>Вода: базовая жидкость, течёт быстро и далеко.</summary>
    public static LiquidId Water => new(1);

    /// <summary>Лава: медленная, вязкая, оставляет застывшие блоки.</summary>
    public static LiquidId Lava => new(2);

    /// <summary>Кислота: течёт как вода, но разъедает и испаряется.</summary>
    public static LiquidId Acid => new(3);

    /// <summary>Признак «жидкости нет».</summary>
    public bool IsNone => Value <= 0;

    /// <summary>Признак зарегистрированной (положительной) жидкости.</summary>
    public bool IsLiquid => Value > 0;

    /// <inheritdoc />
    public int CompareTo(LiquidId other) => Value.CompareTo(other.Value);

    /// <inheritdoc />
    public override string ToString() => Value <= 0 ? "none" : "liquid#" + Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}