using System;
using DarkSpace.Core.PlayerEditor;

namespace DarkSpace.Core.Secrets.CosmeticsLoot;

/// <summary>
/// Тексты слухов, сканера и HUD-тостов для секретных находок: без точных координат, индексов тела и
/// названий ненайденных предметов.
/// </summary>
/// <remarks>
/// Все строки детерминированы (зависят только от мирового сида, места и предмета) и не используют
/// время, культуру или случайность. Сектор строится из индекса системы и зоны, тело не раскрывается.
/// </remarks>
public static class SecretCosmeticsLootHints
{
    /// <summary>Строка для неизвестного ключа или отсутствующего слуха.</summary>
    public const string NoRumor = "слухов нет";

    private static readonly string[] SectorLetters =
    {
        "А", "Б", "В", "Г", "Д", "Е", "Ж", "З", "И", "К", "Л", "М",
    };

    /// <summary>
    /// Сектор и зона без номера тела: например «СЕКТОР 07-Ж (средние орбиты)».
    /// </summary>
    /// <param name="systemIndex">Индекс системы (зажимается в допустимый диапазон).</param>
    /// <returns>Строка сектора.</returns>
    public static string SectorLabel(int systemIndex)
    {
        int clamped = Math.Clamp(systemIndex, 0, SecretCosmeticsLootCatalog.SystemSpan - 1);
        char letter = SectorLetters[clamped % SectorLetters.Length][0];
        return $"СЕКТОР {clamped + 1:00}-{letter} ({ZoneTitle(clamped)})";
    }

    /// <summary>
    /// Подсказка по конкретному месту: сектор, тип места и редкость, без индекса тела и координат.
    /// </summary>
    /// <param name="site">Место находки.</param>
    /// <returns>Строка вида «СЕКТОР 07-Ж (средние орбиты) · руины · редкий».</returns>
    public static string SiteHint(SecretCosmeticsLootSite site)
        => SectorLabel(site.SystemIndex)
            + " · " + SecretCosmeticsLootTables.KindTitle(site.Kind)
            + " · " + SecretCosmeticsLootTables.RarityTitle(site.Rarity);

    /// <summary>
    /// Подсказка по глобальному индексу места; для индекса вне границ возвращается
    /// <see cref="NoRumor"/>.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="siteIndex">Глобальный индекс места.</param>
    /// <returns>Строка подсказки или <see cref="NoRumor"/>.</returns>
    public static string SiteHint(ulong worldSeed, int siteIndex)
    {
        SecretCosmeticsLootSite? site = SecretCosmeticsLootCatalog.SiteByIndex(worldSeed, siteIndex);
        return site.HasValue ? SiteHint(site.Value) : NoRumor;
    }

    /// <summary>
    /// Слух о предмете: его атмосферный текст и место первого фрагмента без точных координат.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="key">Ключ предмета (может быть <see langword="null"/>).</param>
    /// <returns>Строка вида «СЛУХ: … СЕКТОР 07-Ж (средние орбиты) · руины · редкий».</returns>
    public static string RumorFor(ulong worldSeed, string? key)
    {
        SecretCosmeticItem? item = SecretCosmeticsCatalog.Find(key);
        if (item is null)
        {
            return NoRumor;
        }

        SecretCosmeticsLootSite? site = SecretCosmeticsLootCatalog.PrimarySite(worldSeed, item.Key);
        if (!site.HasValue)
        {
            return NoRumor;
        }

        return "СЛУХ: " + item.Rumor + " " + SiteHint(site.Value);
    }

    /// <summary>
    /// Строка сканера для ячейки: тип места и признаки находки, но без названия предмета.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="bodyIndex">Индекс тела.</param>
    /// <returns>Короткая строка для HUD; для границ — «СКАН: вне зоны».</returns>
    public static string ScanLine(ulong worldSeed, int systemIndex, int bodyIndex)
    {
        SecretCosmeticsLootSite? site = SecretCosmeticsLootCatalog.SiteAt(worldSeed, systemIndex, bodyIndex);
        if (!site.HasValue)
        {
            return "СКАН: вне зоны";
        }

        SecretCosmeticsLootSite value = site.Value;
        string place = SecretCosmeticsLootTables.KindTitle(value.Kind);
        return value.HasItem
            ? "СКАН: следы находки · " + place + " · " + SecretCosmeticsLootTables.RarityTitle(value.Rarity)
            : "СКАН: пусто · " + place;
    }

    /// <summary>Строка прогресса фрагментов: «ОСКОЛОК 2 / 3».</summary>
    /// <param name="number">Собрано фрагментов (1-based номер текущего).</param>
    /// <param name="required">Всего требуется.</param>
    /// <returns>Строка для тоста и панели.</returns>
    public static string FragmentLine(int number, int required)
    {
        int total = Math.Max(0, required);
        int current = Math.Clamp(number, 0, total);
        return $"ОСКОЛОК {current} / {total}";
    }

    /// <summary>
    /// Текст HUD-тоста по событию лута. Для пустых и ошибочных событий возвращается пустая строка,
    /// чтобы оверлей не мигал на каждое сканирование.
    /// </summary>
    /// <param name="lootEvent">Событие лута.</param>
    /// <returns>Короткая строка для тоста.</returns>
    public static string ToastText(SecretCosmeticsLootEvent lootEvent)
    {
        string place = SecretCosmeticsLootTables.KindTitle(lootEvent.Site.Kind);
        switch (lootEvent.Kind)
        {
            case SecretCosmeticsLootDiscoveryKind.Fragment:
                return FragmentLine(lootEvent.FragmentNumber, lootEvent.FragmentRequired) + " · " + place;
            case SecretCosmeticsLootDiscoveryKind.Acquired:
                return lootEvent.Item is null
                    ? "НАХОДКА СОБРАНА"
                    : "НАХОДКА: " + lootEvent.Item.Title + " · надень в редакторе пилота";
            case SecretCosmeticsLootDiscoveryKind.Duplicate:
                return lootEvent.Item is null
                    ? "ПОВТОР НАХОДКИ: +" + lootEvent.ShardsAdded + " осколков"
                    : "ПОВТОР НАХОДКИ: " + lootEvent.Item.Title + " · +" + lootEvent.ShardsAdded + " осколков";
            case SecretCosmeticsLootDiscoveryKind.AlreadyLooted:
                return "ЗДЕСЬ УЖЕ ВСЁ ВЗЯЛИ · " + place;
            default:
                return string.Empty;
        }
    }

    /// <summary>
    /// Строка прогресса коллекции и исследования: «НАХОДКИ 3 / 12 · ОСКОЛКИ 5 / 30 ·
    /// ОБСЛЕДОВАНО 17 / 144».
    /// </summary>
    /// <param name="progress">Снимок прогресса.</param>
    /// <returns>Строка для панели и HUD.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="progress"/> равен <see langword="null"/>.</exception>
    public static string ProgressLine(SecretCosmeticsLootProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        return "НАХОДКИ " + progress.ItemsFound + " / " + progress.ItemsTotal
            + " · ОСКОЛКИ " + progress.FragmentsCollected + " / " + progress.FragmentsTotal
            + " · ОБСЛЕДОВАНО " + progress.SitesExplored + " / " + progress.SitesTotal;
    }

    /// <summary>
    /// Краткая карточка места для панели: тип, редкость и номер фрагмента.
    /// </summary>
    /// <param name="site">Место находки.</param>
    /// <returns>Строка вида «руины · редкий · фрагмент 2 / 3».</returns>
    public static string SiteCard(SecretCosmeticsLootSite site)
    {
        string card = SecretCosmeticsLootTables.KindTitle(site.Kind)
            + " · " + SecretCosmeticsLootTables.RarityTitle(site.Rarity);
        return site.IsFragment
            ? card + " · фрагмент " + site.FragmentNumber + " / " + site.FragmentCount
            : card;
    }

    private static string ZoneTitle(int systemIndex)
    {
        float ratio = SecretCosmeticsLootCatalog.SystemSpan <= 1
            ? 0f
            : systemIndex / (float)(SecretCosmeticsLootCatalog.SystemSpan - 1);
        if (ratio < 0.34f)
        {
            return "ядро";
        }

        return ratio < 0.67f ? "средние орбиты" : "окраина";
    }
}