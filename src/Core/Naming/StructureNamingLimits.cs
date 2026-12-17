namespace DarkSpace.Core.Naming;

/// <summary>
/// Именованные ограничения модуля процедурных названий построек.
/// </summary>
/// <remarks>
/// Короткие имена рассчитаны на подписи PS1-разрешения 640×480 и на таблички в бесшовном мире.
/// Все лимиты входят в контракт детерминированной генерации и JSON-схемы реестра.
/// </remarks>
public static class StructureNamingLimits
{
    /// <summary>Максимальная длина отображаемого названия в символах (включая пробелы и кавычки).</summary>
    public const int MaxDisplayLength = 28;

    /// <summary>Минимальная длина отображаемого названия в символах.</summary>
    public const int MinDisplayLength = 3;

    /// <summary>Максимальная длина идентификатора сущности в реестре.</summary>
    public const int MaxEntityIdLength = 128;

    /// <summary>Максимальное число записей в реестре названий.</summary>
    public const int MaxEntries = 4096;

    /// <summary>Максимальное число строк, возвращаемых одним запросом превью.</summary>
    public const int MaxPreviewCount = 64;

    /// <summary>Максимальное число детерминированных попыток подобрать уникальное имя до запасного номера.</summary>
    public const int MaxGenerationAttempts = 24;
}
