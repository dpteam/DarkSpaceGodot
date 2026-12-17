using System;

namespace DarkSpace.Core.Naming;

/// <summary>
/// Строка детерминированного превью названий для UI, отладки и подбора контента.
/// </summary>
public sealed class StructureNamePreview
{
    /// <summary>Создаёт строку превью.</summary>
    /// <param name="index">Порядковый номер строки в ответе (с нуля).</param>
    /// <param name="item">Сгенерированное название.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="index"/> отрицателен.</exception>
    /// <exception cref="ArgumentNullException">Если <paramref name="item"/> равен <see langword="null"/>.</exception>
    public StructureNamePreview(int index, StructureName item)
    {
        if (index < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Индекс строки превью не может быть отрицательным.");
        }

        ArgumentNullException.ThrowIfNull(item);
        Index = index;
        Item = item;
    }

    /// <summary>Порядковый номер строки в ответе (с нуля).</summary>
    public int Index { get; }

    /// <summary>Сгенерированное название.</summary>
    public StructureName Item { get; }

    /// <summary>Идентификатор сущности превью.</summary>
    public string EntityId => Item.EntityId;

    /// <summary>Вид постройки или объекта.</summary>
    public StructureKind Kind => Item.Kind;

    /// <summary>Русский заголовок вида.</summary>
    public string KindTitle => Item.KindTitle;

    /// <summary>Отображаемое название.</summary>
    public string Name => Item.Name;

    /// <summary>Шаблон названия.</summary>
    public StructureNamePattern Pattern => Item.Pattern;

    /// <summary>Короткое русское название шаблона.</summary>
    public string PatternTitle => Item.PatternTitle;

    /// <summary>Каркас шаблона со слотами.</summary>
    public string PatternTemplate => StructureNameCatalog.PatternInfo(Item.Pattern).Template;

    /// <summary>Длина названия в символах.</summary>
    public int DisplayLength => Item.DisplayLength;
}
