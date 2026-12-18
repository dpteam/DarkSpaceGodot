using System;
using DarkSpace.Core.Diary;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Общая точка доступа к дневнику пилота для полёта, хаба, паузы и бортового компьютера:
/// один <see cref="DiaryJournal"/> на мировой сид, файл <c>user://diary.json</c> и ручное
/// сохранение по запросу хоста.
/// </summary>
/// <remarks>
/// <para>
/// Ядро (<see cref="DiaryJournal"/>) не знает о Godot и файловой системе; здесь только
/// разрешается путь <c>user://</c> через <see cref="ProjectSettings.GlobalizePath(string)"/> и
/// кэшируется журнал, чтобы панель, хаб и полёт видели одну и ту же летопись без повторной
/// загрузки файла.
/// </para>
/// <para>
/// Дневник — локальная летопись, а не сущность мира: он не входит в снимок симуляции, не двигает
/// golden-снимки и не требует чанков/сцен. Потеря файла не мешает полёту.
/// </para>
/// </remarks>
public static class DiaryRuntime
{
    /// <summary>Путь к файлу дневника по умолчанию.</summary>
    public const string DefaultPath = "user://diary.json";

    private static DiaryJournalFileStore? _store;
    private static DiaryJournal? _journal;
    private static ulong _seed;
    private static string _savePath = DefaultPath;

    /// <summary>Путь к файлу дневника (<c>user://…</c> или обычный путь).</summary>
    public static string SavePath
    {
        get => _savePath;
        set
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            if (string.Equals(_savePath, value, StringComparison.Ordinal))
            {
                return;
            }

            _savePath = value;
            _store = null;
            _journal = null;
        }
    }

    /// <summary>Загруженный журнал текущего мира (загружается при первом обращении).</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static DiaryJournal Journal(ulong worldSeed)
    {
        if (_journal is not null && _seed == worldSeed)
        {
            return _journal;
        }

        _store = new DiaryJournalFileStore(ResolvePath(_savePath));
        _store.Load(worldSeed);
        _journal = _store.Current ?? new DiaryJournal(worldSeed);
        _seed = worldSeed;
        return _journal;
    }

    /// <summary>Сохраняет загруженный журнал, если он есть.</summary>
    /// <param name="gameSecond">Текущая игровая секунда.</param>
    /// <returns><see langword="true"/>, если сохранять было нечего или запись удалась.</returns>
    public static bool Save(long gameSecond = 0L)
    {
        if (_store is null || _journal is null)
        {
            return true;
        }

        return _store.Save(_journal, gameSecond);
    }

    /// <summary>Сохраняет журнал только при наличии изменений.</summary>
    /// <param name="gameSecond">Текущая игровая секунда.</param>
    public static bool SaveIfDirty(long gameSecond = 0L)
    {
        if (_store is null || _journal is null)
        {
            return true;
        }

        return _store.SaveNowIfDirty(gameSecond);
    }

    /// <summary>Сбрасывает кэш (например, при выходе в меню); следующий доступ перечитает файл.</summary>
    public static void Reset()
    {
        _store = null;
        _journal = null;
        _seed = 0UL;
    }

    /// <summary>Переводит <c>user://</c>-путь Godot в путь файловой системы; обычный путь возвращается как есть.</summary>
    /// <param name="path">Путь Godot или обычный путь.</param>
    public static string ResolvePath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return path.StartsWith("user://", StringComparison.Ordinal) || path.StartsWith("res://", StringComparison.Ordinal)
            ? ProjectSettings.GlobalizePath(path)
            : path;
    }
}