using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Data.Save;

/// <summary>Назначение слота сохранения.</summary>
public enum SaveSlotKind
{
    /// <summary>Ручной слот: пилот пишет сам, автосохранения его никогда не перезаписывают.</summary>
    Manual,

    /// <summary>Автосохранение: пишется по событиям (стыковка, посадка, прыжок, контракт, выход) с ротацией.</summary>
    Auto,

    /// <summary>Быстрое сохранение по F5 (один файл, перезаписывается).</summary>
    Quick,

    /// <summary>Прежний единый файл <c>savegame.json</c>: читается для совместимости со старыми сборками.</summary>
    Legacy,
}

/// <summary>
/// Идентификатор слота сохранения: вид и номер (с 1). Для <see cref="SaveSlotKind.Quick"/>
/// и <see cref="SaveSlotKind.Legacy"/> номер всегда 0 — файл один.
/// </summary>
/// <param name="Kind">Вид слота.</param>
/// <param name="Index">Номер слота (1..N) либо 0 для одиночных файлов.</param>
public readonly record struct SaveSlotId(SaveSlotKind Kind, int Index)
{
    /// <summary>Слот быстрого сохранения (F5).</summary>
    public static SaveSlotId Quick => new(SaveSlotKind.Quick, 0);

    /// <summary>Прежний единый файл сохранения.</summary>
    public static SaveSlotId Legacy => new(SaveSlotKind.Legacy, 0);

    /// <summary>Создаёт ручной слот с проверкой диапазона.</summary>
    /// <param name="index">Номер слота, начиная с 1.</param>
    /// <exception cref="ArgumentOutOfRangeException">Номер вне диапазона ручных слотов.</exception>
    public static SaveSlotId Manual(int index)
    {
        if (index < 1 || index > SaveSlotLayout.ManualSlotCount)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Номер ручного слота вне диапазона.");
        }

        return new SaveSlotId(SaveSlotKind.Manual, index);
    }

    /// <summary>Создаёт слот автосохранения с проверкой диапазона.</summary>
    /// <param name="index">Номер слота, начиная с 1.</param>
    /// <exception cref="ArgumentOutOfRangeException">Номер вне диапазона автосохранений.</exception>
    public static SaveSlotId Auto(int index)
    {
        if (index < 1 || index > SaveSlotLayout.AutoSlotCount)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Номер автосейва вне диапазона.");
        }

        return new SaveSlotId(SaveSlotKind.Auto, index);
    }

    /// <summary>Корректен ли идентификатор (номер в диапазоне своего вида).</summary>
    public bool IsValid => Kind switch
    {
        SaveSlotKind.Manual => Index >= 1 && Index <= SaveSlotLayout.ManualSlotCount,
        SaveSlotKind.Auto => Index >= 1 && Index <= SaveSlotLayout.AutoSlotCount,
        SaveSlotKind.Quick or SaveSlotKind.Legacy => Index == 0,
        _ => false,
    };

    /// <summary>Имя файла слота внутри каталога сохранений.</summary>
    public string FileName => SaveSlotLayout.FileNameFor(this);

    /// <summary>Короткое имя слота для меню («СЛОТ 2», «АВТО 4», «БЫСТРЫЙ»).</summary>
    public string DisplayName => SaveSlotLayout.DisplayNameFor(this);

    /// <summary>Разрешено ли автозаписи перезаписывать слот (только авто и быстрое сохранение).</summary>
    public bool IsOverwritableByAuto => Kind is SaveSlotKind.Auto or SaveSlotKind.Quick;

    /// <inheritdoc />
    public override string ToString() => $"{Kind}:{Index}";
}

/// <summary>
/// Раскладка слотов сохранений: имена файлов, количество слотов и правила разбора имён.
/// </summary>
/// <remarks>
/// Все имена — внутри каталога <c>user://saves</c>. Прежний <c>savegame.json</c> остаётся
/// читаемым (слот <see cref="SaveSlotKind.Legacy"/>), новые автосохранения пишутся в
/// <c>savegame-auto-N.json</c>, ручные — в <c>savegame-manual-N.json</c>, быстрое — в
/// <c>savegame-quick.json</c>. Имена стабильны: по ним строится список слотов в меню.
/// </remarks>
public static class SaveSlotLayout
{
    /// <summary>Сколько ручных слотов доступно игроку.</summary>
    public const int ManualSlotCount = 3;

    /// <summary>Сколько автосохранений хранится перед ротацией (3–5 по роадмапу).</summary>
    public const int AutoSlotCount = 5;

    /// <summary>Имя прежнего единого файла сохранения (совместимость).</summary>
    public const string LegacyFileName = "savegame.json";

    /// <summary>Имя файла быстрого сохранения.</summary>
    public const string QuickFileName = "savegame-quick.json";

    private const string ManualPrefix = "savegame-manual-";
    private const string AutoPrefix = "savegame-auto-";
    private const string SlotExtension = ".json";

    /// <summary>Все слоты в порядке отображения: ручные, быстрое, автосохранения, прежний файл.</summary>
    public static IReadOnlyList<SaveSlotId> All { get; } = BuildAll();

    /// <summary>Ручные слоты 1..<see cref="ManualSlotCount"/>.</summary>
    public static IReadOnlyList<SaveSlotId> ManualSlots { get; } = BuildManual();

    /// <summary>Слоты автосохранений 1..<see cref="AutoSlotCount"/>.</summary>
    public static IReadOnlyList<SaveSlotId> AutoSlots { get; } = BuildAuto();

    /// <summary>Слоты, которые показываются в списке загрузки (без прежнего файла).</summary>
    public static IReadOnlyList<SaveSlotId> VisibleSlots { get; } = BuildVisible();

    /// <summary>Имя файла для слота.</summary>
    /// <param name="slot">Слот.</param>
    /// <exception cref="ArgumentOutOfRangeException">Слот некорректен.</exception>
    public static string FileNameFor(SaveSlotId slot)
    {
        if (!slot.IsValid)
        {
            throw new ArgumentOutOfRangeException(nameof(slot), slot, "Некорректный слот сохранения.");
        }

        return slot.Kind switch
        {
            SaveSlotKind.Manual => $"{ManualPrefix}{slot.Index}{SlotExtension}",
            SaveSlotKind.Auto => $"{AutoPrefix}{slot.Index}{SlotExtension}",
            SaveSlotKind.Quick => QuickFileName,
            _ => LegacyFileName,
        };
    }

    /// <summary>Короткое имя слота для меню.</summary>
    /// <param name="slot">Слот.</param>
    public static string DisplayNameFor(SaveSlotId slot) => slot.Kind switch
    {
        SaveSlotKind.Manual => $"СЛОТ {slot.Index}",
        SaveSlotKind.Auto => $"АВТО {slot.Index}",
        SaveSlotKind.Quick => "БЫСТРЫЙ (F5)",
        _ => "СТАРОЕ СОХРАНЕНИЕ",
    };

    /// <summary>Пытается разобрать имя файла в слот сохранения.</summary>
    /// <param name="fileName">Имя файла (без каталога).</param>
    /// <param name="slot">Найденный слот.</param>
    /// <returns><see langword="true"/>, если имя принадлежит известному слоту.</returns>
    public static bool TryParseFileName(string? fileName, out SaveSlotId slot)
    {
        slot = default;
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return false;
        }

        string name = System.IO.Path.GetFileName(fileName);
        if (string.Equals(name, LegacyFileName, StringComparison.OrdinalIgnoreCase))
        {
            slot = SaveSlotId.Legacy;
            return true;
        }

        if (string.Equals(name, QuickFileName, StringComparison.OrdinalIgnoreCase))
        {
            slot = SaveSlotId.Quick;
            return true;
        }

        if (TryParseIndexed(name, ManualPrefix, slotCount: ManualSlotCount, SaveSlotKind.Manual, out slot))
        {
            return true;
        }

        return TryParseIndexed(name, AutoPrefix, slotCount: AutoSlotCount, SaveSlotKind.Auto, out slot);
    }

    private static bool TryParseIndexed(string name, string prefix, int slotCount, SaveSlotKind kind, out SaveSlotId slot)
    {
        slot = default;
        if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || !name.EndsWith(SlotExtension, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string digits = name[prefix.Length..^SlotExtension.Length];
        if (!int.TryParse(digits, out int index) || index < 1 || index > slotCount)
        {
            return false;
        }

        slot = new SaveSlotId(kind, index);
        return true;
    }

    private static IReadOnlyList<SaveSlotId> BuildManual()
    {
        var list = new List<SaveSlotId>(ManualSlotCount);
        for (int i = 1; i <= ManualSlotCount; i++)
        {
            list.Add(new SaveSlotId(SaveSlotKind.Manual, i));
        }

        return list;
    }

    private static IReadOnlyList<SaveSlotId> BuildAuto()
    {
        var list = new List<SaveSlotId>(AutoSlotCount);
        for (int i = 1; i <= AutoSlotCount; i++)
        {
            list.Add(new SaveSlotId(SaveSlotKind.Auto, i));
        }

        return list;
    }

    private static IReadOnlyList<SaveSlotId> BuildVisible()
    {
        var list = new List<SaveSlotId>(ManualSlotCount + AutoSlotCount + 1);
        list.AddRange(BuildManual());
        list.Add(SaveSlotId.Quick);
        list.AddRange(BuildAuto());
        return list;
    }

    private static IReadOnlyList<SaveSlotId> BuildAll()
    {
        var list = new List<SaveSlotId>(ManualSlotCount + AutoSlotCount + 2);
        list.AddRange(BuildManual());
        list.Add(SaveSlotId.Quick);
        list.AddRange(BuildAuto());
        list.Add(SaveSlotId.Legacy);
        return list;
    }
}