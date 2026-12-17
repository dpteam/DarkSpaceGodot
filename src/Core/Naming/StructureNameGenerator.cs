using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Naming;

/// <summary>
/// Детерминированный генератор коротких лорных и смешных названий построек, мегаструктур,
/// кораблей и ориентиров.
/// </summary>
/// <remarks>
/// <para>
/// Имя зависит только от <c>(worldSeed, kind, entityId)</c> и контентной версии каталога.
/// Генератор не использует системные часы, платформенный ГПСЧ, глобальные идентификаторы или
/// культуру потока. Согласование прилагательных с родом головного существительного выполняет
/// каталог шаблонов; длина результата всегда укладывается в
/// <see cref="StructureNamingLimits.MaxDisplayLength"/>.
/// </para>
/// <para>
/// Для мира используйте <see cref="GenerateUnique(ulong, StructureKind, string, StructureNameRegistry)"/>
/// или <see cref="StructureNamingService"/>: реестр закрепляет имя за сущностью и исключает дубли.
/// Чтобы добавить оттенок фракции или культуры, включите её стабильный тег в <c>entityId</c>
/// (например, <c>"faction:free-traders:station:17"</c>).
/// </para>
/// </remarks>
public static class StructureNameGenerator
{
    private const string EntityIdPrefix = "entity:";

    /// <summary>
    /// Генерирует название для сущности со строковым идентификатором без учёта реестра.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="kind">Вид постройки.</param>
    /// <param name="entityId">Идентификатор сущности (влияет на детерминированный хеш).</param>
    /// <returns>Детерминированное название, шаблон и идентификатор.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="entityId"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если вид неизвестен.</exception>
    public static StructureName Generate(ulong worldSeed, StructureKind kind, string entityId)
    {
        ArgumentNullException.ThrowIfNull(entityId);
        ValidateKind(kind);
        ulong root = StructureNamingSeeds.Root(worldSeed);
        ulong entityHash = SeedHelper.FromString(entityId);
        return BuildCandidate(root, kind, entityHash, entityId, 0);
    }

    /// <summary>
    /// Генерирует название для сущности с числовым идентификатором без учёта реестра.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="kind">Вид постройки.</param>
    /// <param name="entityId">Числовой идентификатор сущности.</param>
    /// <returns>Детерминированное название, шаблон и канонический идентификатор <c>entity:&lt;id&gt;</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если вид неизвестен.</exception>
    public static StructureName Generate(ulong worldSeed, StructureKind kind, ulong entityId)
    {
        ValidateKind(kind);
        return Generate(worldSeed, kind, FormatEntityId(entityId));
    }

    /// <summary>
    /// Возвращает закреплённое в реестре имя сущности или детерминированно подбирает новое
    /// уникальное имя и регистрирует его.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="kind">Вид постройки.</param>
    /// <param name="entityId">Идентификатор сущности.</param>
    /// <param name="registry">Реестр занятых имён и закреплённых сущностей.</param>
    /// <returns>
    /// Существующая запись реестра (если сущность уже названа) либо новое уникальное название.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// Если <paramref name="entityId"/> или <paramref name="registry"/> равен <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentException">Если идентификатор после нормализации пуст или слишком длинный.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если вид неизвестен.</exception>
    /// <exception cref="InvalidOperationException">Если реестр заполнен или не удалось подобрать имя.</exception>
    public static StructureName GenerateUnique(
        ulong worldSeed,
        StructureKind kind,
        string entityId,
        StructureNameRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(entityId);
        ArgumentNullException.ThrowIfNull(registry);
        ValidateKind(kind);
        string normalizedId = StructureNameRegistry.NormalizeEntityId(entityId);
        if (normalizedId.Length == 0)
        {
            throw new ArgumentException("Идентификатор сущности не должен быть пустым.", nameof(entityId));
        }

        if (normalizedId.Length > StructureNamingLimits.MaxEntityIdLength)
        {
            throw new ArgumentException("Идентификатор сущности слишком длинный.", nameof(entityId));
        }

        if (registry.TryGet(normalizedId, out StructureNameEntry? existing) && existing is not null)
        {
            return new StructureName(existing.Name, existing.Kind, existing.Pattern, existing.EntityId);
        }

        if (registry.Count >= StructureNamingLimits.MaxEntries)
        {
            throw new InvalidOperationException("Реестр названий заполнен.");
        }

        ulong root = StructureNamingSeeds.Root(worldSeed);
        ulong entityHash = SeedHelper.FromString(normalizedId);
        for (int attempt = 0; attempt < StructureNamingLimits.MaxGenerationAttempts; attempt++)
        {
            StructureName candidate = BuildCandidate(root, kind, entityHash, normalizedId, attempt);
            if (!IsAcceptable(candidate.Name))
            {
                continue;
            }

            if (registry.TryRegister(normalizedId, kind, candidate.Name, candidate.Pattern))
            {
                return candidate;
            }
        }

        StructureName fallback = BuildFallback(kind, normalizedId, registry);
        if (registry.TryRegister(normalizedId, kind, fallback.Name, fallback.Pattern))
        {
            return fallback;
        }

        throw new InvalidOperationException("Не удалось подобрать уникальное название.");
    }

    /// <summary>
    /// Генерирует название для сущности с числовым идентификатором и закрепляет его в реестре.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="kind">Вид постройки.</param>
    /// <param name="entityId">Числовой идентификатор сущности.</param>
    /// <param name="registry">Реестр занятых имён.</param>
    /// <returns>Закреплённое название.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="registry"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если вид неизвестен.</exception>
    /// <exception cref="InvalidOperationException">Если реестр заполнен или не удалось подобрать имя.</exception>
    public static StructureName GenerateUnique(
        ulong worldSeed,
        StructureKind kind,
        ulong entityId,
        StructureNameRegistry registry)
        => GenerateUnique(worldSeed, kind, FormatEntityId(entityId), registry);

    /// <summary>
    /// Возвращает детерминированный список превью названий для одного вида или для всех видов
    /// по кругу (если <paramref name="kindFilter"/> равен <see langword="null"/>).
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="kindFilter">Вид постройки или <see langword="null"/> для всех видов.</param>
    /// <param name="count">Число строк (1..<see cref="StructureNamingLimits.MaxPreviewCount"/>).</param>
    /// <param name="page">Номер страницы (с нуля); страницы не зависят от предыдущих вызовов.</param>
    /// <returns>Строки превью в порядке индексов; имена внутри страницы уникальны.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Если <paramref name="count"/> вне диапазона, <paramref name="page"/> отрицателен или вид неизвестен.
    /// </exception>
    public static IReadOnlyList<StructureNamePreview> Query(
        ulong worldSeed,
        StructureKind? kindFilter,
        int count,
        int page = 0)
    {
        if (count <= 0 || count > StructureNamingLimits.MaxPreviewCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(count),
                count,
                "Число строк превью должно быть в диапазоне 1.." + StructureNamingLimits.MaxPreviewCount + ".");
        }

        if (page < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(page), page, "Номер страницы превью не может быть отрицательным.");
        }

        if (kindFilter is { } filterKind)
        {
            ValidateKind(filterKind);
        }

        var registry = new StructureNameRegistry(worldSeed);
        var results = new List<StructureNamePreview>(count);
        long offset = (long)page * count;
        IReadOnlyList<StructureKind> allKinds = StructureKindInfo.All;
        for (int i = 0; i < count; i++)
        {
            long globalIndex = offset + i;
            StructureKind kind;
            string entityId;
            if (kindFilter is { } specificKind)
            {
                kind = specificKind;
                entityId = string.Create(
                    CultureInfo.InvariantCulture,
                    $"preview:{StructureKindInfo.Key(specificKind)}:{globalIndex}");
            }
            else
            {
                kind = allKinds[(int)(globalIndex % allKinds.Count)];
                entityId = string.Create(CultureInfo.InvariantCulture, $"preview:all:{globalIndex}");
            }

            StructureName item = GenerateUnique(worldSeed, kind, entityId, registry);
            results.Add(new StructureNamePreview(i, item));
        }

        return results;
    }

    /// <summary>Возвращает детерминированное превью названий одного вида.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="kind">Вид постройки.</param>
    /// <param name="count">Число строк (1..<see cref="StructureNamingLimits.MaxPreviewCount"/>).</param>
    /// <param name="page">Номер страницы (с нуля).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если параметры вне допустимых границ.</exception>
    public static IReadOnlyList<StructureNamePreview> Preview(
        ulong worldSeed,
        StructureKind kind,
        int count,
        int page = 0)
        => Query(worldSeed, kind, count, page);

    /// <summary>Возвращает детерминированное превью названий всех видов по кругу.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="count">Число строк (1..<see cref="StructureNamingLimits.MaxPreviewCount"/>).</param>
    /// <param name="page">Номер страницы (с нуля).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если параметры вне допустимых границ.</exception>
    public static IReadOnlyList<StructureNamePreview> PreviewAll(
        ulong worldSeed,
        int count,
        int page = 0)
        => Query(worldSeed, null, count, page);

    private static StructureName BuildCandidate(
        ulong root,
        StructureKind kind,
        ulong entityHash,
        string entityId,
        int attempt)
    {
        IReadOnlyList<StructureNamePattern> patterns = StructureNameCatalog.GetPatterns(kind);
        ulong patternSeed = Seed(root, kind, entityHash, StructureNameSeedPurpose.Pattern, attempt);
        StructureNamePattern pattern = patterns[new DeterministicRandom(patternSeed).NextInt(patterns.Count)];

        NameNoun[] nouns = StructureNameCatalog.Nouns(kind);
        ulong nounSeed = Seed(root, kind, entityHash, StructureNameSeedPurpose.Noun, attempt);
        NameNoun noun = nouns[new DeterministicRandom(nounSeed).NextInt(nouns.Length)];

        StructureNamePattern actual = pattern;
        string name;
        switch (pattern)
        {
            case StructureNamePattern.AdjectiveKind:
            {
                ulong seed = Seed(root, kind, entityHash, StructureNameSeedPurpose.Adjective, attempt);
                string adjective = PickAdjective(seed, noun.Gender, StructureNamingLimits.MaxDisplayLength - noun.Nominative.Length - 1);
                if (adjective.Length > 0)
                {
                    name = adjective + " " + noun.Nominative;
                }
                else
                {
                    actual = StructureNamePattern.KindQuotedAlias;
                    name = ComposeQuotedAlias(root, kind, entityHash, noun, attempt);
                }

                break;
            }

            case StructureNamePattern.KindOfGenitive:
            {
                ulong seed = Seed(root, kind, entityHash, StructureNameSeedPurpose.Genitive, attempt);
                string genitive = PickFitting(
                    StructureNameCatalog.GenitivePhrases,
                    seed,
                    StructureNamingLimits.MaxDisplayLength - noun.Nominative.Length - 1);
                if (genitive.Length > 0)
                {
                    name = noun.Nominative + " " + genitive;
                }
                else
                {
                    actual = StructureNamePattern.KindQuotedAlias;
                    name = ComposeQuotedAlias(root, kind, entityHash, noun, attempt);
                }

                break;
            }

            case StructureNamePattern.KindQuotedAlias:
                name = ComposeQuotedAlias(root, kind, entityHash, noun, attempt);
                break;

            case StructureNamePattern.KindNumber:
            {
                ulong seed = Seed(root, kind, entityHash, StructureNameSeedPurpose.Number, attempt);
                int number = new DeterministicRandom(seed).NextInt(
                    StructureNameCatalog.MinObjectNumber,
                    StructureNameCatalog.MaxObjectNumber + 1);
                name = string.Create(CultureInfo.InvariantCulture, $"{noun.Nominative} №{number}");
                break;
            }

            case StructureNamePattern.KindDedication:
            {
                ulong seed = Seed(root, kind, entityHash, StructureNameSeedPurpose.Dedication, attempt);
                const string DedicationLink = " имени ";
                string dedication = PickFitting(
                    StructureNameCatalog.Dedications,
                    seed,
                    StructureNamingLimits.MaxDisplayLength - noun.Nominative.Length - DedicationLink.Length);
                if (dedication.Length > 0)
                {
                    name = noun.Nominative + DedicationLink + dedication;
                }
                else
                {
                    actual = StructureNamePattern.KindQuotedAlias;
                    name = ComposeQuotedAlias(root, kind, entityHash, noun, attempt);
                }

                break;
            }

            case StructureNamePattern.AdjectiveKindQuotedAlias:
                name = ComposeAdjectiveQuotedAlias(root, kind, entityHash, noun, attempt, out actual);
                break;

            default:
                throw new InvalidOperationException("Неизвестный шаблон названия.");
        }

        if (!IsAcceptable(name))
        {
            actual = StructureNamePattern.KindQuotedAlias;
            name = ComposeQuotedAlias(root, kind, entityHash, noun, attempt);
        }

        return new StructureName(name, kind, actual, entityId);
    }

    private static string ComposeQuotedAlias(
        ulong root,
        StructureKind kind,
        ulong entityHash,
        NameNoun noun,
        int attempt)
    {
        ulong seed = Seed(root, kind, entityHash, StructureNameSeedPurpose.Alias, attempt);
        string alias = PickFitting(
            StructureNameCatalog.Aliases,
            seed,
            StructureNamingLimits.MaxDisplayLength - noun.Nominative.Length - 3);
        if (alias.Length == 0)
        {
            throw new InvalidOperationException("В каталоге нет прозвища, помещающегося в лимит длины.");
        }

        return noun.Nominative + " «" + alias + "»";
    }

    private static string ComposeAdjectiveQuotedAlias(
        ulong root,
        StructureKind kind,
        ulong entityHash,
        NameNoun noun,
        int attempt,
        out StructureNamePattern actual)
    {
        ulong aliasSeed = Seed(root, kind, entityHash, StructureNameSeedPurpose.Alias, attempt);
        string alias = PickFitting(
            StructureNameCatalog.Aliases,
            aliasSeed,
            StructureNamingLimits.MaxDisplayLength - noun.Nominative.Length - 3);
        if (alias.Length == 0)
        {
            actual = StructureNamePattern.AdjectiveKind;
            ulong adjectiveSeed = Seed(root, kind, entityHash, StructureNameSeedPurpose.Adjective, attempt);
            string fallbackAdjective = PickAdjective(
                adjectiveSeed,
                noun.Gender,
                StructureNamingLimits.MaxDisplayLength - noun.Nominative.Length - 1);
            if (fallbackAdjective.Length > 0)
            {
                return fallbackAdjective + " " + noun.Nominative;
            }

            actual = StructureNamePattern.KindQuotedAlias;
            return ComposeQuotedAlias(root, kind, entityHash, noun, attempt);
        }

        ulong seed = Seed(root, kind, entityHash, StructureNameSeedPurpose.Adjective, attempt);
        int maxAdjectiveLength = StructureNamingLimits.MaxDisplayLength
            - noun.Nominative.Length
            - alias.Length
            - 4;
        string adjective = PickAdjective(seed, noun.Gender, maxAdjectiveLength);
        if (adjective.Length > 0)
        {
            actual = StructureNamePattern.AdjectiveKindQuotedAlias;
            return adjective + " " + noun.Nominative + " «" + alias + "»";
        }

        actual = StructureNamePattern.KindQuotedAlias;
        return noun.Nominative + " «" + alias + "»";
    }

    private static string PickAdjective(ulong seed, GrammaticalGender gender, int maxLength)
    {
        if (maxLength <= 0)
        {
            return string.Empty;
        }

        IReadOnlyList<NameAdjective> adjectives = StructureNameCatalog.Adjectives;
        int fitCount = 0;
        for (int i = 0; i < adjectives.Count; i++)
        {
            if (adjectives[i].Form(gender).Length <= maxLength)
            {
                fitCount++;
            }
        }

        if (fitCount == 0)
        {
            return string.Empty;
        }

        int target = new DeterministicRandom(seed).NextInt(fitCount);
        for (int i = 0; i < adjectives.Count; i++)
        {
            string form = adjectives[i].Form(gender);
            if (form.Length > maxLength)
            {
                continue;
            }

            if (target == 0)
            {
                return form;
            }

            target--;
        }

        return string.Empty;
    }

    private static string PickFitting(IReadOnlyList<string> pool, ulong seed, int maxLength)
    {
        if (maxLength <= 0)
        {
            return string.Empty;
        }

        int fitCount = 0;
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i].Length <= maxLength)
            {
                fitCount++;
            }
        }

        if (fitCount == 0)
        {
            return string.Empty;
        }

        int target = new DeterministicRandom(seed).NextInt(fitCount);
        for (int i = 0; i < pool.Count; i++)
        {
            string value = pool[i];
            if (value.Length > maxLength)
            {
                continue;
            }

            if (target == 0)
            {
                return value;
            }

            target--;
        }

        return string.Empty;
    }

    private static StructureName BuildFallback(
        StructureKind kind,
        string entityId,
        StructureNameRegistry registry)
    {
        NameNoun[] nouns = StructureNameCatalog.Nouns(kind);
        NameNoun shortest = nouns[0];
        for (int i = 1; i < nouns.Length; i++)
        {
            if (nouns[i].Nominative.Length < shortest.Nominative.Length)
            {
                shortest = nouns[i];
            }
        }

        int limit = StructureNamingLimits.MaxEntries + 2;
        for (int number = 1; number <= limit; number++)
        {
            string candidate = string.Create(CultureInfo.InvariantCulture, $"{shortest.Nominative} №{number}");
            if (candidate.Length > StructureNamingLimits.MaxDisplayLength)
            {
                continue;
            }

            if (!registry.IsNameUsed(candidate))
            {
                return new StructureName(candidate, kind, StructureNamePattern.KindNumber, entityId);
            }
        }

        throw new InvalidOperationException("Не удалось подобрать запасное уникальное название.");
    }

    private static ulong Seed(
        ulong root,
        StructureKind kind,
        ulong entityHash,
        StructureNameSeedPurpose purpose,
        int attempt)
        => StructureNamingSeeds.For(root, kind, entityHash, purpose, attempt);

    private static string FormatEntityId(ulong entityId)
        => EntityIdPrefix + entityId.ToString(CultureInfo.InvariantCulture);

    private static bool IsAcceptable(string name)
        => name.Length >= StructureNamingLimits.MinDisplayLength
            && name.Length <= StructureNamingLimits.MaxDisplayLength
            && name.Trim().Length == name.Length;

    private static void ValidateKind(StructureKind kind)
    {
        if (!StructureKindInfo.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный вид постройки.");
        }
    }
}
