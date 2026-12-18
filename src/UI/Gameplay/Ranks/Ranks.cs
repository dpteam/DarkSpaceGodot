using System;
using DarkSpace.Core.Ranks;
using Godot;

namespace DarkSpace.UI.Gameplay.Ranks;

/// <summary>
/// Godot-граница модуля знаков отличия: путь <c>user://ranks.json</c>, ленивая сессия панели,
/// приём событий мира и событие изменения для открытых экранов.
/// </summary>
/// <remarks>
/// <para>
/// Ядро (<see cref="RankFileStore"/>, <see cref="RankPanelSession"/>, <see cref="RankService"/>)
/// не знает про <c>user://</c> и Godot; путь передаётся отсюда через
/// <see cref="ProjectSettings.GlobalizePath"/>. Все вызовы выполняются в главном потоке.
/// </para>
/// <para>
/// Сессия создаётся один раз за процесс: мировой сид нужен только для пустого состояния, а уже
/// записанный прогресс несёт свой сид в JSON и переживает смену мира (косметика рангов от сида
/// зависит только через акцентные цвета).
/// </para>
/// </remarks>
public static class Ranks
{
    /// <summary>Путь к файлу прогресса знаков в <c>user://</c>.</summary>
    public const string DefaultPath = "user://ranks.json";

    private static readonly object Sync = new();
    private static RankFileStore? _store;
    private static RankPanelSession? _session;
    private static int _revision;

    /// <summary>Событие изменения состояния знаков (повышение степени, смена титула, загрузка).</summary>
    public static event Action? Changed;

    /// <summary>Текущая сессия панели (ленивая загрузка с диска при первом обращении).</summary>
    public static RankPanelSession Session
    {
        get
        {
            lock (Sync)
            {
                _session ??= CreateSession(0UL);
                return _session;
            }
        }
    }

    /// <summary>Текущий сервис знаков отличия.</summary>
    public static RankService Service => Session.Service;

    /// <summary>
    /// Мировой сид, использованный при создании пустого состояния (0, если сессию открыли без сида).
    /// </summary>
    public static ulong WorldSeed => _session?.Service.WorldSeed ?? 0UL;

    /// <summary>Была ли выполнена загрузка с диска.</summary>
    public static bool Loaded => _store?.Loaded ?? false;

    /// <summary>Есть ли несохранённые изменения.</summary>
    public static bool Dirty => _store?.Dirty ?? false;

    /// <summary>Сколько раз файл успешно записывался.</summary>
    public static int SavedCount => _store?.SavedCount ?? 0;

    /// <summary>Номер версии состояния в текущем процессе (увеличивается при каждом изменении).</summary>
    public static int Revision => _revision;

    /// <summary>Гарантирует однократную загрузку файла с диска (идемпотентно).</summary>
    /// <param name="worldSeed">Мировой сид для пустого состояния (0 — сид неизвестен).</param>
    public static void EnsureLoaded(ulong worldSeed) => EnsureLoadedCore(worldSeed);

    /// <summary>Применяет событие мира и поднимает <see cref="Changed"/>.</summary>
    /// <param name="evt">Событие рангов.</param>
    /// <returns>Результат оценки ядра.</returns>
    public static RankEvaluationResult ApplyEvent(RankEvent evt)
    {
        RankEvaluationResult result = Session.ApplyEvent(evt);
        NotifyChanged();
        return result;
    }

    /// <summary>
    /// Применяет достижение как событие рангов (кроме видов, которые полёт пишет напрямую).
    /// </summary>
    /// <param name="achievementId">Идентификатор достижения.</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    /// <returns><see langword="true"/>, если событие было применено.</returns>
    public static bool ApplyAchievement(string? achievementId, long gameSecond)
    {
        if (!Session.ApplyAchievement(achievementId, gameSecond))
        {
            return false;
        }

        NotifyChanged();
        return true;
    }

    /// <summary>Продвигает дебаунс записи (вызывается из <c>_Process</c> хоста панели).</summary>
    /// <param name="delta">Кадровое время, с.</param>
    public static void Tick(double delta) => _store?.Tick(delta);

    /// <summary>Сохраняет прогресс, если есть несохранённые изменения.</summary>
    public static void SaveNowIfDirty() => _store?.SaveNowIfDirty();

    /// <summary>Сохраняет прогресс немедленно.</summary>
    /// <returns><see langword="true"/>, если запись удалась или сохранять было нечего.</returns>
    public static bool SaveNow() => _store?.SaveNow() ?? true;

    /// <summary>Поднимает событие изменения после внешней правки состояния (например, смены титула).</summary>
    public static void NotifyChanged()
    {
        _revision++;
        Changed?.Invoke();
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

    /// <summary>Переводит модельное время в неотрицательную игровую секунду.</summary>
    /// <param name="simTime">Модельное время снимка, с.</param>
    public static long GameSecond(double simTime)
    {
        if (!double.IsFinite(simTime) || simTime <= 0.0)
        {
            return 0L;
        }

        return simTime >= long.MaxValue ? long.MaxValue : (long)Math.Floor(simTime);
    }

    private static void EnsureLoadedCore(ulong worldSeed)
    {
        lock (Sync)
        {
            _session ??= CreateSession(worldSeed);
        }
    }

    private static RankPanelSession CreateSession(ulong worldSeed)
    {
        var store = new RankFileStore(ResolvePath(DefaultPath), worldSeed);
        _store = store;
        return new RankPanelSession(store);
    }
}