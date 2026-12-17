namespace DarkSpace.Core.Naming;

/// <summary>
/// Запись реестра названий: закрепляет уникальное имя за сущностью мира.
/// </summary>
/// <remarks>
/// Свойства доступны только для инициализации, чтобы реестр мог безопасно хранить индексы
/// уникальности и не зависеть от внешних мутаций.
/// </remarks>
public sealed class StructureNameEntry
{
    /// <summary>Нормализованный идентификатор сущности.</summary>
    public string EntityId { get; init; } = string.Empty;

    /// <summary>Вид постройки или объекта.</summary>
    public StructureKind Kind { get; init; }

    /// <summary>Закреплённое отображаемое название.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Шаблон, по которому собрано название.</summary>
    public StructureNamePattern Pattern { get; init; }
}
