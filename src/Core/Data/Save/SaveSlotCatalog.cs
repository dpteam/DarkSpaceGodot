using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace DarkSpace.Core.Data.Save;

/// <summary>
/// Каталог слотов сохранений: список, чтение и запись ручных слотов, быстрое сохранение
/// и ротация автосейвов.
/// </summary>
/// <remarks>
/// <para>
/// Каталог — тонкая обёртка над <see cref="SaveManager"/>: атомарная запись, бэкапы и
/// миграции остаются там. Здесь живут только правила раскладки слотов
/// (<see cref="SaveSlotLayout"/>), политика ротации (<see cref="SavePolicy"/>) и
/// сборка метаданных для меню.
/// </para>
/// <para>
/// Ручные слоты не перезаписываются автосохранениями: ротация касается только
/// <c>savegame-auto-N.json</c>. Быстрое сохранение — один файл <c>savegame-quick.json</c>.
/// Прежний <c>savegame.json</c> читается как <see cref="SaveSlotKind.Legacy"/> и никогда
/// не пишется новыми сборками.
/// </para>
/// </remarks>
public sealed class SaveSlotCatalog
{
    private readonly SaveManager _manager;

    /// <summary>Создаёт каталог поверх менеджера сохранений.</summary>
    /// <param name="manager">Менеджер сохранений (каталог, бэкапы, атомарная запись).</param>
    /// <exception cref="ArgumentNullException">Менеджер равен <see langword="null"/>.</exception>
    public SaveSlotCatalog(SaveManager manager)
    {
        ArgumentNullException.ThrowIfNull(manager);
        _manager = manager;
    }

    /// <summary>Менеджер сохранений, которому принадлежит каталог.</summary>
    public SaveManager Manager => _manager;

    /// <summary>Каталог сохранений на диске.</summary>
    public string Directory => _manager.BaseDirectory;

    /// <summary>Полный путь файла слота.</summary>
    /// <param name="slot">Слот.</param>
    public string PathFor(SaveSlotId slot) => _manager.SlotPath(slot);

    /// <summary>Есть ли в каталоге хоть одно сохранение (включая прежний файл).</summary>
    /// <param name="directory">Каталог сохранений.</param>
    /// <returns><see langword="true"/>, если найден хотя бы один файл слота.</returns>
    public static bool HasAnySave(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory) || !System.IO.Directory.Exists(directory))
        {
            return false;
        }

        foreach (SaveSlotId slot in SaveSlotLayout.All)
        {
            if (File.Exists(Path.Combine(directory, slot.FileName)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Читает метаданные одного слота. Отсутствующий файл даёт <see cref="SaveSlotMetadata.Missing"/>,
    /// повреждённый — <see cref="SaveSlotMetadata.Broken"/> (без исключения наружу).
    /// </summary>
    /// <param name="slot">Слот.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    public async Task<SaveSlotMetadata> InspectAsync(SaveSlotId slot, CancellationToken cancellationToken = default)
    {
        string path = PathFor(slot);
        if (!File.Exists(path))
        {
            return SaveSlotMetadata.Missing(slot);
        }

        try
        {
            string json = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
            SaveGame? save = SaveSerializer.FromJson(json);
            if (save is null)
            {
                return SaveSlotMetadata.Broken(slot, "Пустой файл сохранения.");
            }

            SaveGame migrated = SaveMigrations.Migrate(save);
            return SaveSlotMetadata.From(slot, migrated);
        }
        catch (Exception ex) when (ex is SaveCorruptedException or IOException or UnauthorizedAccessException or Newtonsoft.Json.JsonException)
        {
            return SaveSlotMetadata.Broken(slot, ex.Message);
        }
    }

    /// <summary>
    /// Список метаданных всех видимых слотов в порядке меню, включая пустые и повреждённые.
    /// </summary>
    /// <param name="includeLegacy">Добавить прежний файл <c>savegame.json</c> (для совместимости).</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    public async Task<IReadOnlyList<SaveSlotMetadata>> ListAsync(
        bool includeLegacy = false,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<SaveSlotId> slots = includeLegacy ? SaveSlotLayout.All : SaveSlotLayout.VisibleSlots;
        var list = new List<SaveSlotMetadata>(slots.Count);
        foreach (SaveSlotId slot in slots)
        {
            list.Add(await InspectAsync(slot, cancellationToken).ConfigureAwait(false));
        }

        return list;
    }

    /// <summary>
    /// Самый свежий загружаемый слот (по времени записи), включая прежний <c>savegame.json</c>.
    /// </summary>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Метаданные или <see langword="null"/>, если сохранений нет.</returns>
    public async Task<SaveSlotMetadata?> FindNewestAsync(CancellationToken cancellationToken = default)
    {
        SaveSlotMetadata? newest = null;
        foreach (SaveSlotMetadata meta in await ListAsync(includeLegacy: true, cancellationToken).ConfigureAwait(false))
        {
            if (!meta.CanLoad)
            {
                continue;
            }

            if (newest is null || meta.SavedAtUtc > newest.SavedAtUtc)
            {
                newest = meta;
            }
        }

        return newest;
    }

    /// <summary>
    /// Цель быстрой загрузки (F9): быстрое сохранение, а если его нет — самый свежий слот.
    /// </summary>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Слот для загрузки или <see langword="null"/>.</returns>
    public async Task<SaveSlotId?> FindQuickLoadSlotAsync(CancellationToken cancellationToken = default)
    {
        SaveSlotMetadata quick = await InspectAsync(SaveSlotId.Quick, cancellationToken).ConfigureAwait(false);
        if (quick.CanLoad)
        {
            return quick.Slot;
        }

        return (await FindNewestAsync(cancellationToken).ConfigureAwait(false))?.Slot;
    }

    /// <summary>
    /// Записывает сохранение в указанный слот (ручной, быстрое или авто).
    /// </summary>
    /// <param name="slot">Слот назначения.</param>
    /// <param name="save">Состояние игры.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    public async Task<SaveSlotMetadata> SaveAsync(
        SaveSlotId slot,
        SaveGame save,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (!slot.IsValid)
        {
            throw new ArgumentOutOfRangeException(nameof(slot), slot, "Некорректный слот сохранения.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        await _manager.SaveToSlotAsync(slot, save).WaitAsync(cancellationToken).ConfigureAwait(false);
        return SaveSlotMetadata.From(slot, save);
    }

    /// <summary>
    /// Автосохранение с ротацией: пишет в свободный или самый старый автослот.
    /// </summary>
    /// <param name="save">Состояние игры.</param>
    /// <param name="reason">Причина записи («стыковка», «выход из игры»).</param>
    /// <param name="archivePreviousWorld">
    /// <see langword="true"/> — перед первой записью новой игры архивировать прежний <c>savegame.json</c>.
    /// </param>
    /// <param name="cancellationToken">Токен отмены.</param>
    public async Task<SaveSlotMetadata> SaveAutoAsync(
        SaveGame save,
        string reason,
        bool archivePreviousWorld = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(save);

        if (archivePreviousWorld)
        {
            try
            {
                await _manager.ArchivePreviousWorldAsync().ConfigureAwait(false);
            }
            catch (IOException)
            {
                // Архив прежнего мира — удобство, а не условие сохранения текущего.
            }
        }

        IReadOnlyList<SaveSlotMetadata> all = await ListAsync(includeLegacy: false, cancellationToken).ConfigureAwait(false);
        int index = SavePolicy.PickAutoSlot(all);
        SaveSlotId slot = SaveSlotId.Auto(index);
        save.Metadata.Reason = string.IsNullOrWhiteSpace(reason) ? "автосохранение" : reason;
        return await SaveAsync(slot, save, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Быстрое сохранение в единственный файл <c>savegame-quick.json</c>.</summary>
    /// <param name="save">Состояние игры.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    public Task<SaveSlotMetadata> QuickSaveAsync(SaveGame save, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(save);
        save.Metadata.Reason = "быстрое сохранение (F5)";
        return SaveAsync(SaveSlotId.Quick, save, cancellationToken);
    }

    /// <summary>
    /// Загружает слот; при повреждении менеджер сам поднимет бэкап этого слота.
    /// </summary>
    /// <param name="slot">Слот.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    public async Task<SaveLoadResult> LoadAsync(SaveSlotId slot, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await _manager.LoadFromSlotAsync(slot).WaitAsync(cancellationToken).ConfigureAwait(false);
    }
}