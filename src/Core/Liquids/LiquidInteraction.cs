using System;

namespace DarkSpace.Core.Liquids;

/// <summary>
/// Взаимодействие двух жидкостей при контакте: они схлопываются в твёрдый блок или одна
/// превращается в другую.
/// </summary>
/// <remarks>
/// <para>
/// Порт опции <c>interactions</c> прототипа <c>FlowingLiquidAgent</c>. Контакт считается
/// состоявшимся, когда поток из ячейки A пытается войти в ячейку с другой жидкостью B:
/// в реакцию идёт <c>min(уровень A, уровень B)</c> единиц с обеих сторон. Реакция — это сток:
/// единицы уходят из сетки (пар, шлак), поэтому сохранение объёма проверяется отдельно от
/// сценариев взаимодействия.
/// </para>
/// <para>
/// Пара нормализуется по возрастанию <see cref="LiquidId"/>, поэтому порядок регистрации
/// «вода + лава» и «лава + вода» эквивалентен и детерминирован.
/// </para>
/// </remarks>
public sealed record LiquidInteraction
{
    /// <summary>Первая жидкость пары.</summary>
    public required LiquidId First { get; init; }

    /// <summary>Вторая жидкость пары.</summary>
    public required LiquidId Second { get; init; }

    /// <summary>В результате образуется твёрдый блок (иначе — <see cref="ResultLiquid"/>).</summary>
    public bool ProducesSolid { get; init; }

    /// <summary>Материал блока для представления, если <see cref="ProducesSolid"/>.</summary>
    public int BlockMaterialId { get; init; } = LiquidBlockMaterials.None;

    /// <summary>Жидкость, в которую превращается вторая ячейка, если блок не образуется.</summary>
    public LiquidId ResultLiquid { get; init; } = LiquidId.None;

    /// <summary>Пара в нормализованном виде (меньший идентификатор первым).</summary>
    /// <returns>Ключ взаимодействия.</returns>
    public (LiquidId Low, LiquidId High) Key()
        => First.Value <= Second.Value ? (First, Second) : (Second, First);

    /// <summary>Проверяет, что взаимодействие задано корректно.</summary>
    /// <exception cref="ArgumentException">Если идентификаторы совпадают/пусты или не задан результат.</exception>
    public void Validate()
    {
        if (First.IsNone || Second.IsNone)
        {
            throw new ArgumentException("Обе жидкости взаимодействия должны быть заданы.", nameof(First));
        }

        if (First.Value == Second.Value)
        {
            throw new ArgumentException("Жидкость не может взаимодействовать сама с собой.", nameof(Second));
        }

        if (ProducesSolid && BlockMaterialId == LiquidBlockMaterials.None)
        {
            throw new ArgumentException("Для твёрдого результата нужен BlockMaterialId.", nameof(BlockMaterialId));
        }

        if (!ProducesSolid && ResultLiquid.IsNone)
        {
            throw new ArgumentException("Для жидкого результата нужен ResultLiquid.", nameof(ResultLiquid));
        }
    }
}