using System;
using System.Collections.Generic;
using DarkSpace.Core.PlayerEditor;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Secrets.CosmeticsLoot;

/// <summary>
/// Детерминированная раскладка секретных находок по местам мира: каждый предмет каталога разбит
/// на фрагменты (по редкости), разложенные по совместимым типам мест (руины, затонувшие корабли,
/// пиратские тайники, планемо/аномалии, секреты поселений).
/// </summary>
/// <remarks>
/// <para>
/// Раскладка полностью детерминирована: для <c>(worldSeed)</c> типы мест перемешиваются внутренним
/// <see cref="DeterministicRandom"/> из фиксированного пула квот, затем каждый предмет в порядке
/// каталога получает уникальные места, совместимые с его источником и таблицей редкости. Один и тот
/// же мир всегда даёт одну и ту же карту фрагментов, разные миры — разные. Оставшиеся места пустые:
/// их редкость выпадает по таблице типа места и нужна сканеру/подсказкам.
/// </para>
/// <para>
/// Методы не бросают исключений на мусорных ключах и индексах вне границ: возвращается
/// <see langword="null"/> или пустой список.
/// </para>
/// </remarks>
public static class SecretCosmeticsLootCatalog
{
    /// <summary>Сколько систем участвует в раскладке (0..<see cref="SystemSpan"/>−1).</summary>
    public const int SystemSpan = SecretCosmeticsCatalog.SystemSpan;

    /// <summary>Сколько тел в системе участвует в раскладке (0..<see cref="BodySpan"/>−1).</summary>
    public const int BodySpan = SecretCosmeticsCatalog.BodySpan;

    /// <summary>Всего мест в мире: <see cref="SystemSpan"/> × <see cref="BodySpan"/>.</summary>
    public const int SiteSpan = SystemSpan * BodySpan;

    /// <summary>Соль перемешивания типов мест: меняет карту мира, не затрагивая другие подсистемы.</summary>
    public const string LayoutSalt = "secret-cosmetics-loot-layout-v1";

    /// <summary>Соль сида места.</summary>
    public const string SiteSeedSalt = "secret-cosmetics-loot-site-v1";

    /// <summary>Соль выбора мест для фрагментов конкретного предмета.</summary>
    public const string FragmentSalt = "secret-cosmetics-loot-fragment-v1";

    /// <summary>
    /// Строит детерминированную раскладку всех мест мира. Результат отсортирован по
    /// <see cref="SecretCosmeticsLootSite.SiteIndex"/>; места с фрагментами идут первыми в порядке
    /// каталога предметов только внутри выбора мест, а в списке — по индексу места.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной (влияет на все типы, редкости и места).</param>
    /// <returns>
    /// Массив из <see cref="SiteSpan"/> мест; одно и то же зерно всегда даёт одинаковый результат.
    /// </returns>
    public static IReadOnlyList<SecretCosmeticsLootSite> Layout(ulong worldSeed)
    {
        SecretCosmeticsLootSiteKind[] kinds = SecretCosmeticsLootTables.BuildKindPool();
        var layoutRng = new DeterministicRandom(SeedHelper.Combine(worldSeed, LayoutSalt));
        layoutRng.Shuffle(kinds);

        var itemKeys = new string[SiteSpan];
        Array.Fill(itemKeys, string.Empty);
        var fragmentIndex = new int[SiteSpan];
        var fragmentCount = new int[SiteSpan];
        var rarities = new SecretCosmeticRarity[SiteSpan];

        foreach (SecretCosmeticItem item in SecretCosmeticsCatalog.All)
        {
            int required = SecretCosmeticsLootTables.FragmentRequirement(item.Rarity);
            IReadOnlyList<SecretCosmeticsLootSiteKind> allowed = SecretCosmeticsLootTables.AllowedKinds(item.Source);
            var candidates = new List<int>(SiteSpan);
            for (int siteIndex = 0; siteIndex < SiteSpan; siteIndex++)
            {
                if (itemKeys[siteIndex].Length == 0
                    && ContainsKind(allowed, kinds[siteIndex])
                    && SecretCosmeticsLootTables.AllowsRarity(kinds[siteIndex], item.Rarity))
                {
                    candidates.Add(siteIndex);
                }
            }

            if (candidates.Count < required)
            {
                // Страховка: если совместимых мест не хватило, берём любое свободное место,
                // где таблица редкости допускает эту редкость (раскладка остаётся детерминированной).
                for (int siteIndex = 0; siteIndex < SiteSpan; siteIndex++)
                {
                    if (itemKeys[siteIndex].Length == 0
                        && SecretCosmeticsLootTables.AllowsRarity(kinds[siteIndex], item.Rarity)
                        && !candidates.Contains(siteIndex))
                    {
                        candidates.Add(siteIndex);
                    }
                }
            }

            var pickRng = new DeterministicRandom(
                SeedHelper.Combine(worldSeed, FragmentSalt, SeedHelper.FromString(item.Key)));
            pickRng.Shuffle(candidates);
            int taken = Math.Min(required, candidates.Count);
            for (int fragment = 0; fragment < taken; fragment++)
            {
                int siteIndex = candidates[fragment];
                itemKeys[siteIndex] = item.Key;
                fragmentIndex[siteIndex] = fragment;
                fragmentCount[siteIndex] = taken;
                rarities[siteIndex] = item.Rarity;
            }
        }

        var sites = new SecretCosmeticsLootSite[SiteSpan];
        for (int siteIndex = 0; siteIndex < SiteSpan; siteIndex++)
        {
            string key = itemKeys[siteIndex];
            ulong siteSeed;
            if (key.Length == 0)
            {
                var siteRng = new DeterministicRandom(
                    SeedHelper.Combine(worldSeed, SiteSeedSalt, (ulong)siteIndex));
                rarities[siteIndex] = SecretCosmeticsLootTables.RarityForRoll(
                    kinds[siteIndex],
                    siteRng.NextInt(SecretCosmeticsLootTables.WeightSum));
                siteSeed = SeedHelper.Combine(worldSeed, SiteSeedSalt, (ulong)siteIndex);
            }
            else
            {
                siteSeed = SeedHelper.Combine(
                    SeedHelper.Combine(worldSeed, SiteSeedSalt),
                    (ulong)siteIndex,
                    SeedHelper.FromString(key));
            }

            sites[siteIndex] = new SecretCosmeticsLootSite(
                worldSeed,
                siteIndex,
                siteIndex / BodySpan,
                siteIndex % BodySpan,
                kinds[siteIndex],
                key,
                rarities[siteIndex],
                fragmentIndex[siteIndex],
                fragmentCount[siteIndex],
                siteSeed);
        }

        return sites;
    }

    /// <summary>
    /// Возвращает место в указанной ячейке система × тело либо <see langword="null"/> вне границ.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="bodyIndex">Индекс тела.</param>
    /// <returns>Место ячейки или <see langword="null"/>.</returns>
    public static SecretCosmeticsLootSite? SiteAt(ulong worldSeed, int systemIndex, int bodyIndex)
    {
        if (systemIndex < 0 || systemIndex >= SystemSpan || bodyIndex < 0 || bodyIndex >= BodySpan)
        {
            return null;
        }

        return Layout(worldSeed)[(systemIndex * BodySpan) + bodyIndex];
    }

    /// <summary>
    /// Возвращает место по глобальному индексу либо <see langword="null"/> вне диапазона.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="siteIndex">Глобальный индекс места.</param>
    /// <returns>Место или <see langword="null"/>.</returns>
    public static SecretCosmeticsLootSite? SiteByIndex(ulong worldSeed, int siteIndex)
    {
        if (siteIndex < 0 || siteIndex >= SiteSpan)
        {
            return null;
        }

        return Layout(worldSeed)[siteIndex];
    }

    /// <summary>
    /// Отвечает на вопрос «какой фрагмент находки лежит здесь»: предмет ячейки либо
    /// <see langword="null"/> для пустого места и индексов вне границ.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="bodyIndex">Индекс тела.</param>
    /// <returns>Предмет-находка или <see langword="null"/>.</returns>
    public static SecretCosmeticItem? ItemAt(ulong worldSeed, int systemIndex, int bodyIndex)
    {
        SecretCosmeticsLootSite? site = SiteAt(worldSeed, systemIndex, bodyIndex);
        return site.HasValue && site.Value.HasItem ? SecretCosmeticsCatalog.Find(site.Value.ItemKey) : null;
    }

    /// <summary>
    /// Все места-фрагменты указанного предмета в порядке индекса места; для мусорного ключа —
    /// пустой список.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="key">Ключ предмета (может быть <see langword="null"/>).</param>
    /// <returns>Список мест-фрагментов (может быть пустым).</returns>
    public static IReadOnlyList<SecretCosmeticsLootSite> SitesOf(ulong worldSeed, string? key)
    {
        string normalized = SecretCosmeticsCatalog.NormalizeKey(key);
        if (normalized.Length == 0)
        {
            return Array.Empty<SecretCosmeticsLootSite>();
        }

        var result = new List<SecretCosmeticsLootSite>();
        foreach (SecretCosmeticsLootSite site in Layout(worldSeed))
        {
            if (site.HasItem && string.Equals(site.ItemKey, normalized, StringComparison.Ordinal))
            {
                result.Add(site);
            }
        }

        return result;
    }

    /// <summary>
    /// Первое (с минимальным индексом) место-фрагмент предмета либо <see langword="null"/> для
    /// мусорного ключа. По нему определяются тип места и сектор слуха.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="key">Ключ предмета.</param>
    /// <returns>Первое место предмета или <see langword="null"/>.</returns>
    public static SecretCosmeticsLootSite? PrimarySite(ulong worldSeed, string? key)
    {
        IReadOnlyList<SecretCosmeticsLootSite> sites = SitesOf(worldSeed, key);
        return sites.Count > 0 ? sites[0] : null;
    }

    /// <summary>Сколько фрагментов нужно собрать для предмета (по редкости).</summary>
    /// <param name="key">Ключ предмета.</param>
    /// <returns>Требуемое число фрагментов (1..4); 0 для неизвестного ключа.</returns>
    public static int RequiredFragmentsOf(string? key)
    {
        SecretCosmeticItem? item = SecretCosmeticsCatalog.Find(key);
        return item is null ? 0 : SecretCosmeticsLootTables.FragmentRequirement(item.Rarity);
    }

    /// <summary>Суммарное число фрагментов всех предметов каталога (число мест с находками в мире).</summary>
    /// <returns>Сумма требований по всем предметам каталога.</returns>
    public static int TotalFragmentSites()
    {
        int total = 0;
        foreach (SecretCosmeticItem item in SecretCosmeticsCatalog.All)
        {
            total += SecretCosmeticsLootTables.FragmentRequirement(item.Rarity);
        }

        return total;
    }

    private static bool ContainsKind(
        IReadOnlyList<SecretCosmeticsLootSiteKind> kinds,
        SecretCosmeticsLootSiteKind kind)
    {
        for (int i = 0; i < kinds.Count; i++)
        {
            if (kinds[i] == kind)
            {
                return true;
            }
        }

        return false;
    }
}
