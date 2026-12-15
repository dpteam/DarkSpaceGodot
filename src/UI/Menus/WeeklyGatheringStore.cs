using System;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Social;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Тонкая Godot-обёртка над <see cref="WeeklyBoardStore"/>: путь <c>user://weekly-gathering.json</c>,
/// дебаунс сохранения и вычисление номера текущей недели по локальной дате на границе UI.
/// </summary>
/// <remarks>
/// Ядро не знает про <c>user://</c> и системные часы: путь и дата передаются отсюда. Стор общий для
/// главного меню и «Полётного листа», поэтому доска почёта и печати переживают смену сцен.
/// </remarks>
public static class WeeklyGatheringStore
{
    /// <summary>Путь к файлу доски почёта в <c>user://</c>.</summary>
    public const string DefaultPath = "user://weekly-gathering.json";

    /// <summary>Задержка дебаунса перед сохранением после изменения, с.</summary>
    public const float SaveDebounceSeconds = 0.35f;

    private static readonly object Sync = new();
    private static WeeklyBoardStore? _store;

    /// <summary>Общий стор доски почёта (ленивая загрузка с диска при первом обращении).</summary>
    public static WeeklyBoardStore Store
    {
        get
        {
            lock (Sync)
            {
                if (_store is null)
                {
                    var store = new WeeklyBoardStore(ResolvePath(DefaultPath));
                    store.Load();
                    _store = store;
                }

                return _store;
            }
        }
    }

    /// <summary>Текущее состояние доски почёта.</summary>
    public static WeeklyBoardState Board => Store.State;

    /// <summary>
    /// Возвращает номер текущей локальной недели по локальной дате (реальные часы только на границе UI).
    /// </summary>
    /// <returns>Абсолютный номер недели для <see cref="WeeklyGatheringGenerator.Generate"/>.</returns>
    public static int CurrentWeekNumber() => CurrentWeekNumber(DateOnly.FromDateTime(DateTime.Now));

    /// <summary>Возвращает абсолютный номер недели для переданной даты (для тестов и инъекции).</summary>
    /// <param name="localDate">Дата, определённая на границе приложения.</param>
    /// <returns>Абсолютный номер недели.</returns>
    public static int CurrentWeekNumber(DateOnly localDate)
        => WeeklyGatheringCalendar.FromDate(localDate).WeekNumber;

    /// <summary>
    /// Записывает итог закрытой смены в локальную доску почёта (активная смена и дубли отсекаются ядром).
    /// </summary>
    /// <param name="snapshot">Снимок мира из «Полётного листа».</param>
    /// <param name="weekNumber">Абсолютный номер недели сходки.</param>
    /// <returns><see langword="true"/>, если запись добавлена.</returns>
    public static bool RecordRun(SimulationSnapshot? snapshot, int weekNumber)
    {
        WeeklyRunRecord? record = WeeklyRunRecordFactory.CreateFromSnapshot(snapshot, weekNumber);
        return record is not null && Store.RecordRun(record);
    }

    /// <summary>Продвигает дебаунс сохранения; вызывается из <c>_Process</c> UI-панелей.</summary>
    /// <param name="delta">Кадровое время, с.</param>
    public static void Tick(double delta) => Store.Tick(delta, SaveDebounceSeconds);

    /// <summary>Сохраняет доску немедленно, если есть несохранённые изменения.</summary>
    public static void SaveNowIfDirty() => Store.SaveNowIfDirty();

    /// <summary>Переводит <c>user://</c>-путь Godot в путь файловой системы; обычный путь возвращается как есть.</summary>
    /// <param name="path">Путь Godot или обычный путь.</param>
    /// <returns>Путь файловой системы.</returns>
    public static string ResolvePath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return path.StartsWith("user://", StringComparison.Ordinal) || path.StartsWith("res://", StringComparison.Ordinal)
            ? ProjectSettings.GlobalizePath(path)
            : path;
    }
}
