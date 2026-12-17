using System;

namespace DarkSpace.Core.Naming;

/// <summary>
/// Результат детерминированной генерации названия постройки или объекта.
/// </summary>
public sealed class StructureName
{
    /// <summary>Создаёт результат генерации.</summary>
    /// <param name="name">Отображаемое название.</param>
    /// <param name="kind">Вид постройки.</param>
    /// <param name="pattern">Шаблон, по которому собрано название.</param>
    /// <param name="entityId">Идентификатор сущности, для которой сгенерировано название.</param>
    /// <exception cref="ArgumentException">Если название пустое или содержит только пробелы.</exception>
    /// <exception cref="ArgumentNullException">Если <paramref name="entityId"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если вид или шаблон неизвестны.</exception>
    public StructureName(string name, StructureKind kind, StructureNamePattern pattern, string entityId)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Название не должно быть пустым.", nameof(name));
        }

        ArgumentNullException.ThrowIfNull(entityId);
        if (!StructureKindInfo.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный вид постройки.");
        }

        // Проверяет, что шаблон объявлен в каталоге.
        StructureNameCatalog.PatternInfo(pattern);
        Name = name;
        Kind = kind;
        Pattern = pattern;
        EntityId = entityId;
    }

    /// <summary>Отображаемое название (не длиннее <see cref="StructureNamingLimits.MaxDisplayLength"/>).</summary>
    public string Name { get; }

    /// <summary>Вид постройки или объекта.</summary>
    public StructureKind Kind { get; }

    /// <summary>Шаблон, по которому собрано название.</summary>
    public StructureNamePattern Pattern { get; }

    /// <summary>Идентификатор сущности, для которой сгенерировано название.</summary>
    public string EntityId { get; }

    /// <summary>Русский заголовок вида для подписей и интерфейса.</summary>
    public string KindTitle => StructureKindInfo.Title(Kind);

    /// <summary>Короткое русское название шаблона для интерфейса.</summary>
    public string PatternTitle => StructureNameCatalog.PatternInfo(Pattern).Title;

    /// <summary>Длина отображаемого названия в символах.</summary>
    public int DisplayLength => Name.Length;
}
