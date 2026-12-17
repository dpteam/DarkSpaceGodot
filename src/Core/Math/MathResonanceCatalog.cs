namespace DarkSpace.Core.MathCore;

/// <summary>
/// «Ключ Архитектора» — резонансная частота, привязанная к математической константе.
/// </summary>
/// <param name="Id">Стабильный идентификатор ключа.</param>
/// <param name="Name">Название ключа.</param>
/// <param name="FrequencyHz">Резонансная частота, Гц.</param>
/// <param name="ConstantId">Связанная константа каталога.</param>
/// <param name="KeyCode">Код ключа для интерфейса/журнала (латиница и цифры).</param>
/// <param name="Hint">Лорная подсказка, не раскрывающая ответ сразу.</param>
/// <param name="Tags">Теги каталога констант.</param>
public sealed record ArchitectKeyDefinition(
    string Id,
    string Name,
    double FrequencyHz,
    string ConstantId,
    string KeyCode,
    string Hint,
    MathConstantTag Tags);

/// <summary>
/// Каталог резонансных частот и «ключей Архитектора» как статических данных.
/// </summary>
/// <remarks>
/// Частоты — игровые артефакты, а не физические эталоны: они выводятся из констант
/// (<c>440·(φ−1)</c>, <c>110·π</c> и т. п.) и используются головоломками, аудио и лором.
/// Каталог не читает файлы и не зависит от платформы.
/// </remarks>
public static class MathResonanceCatalog
{
    /// <summary>Версия набора резонансов.</summary>
    public const int CatalogVersion = 1;

    private static readonly ArchitectKeyDefinition[] Keys =
    {
        new(
            "key-phi",
            "Золотой ключ",
            440.0 * (MathConstants.Phi - 1.0),
            "phi",
            "ARK-PHI-1618",
            "Частота ниже до первой октавы: возьмите недостающую часть золотого деления.",
            MathConstantTag.Audio | MathConstantTag.Geometry),
        new(
            "key-plastic",
            "Пластический ключ",
            440.0 * MathConstants.Plastic,
            "plastic",
            "ARK-PLA-1324",
            "Ключ звучит между ре и ми: пластическое число умножено на камертон.",
            MathConstantTag.Audio | MathConstantTag.Geometry),
        new(
            "key-apery",
            "Ключ Апери",
            440.0 * MathConstants.Apery,
            "apery",
            "ARK-APE-1202",
            "Почти 528 Гц; дзета-функция в тройке натягивает струну.",
            MathConstantTag.Audio | MathConstantTag.NumberTheory),
        new(
            "key-e",
            "Ключ экспоненты",
            110.0 * MathConstants.E,
            "e",
            "ARK-EXP-2718",
            "Рост начинается с низкой ноты и умножается на e.",
            MathConstantTag.Audio | MathConstantTag.Transcendental),
        new(
            "key-pi",
            "Ключ окружности",
            110.0 * MathConstants.Pi,
            "pi",
            "ARK-PI-3141",
            "Четверть от камертона, умноженная на число окружности.",
            MathConstantTag.Audio | MathConstantTag.Geometry),
        new(
            "key-feigenbaum",
            "Ключ хаоса",
            100.0 * MathConstants.FeigenbaumDelta,
            "feigenbaum-delta",
            "ARK-FEI-4669",
            "После этого ключа каскад удвоений срывается в шум.",
            MathConstantTag.Audio | MathConstantTag.Chaos),
    };

    /// <summary>Все ключи в порядке объявления.</summary>
    public static IReadOnlyList<ArchitectKeyDefinition> All => Keys;

    /// <summary>Число ключей в каталоге.</summary>
    public static int Count => Keys.Length;

    /// <summary>Возвращает ключ по идентификатору без учёта регистра.</summary>
    /// <param name="id">Идентификатор ключа.</param>
    /// <returns>Описание ключа.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Если ключ не найден.</exception>
    public static ArchitectKeyDefinition Get(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (TryGet(id, out ArchitectKeyDefinition? key) && key is not null)
        {
            return key;
        }

        throw new KeyNotFoundException($"Ключ «{id}» отсутствует в каталоге резонансов.");
    }

    /// <summary>Пытается найти ключ по идентификатору без исключения.</summary>
    /// <param name="id">Идентификатор ключа (может быть <see langword="null"/>).</param>
    /// <param name="key">Найденное описание или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если ключ найден.</returns>
    public static bool TryGet(string? id, out ArchitectKeyDefinition? key)
    {
        key = null;
        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        string trimmed = id.Trim();
        for (int i = 0; i < Keys.Length; i++)
        {
            if (string.Equals(Keys[i].Id, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                key = Keys[i];
                return true;
            }
        }

        return false;
    }

    /// <summary>Возвращает все ключи, привязанные к указанной константе.</summary>
    /// <param name="constantId">Идентификатор константы.</param>
    /// <returns>Список ключей в порядке каталога; пустой, если совпадений нет.</returns>
    public static IReadOnlyList<ArchitectKeyDefinition> FindByConstant(string constantId)
    {
        var result = new List<ArchitectKeyDefinition>();
        if (string.IsNullOrWhiteSpace(constantId))
        {
            return result;
        }

        string trimmed = constantId.Trim();
        for (int i = 0; i < Keys.Length; i++)
        {
            if (string.Equals(Keys[i].ConstantId, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                result.Add(Keys[i]);
            }
        }

        return result;
    }

    /// <summary>Проверяет, что каталог не содержит дубликатов идентификаторов и кодов.</summary>
    /// <returns><see langword="true"/>, если идентификаторы и коды уникальны.</returns>
    public static bool HasUniqueIds()
    {
        for (int i = 0; i < Keys.Length; i++)
        {
            if (!MathConstantCatalog.TryGet(Keys[i].ConstantId, out _))
            {
                return false;
            }

            for (int j = i + 1; j < Keys.Length; j++)
            {
                if (string.Equals(Keys[i].Id, Keys[j].Id, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(Keys[i].KeyCode, Keys[j].KeyCode, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }
        }

        return true;
    }
}