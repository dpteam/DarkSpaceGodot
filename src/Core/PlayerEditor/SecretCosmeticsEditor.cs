using System;
using System.Collections.Generic;

namespace DarkSpace.Core.PlayerEditor;

/// <summary>
/// Строки раздела «НАХОДКИ» редактора пилота: слоты секретных предметов, прогресс коллекции и
/// подсказки-слухи без прямых спойлеров.
/// </summary>
/// <remarks>
/// Класс чистый и без зависимостей от движка: панель редактора запрашивает значения и применяет изменения через
/// <c>PlayerProfileStore</c>. Надеть можно только найденные предметы; заблокированные видны как
/// подсказки-слухи, чтобы коллекция оставалась загадкой, но не превращалась в невидимую стену.
/// </remarks>
public static class SecretCosmeticsEditor
{
    /// <summary>Параметр относится к разделу находок (любой слот или строка коллекции).</summary>
    /// <param name="parameter">Параметр редактора.</param>
    /// <returns><see langword="true"/>, если строка описывает секретные предметы.</returns>
    public static bool IsSecretParameter(PilotEditorParameter parameter)
        => parameter is PilotEditorParameter.SecretHelmet
            or PilotEditorParameter.SecretGlasses
            or PilotEditorParameter.SecretPatch
            or PilotEditorParameter.SecretPalette
            or PilotEditorParameter.SecretCollection;

    /// <summary>Сопоставляет параметр-строку со слотом секретного предмета.</summary>
    /// <param name="parameter">Параметр редактора.</param>
    /// <param name="slot">Слот при успехе.</param>
    /// <returns><see langword="true"/>, если строка — слот находки (не «Коллекция»).</returns>
    public static bool TryGetSlot(PilotEditorParameter parameter, out SecretCosmeticSlot slot)
    {
        switch (parameter)
        {
            case PilotEditorParameter.SecretHelmet:
                slot = SecretCosmeticSlot.Helmet;
                return true;
            case PilotEditorParameter.SecretGlasses:
                slot = SecretCosmeticSlot.Glasses;
                return true;
            case PilotEditorParameter.SecretPatch:
                slot = SecretCosmeticSlot.Patch;
                return true;
            case PilotEditorParameter.SecretPalette:
                slot = SecretCosmeticSlot.Palette;
                return true;
            default:
                slot = SecretCosmeticSlot.Helmet;
                return false;
        }
    }

    /// <summary>Значение строки: надетый предмет, «—» или прогресс коллекции.</summary>
    /// <param name="secrets">Состояние находок.</param>
    /// <param name="parameter">Параметр редактора.</param>
    /// <returns>Короткая строка для правой части строки списка.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="secrets"/> равен <see langword="null"/>.</exception>
    public static string ValueText(SecretCosmeticsState secrets, PilotEditorParameter parameter)
    {
        ArgumentNullException.ThrowIfNull(secrets);
        if (TryGetSlot(parameter, out SecretCosmeticSlot slot))
        {
            string worn = secrets.WornFor(slot);
            if (worn.Length == 0)
            {
                // Показываем «сколько уже найдено», чтобы пустой слот не выглядел сломанным.
                int found = secrets.OwnedItemsFor(slot).Count;
                return found == 0 ? SecretCosmeticsCatalog.EmptyTitle : $"— ({found})";
            }

            return SecretCosmeticsCatalog.TitleOf(worn);
        }

        return $"{secrets.FoundCount} / {secrets.TotalCount}";
    }

    /// <summary>Заголовок прогресса коллекции для правой панели.</summary>
    /// <param name="secrets">Состояние находок.</param>
    /// <returns>Строка вида «НАХОДКИ 3 / 12 · ОСКОЛКИ 5».</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="secrets"/> равен <see langword="null"/>.</exception>
    public static string ProgressLine(SecretCosmeticsState secrets)
    {
        ArgumentNullException.ThrowIfNull(secrets);
        return $"НАХОДКИ {secrets.FoundCount} / {secrets.TotalCount} · ОСКОЛКИ {secrets.Shards}";
    }

    /// <summary>Строка состояния выбранного слота: сколько найдено из скольких.</summary>
    /// <param name="secrets">Состояние находок.</param>
    /// <param name="parameter">Параметр редактора.</param>
    /// <returns>Строка вида «ШЛЕМ 1 / 3» или «КОЛЛЕКЦИЯ 3 / 12».</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="secrets"/> равен <see langword="null"/>.</exception>
    public static string SlotLine(SecretCosmeticsState secrets, PilotEditorParameter parameter)
    {
        ArgumentNullException.ThrowIfNull(secrets);
        if (!TryGetSlot(parameter, out SecretCosmeticSlot slot))
        {
            return $"КОЛЛЕКЦИЯ {secrets.FoundCount} / {secrets.TotalCount}";
        }

        int total = SecretCosmeticsCatalog.ItemsFor(slot).Count;
        int found = secrets.OwnedItemsFor(slot).Count;
        return $"{SecretCosmeticsCatalog.SlotTitle(slot).ToUpperInvariant()} {found} / {total}";
    }

    /// <summary>
    /// Подсказка-слух для выбранного слота: где искать следующий ненайденный предмет, без точных
    /// координат. Если слот собран, возвращается <see langword="null"/>.
    /// </summary>
    /// <param name="secrets">Состояние находок.</param>
    /// <param name="worldSeed">Мировой сид (влияет на сектор в подсказке).</param>
    /// <param name="parameter">Параметр редактора.</param>
    /// <returns>Строка-слух либо <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="secrets"/> равен <see langword="null"/>.</exception>
    public static string? HintLine(SecretCosmeticsState secrets, ulong worldSeed, PilotEditorParameter parameter)
    {
        ArgumentNullException.ThrowIfNull(secrets);
        SecretCosmeticItem? target = TryGetSlot(parameter, out SecretCosmeticSlot slot)
            ? FirstMissing(secrets, slot)
            : FirstMissing(secrets, null);
        if (target is null)
        {
            return null;
        }

        return "СЛУХ: " + target.Rumor + " " + SecretCosmeticsCatalog.SectorHint(worldSeed, target.Key);
    }

    /// <summary>Краткая карточка предмета: редкость, источник и слух (для панели и тестов).</summary>
    /// <param name="key">Ключ предмета.</param>
    /// <returns>Строка вида «редкий · руины»; для мусора — пустая строка.</returns>
    public static string CardLine(string? key)
    {
        SecretCosmeticItem? item = SecretCosmeticsCatalog.Find(key);
        return item is null
            ? string.Empty
            : SecretCosmeticsCatalog.RarityTitle(item.Rarity) + " · " + SecretCosmeticsCatalog.SourceTitle(item.Source);
    }

    /// <summary>Список найденных названий слота для строки «открытые предметы».</summary>
    /// <param name="secrets">Состояние находок.</param>
    /// <param name="slot">Слот секретного предмета.</param>
    /// <returns>Названия через запятую либо пустая строка.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="secrets"/> равен <see langword="null"/>.</exception>
    public static string FoundTitles(SecretCosmeticsState secrets, SecretCosmeticSlot slot)
    {
        ArgumentNullException.ThrowIfNull(secrets);
        IReadOnlyList<SecretCosmeticItem> owned = secrets.OwnedItemsFor(slot);
        if (owned.Count == 0)
        {
            return string.Empty;
        }

        var parts = new List<string>(owned.Count);
        foreach (SecretCosmeticItem item in owned)
        {
            parts.Add(item.Title);
        }

        return string.Join(", ", parts);
    }

    private static SecretCosmeticItem? FirstMissing(SecretCosmeticsState secrets, SecretCosmeticSlot? slot)
    {
        foreach (SecretCosmeticItem item in SecretCosmeticsCatalog.All)
        {
            if (slot.HasValue && item.Slot != slot.Value)
            {
                continue;
            }

            if (!secrets.IsOwned(item.Key))
            {
                return item;
            }
        }

        return null;
    }
}