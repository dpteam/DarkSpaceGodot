using System;
using System.Globalization;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Attractors;

/// <summary>
/// Знаковый индекс Аттрактора: положительный номер 1…256 соответствует инвертированной
/// галактике с отрицательным индексом −1…−256. Обычные галактики остаются 1…256 и с этим
/// пространством не пересекаются.
/// </summary>
public readonly record struct AttractorIndex
{
    /// <summary>Количество инвертированных галактик (равно числу обычных галактик).</summary>
    public const int Count = 256;

    /// <summary>Создаёт индекс из порядкового номера (без проверки диапазона — используйте фабрики).</summary>
    /// <param name="ordinal">Положительный номер.</param>
    public AttractorIndex(int ordinal)
    {
        Ordinal = ordinal;
    }

    /// <summary>Положительный порядковый номер 1…256.</summary>
    public int Ordinal { get; }

    /// <summary>Знаковый индекс −1…−256 (отрицательный).</summary>
    public int Signed => -Ordinal;

    /// <summary>Канонический идентификатор вида <c>attractor:-37</c>.</summary>
    public string Id => "attractor:" + Signed.ToString(CultureInfo.InvariantCulture);

    /// <summary>Валиден ли индекс (1…256).</summary>
    public bool IsValid => Ordinal >= 1 && Ordinal <= Count;

    /// <summary>Создаёт индекс из положительного номера 1…256.</summary>
    /// <param name="ordinal">Номер 1…256.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если номер вне диапазона.</exception>
    public static AttractorIndex FromOrdinal(int ordinal)
    {
        if (ordinal < 1 || ordinal > Count)
        {
            throw new ArgumentOutOfRangeException(nameof(ordinal), ordinal, "Индекс Аттрактора должен быть в диапазоне 1…256.");
        }

        return new AttractorIndex(ordinal);
    }

    /// <summary>Создаёт индекс из отрицательного знакового значения −1…−256.</summary>
    /// <param name="signedIndex">Знаковый индекс −1…−256.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс вне диапазона.</exception>
    public static AttractorIndex FromSigned(int signedIndex)
    {
        if (signedIndex > -1 || signedIndex < -Count)
        {
            throw new ArgumentOutOfRangeException(nameof(signedIndex), signedIndex, "Знаковый индекс Аттрактора должен быть в диапазоне −1…−256.");
        }

        return new AttractorIndex(-signedIndex);
    }

    /// <summary>Пытается создать индекс из отрицательного значения −1…−256.</summary>
    /// <param name="signedIndex">Знаковый индекс.</param>
    /// <param name="index">Готовый индекс или значение по умолчанию.</param>
    /// <returns><see langword="true"/>, если значение допустимо.</returns>
    public static bool TryFromSigned(int signedIndex, out AttractorIndex index)
    {
        if (signedIndex <= -1 && signedIndex >= -Count)
        {
            index = new AttractorIndex(-signedIndex);
            return true;
        }

        index = default;
        return false;
    }

    /// <summary>Разбирает строку «-37», «37» или «attractor:-37».</summary>
    /// <param name="text">Строка индекса или id.</param>
    /// <param name="index">Готовый индекс или значение по умолчанию.</param>
    /// <returns><see langword="true"/>, если строка задаёт допустимый Аттрактор.</returns>
    public static bool TryParse(string? text, out AttractorIndex index)
    {
        index = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string trimmed = text.Trim();
        const string prefix = "attractor:";
        if (trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[prefix.Length..].Trim();
        }

        if (!int.TryParse(trimmed, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int parsed))
        {
            return false;
        }

        if (parsed < 0)
        {
            return TryFromSigned(parsed, out index);
        }

        if (parsed >= 1 && parsed <= Count)
        {
            index = new AttractorIndex(parsed);
            return true;
        }

        return false;
    }

    /// <summary>Форматирует знаковый индекс для интерфейса (например, «−37»).</summary>
    /// <returns>Строка с минусом.</returns>
    public override string ToString()
        => Signed.ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// Изолированные детерминированные сиды подсистемы Аттракторов: не пересекаются с сидами
/// обычных галактик и систем (отдельный тег <c>attractors</c>).
/// </summary>
public static class AttractorSeeds
{
    /// <summary>Тег корневой соли подсистемы.</summary>
    public const string RootTag = "attractors";

    /// <summary>Корневой сид Аттракторов для мирового сида.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <returns>Детерминированный сид.</returns>
    public static ulong Root(ulong worldSeed) => SeedHelper.Combine(worldSeed, RootTag);

    /// <summary>Сид конкретного Аттрактора (изолирован от соседей и от обычных галактик).</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="signedIndex">Знаковый индекс −1…−256.</param>
    /// <returns>Детерминированный сид узла.</returns>
    public static ulong Node(ulong worldSeed, int signedIndex)
        => SeedHelper.Combine(Root(worldSeed), "attractor-node", unchecked((ulong)(-signedIndex)));

    /// <summary>Сид процедурного имени Аттрактора.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="signedIndex">Знаковый индекс −1…−256.</param>
    public static ulong Name(ulong worldSeed, int signedIndex)
        => SeedHelper.Combine(Node(worldSeed, signedIndex), "attractor-name");

    /// <summary>Сид набора аномалий Аттрактора.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="signedIndex">Знаковый индекс −1…−256.</param>
    public static ulong Anomalies(ulong worldSeed, int signedIndex)
        => SeedHelper.Combine(Node(worldSeed, signedIndex), "attractor-anomalies");

    /// <summary>Сид креативного хаоса (глючные описания не зависят от хардкорных данных).</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="signedIndex">Знаковый индекс −1…−256.</param>
    /// <param name="step">Номер шага/кадра хаоса.</param>
    public static ulong Creative(ulong worldSeed, int signedIndex, int step)
    {
        ulong pair = (unchecked((ulong)(uint)(-signedIndex)) << 32) | unchecked((uint)step);
        return SeedHelper.Combine(SeedHelper.Combine(Root(worldSeed), "attractor-creative"), pair);
    }

    /// <summary>Сид карты/раскладки слоя Аттракторов.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    public static ulong Layer(ulong worldSeed) => SeedHelper.Combine(Root(worldSeed), "attractor-layer");
}
