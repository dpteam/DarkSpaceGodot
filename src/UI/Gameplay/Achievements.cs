using System;
using System.Collections.Generic;
using DarkSpace.Core.Rewards;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Godot-граница системы достижений: путь <c>user://achievements.json</c>, ленивый стор,
/// очередь тостов об открытии и событие изменения для открытых экранов.
/// </summary>
/// <remarks>
/// Ядро (<see cref="AchievementService"/> и <see cref="AchievementFileStore"/>) не знает про
/// <c>user://</c> и Godot; путь передаётся отсюда через <see cref="ProjectSettings.GlobalizePath"/>.
/// Все вызовы выполняются в главном потоке. Повторное открытие уже открытого достижения не ставит
/// тост повторно: ядро не возвращает дубликаты, а очередь дополнительно отсекает одинаковые id.
/// </remarks>
public static class Achievements
{
    /// <summary>Путь к файлу достижений в <c>user://</c>.</summary>
    public const string DefaultPath = "user://achievements.json";

    private const int MaxQueuedToasts = 8;

    private static readonly object Sync = new();
    private static readonly Queue<AchievementDefinition> ToastQueue = new();
    private static readonly HashSet<string> QueuedToastIds = new(StringComparer.Ordinal);
    private static AchievementFileStore? _store;
    private static long _lastGameSecond;
    private static int _revision;

    /// <summary>Событие изменения состояния достижений (открытие, смена титула/рамки, сброс).</summary>
    public static event Action? Changed;

    /// <summary>
    /// Событие открытия нового достижения (для озвучки и внешних подсказок). Тост в HUD
    /// ставится независимо; обработчик не должен блокировать поток и менять состояние.
    /// </summary>
    public static event Action<AchievementDefinition>? Unlocked;

    /// <summary>Номер версии состояния в текущем процессе (увеличивается при каждом изменении).</summary>
    public static int Revision => _revision;

    /// <summary>
    /// Прогресс достижений заморожен: включён флаг «без достижений/без влияния на прогресс»
    /// (сработал секретный код с <c>DisablesAchievements</c>). Пока флаг стоит, оценки событий
    /// возвращают <see cref="RewardsEvaluationResult.Empty"/> и ничего не открывают.
    /// </summary>
    /// <remarks>
    /// Флаг — часть состояния сессии, а не файла достижений: сброс происходит при старте нового
    /// мира/перезагрузке секретных кодов, чтобы не блокировать прогресс навсегда.
    /// </remarks>
    public static bool Suppressed { get; set; }

    /// <summary>Последняя игровая секунда, переданная событиями (для UI-прогресса).</summary>
    public static long LastGameSecond => _lastGameSecond;

    /// <summary>Общий файловый стор достижений (ленивая загрузка с диска при первом обращении).</summary>
    public static AchievementFileStore Store
    {
        get
        {
            lock (Sync)
            {
                if (_store is null)
                {
                    var store = new AchievementFileStore(ResolvePath(DefaultPath));
                    store.Load();
                    _store = store;
                }

                return _store;
            }
        }
    }

    /// <summary>Текущий сервис достижений.</summary>
    public static AchievementService Service => Store.Service;

    /// <summary>Была ли выполнена загрузка с диска.</summary>
    public static bool Loaded => Store.Loaded;

    /// <summary>Есть ли несохранённые изменения.</summary>
    public static bool Dirty => Store.Dirty;

    /// <summary>Сколько раз файл успешно записывался.</summary>
    public static int SavedCount => Store.SavedCount;

    /// <summary>Гарантирует однократную загрузку файла с диска (идемпотентно).</summary>
    public static void EnsureLoaded()
    {
        _ = Store;
    }

    /// <summary>
    /// Выполняет изменение достижений в сервисе, помечает стор изменённым, сразу сохраняет при
    /// открытии новых достижений и ставит их тосты в очередь.
    /// </summary>
    /// <param name="action">Действие над сервисом, возвращающее результат оценки.</param>
    /// <returns>Результат оценки ядра.</returns>
    public static RewardsEvaluationResult Apply(Func<AchievementService, RewardsEvaluationResult> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (Suppressed)
        {
            // Чит-код пометил прогресс: события не оцениваем вовсе, чтобы не выдать награды «задним числом».
            return RewardsEvaluationResult.Empty;
        }

        AchievementFileStore store = Store;
        RewardsEvaluationResult result = action(store.Service);
        store.MarkDirty();
        if (result.NewlyUnlocked.Count > 0)
        {
            // Открытие сохраняем немедленно, чтобы награда пережила выход из игры сразу после события.
            store.SaveNow();
            EnqueueToasts(result.NewlyUnlocked);
        }

        _revision++;
        Changed?.Invoke();
        return result;
    }

    /// <summary>Запоминает игровую секунду события и обновляет дебаунс сохранения.</summary>
    /// <param name="delta">Кадровое время, с.</param>
    public static void Tick(double delta)
    {
        if (_store is { } store)
        {
            store.Tick(delta);
        }
    }

    /// <summary>Сохраняет достижения немедленно, если есть несохранённые изменения.</summary>
    public static void SaveNowIfDirty() => _store?.SaveNowIfDirty();

    /// <summary>Сохраняет достижения немедленно.</summary>
    public static bool SaveNow() => _store?.SaveNow() ?? false;

    /// <summary>Сбрасывает весь прогресс достижений и сохраняет пустое состояние.</summary>
    public static void ResetAll()
    {
        AchievementFileStore store = Store;
        store.Reset();
        store.SaveNow();
        ClearToasts();
        _lastGameSecond = 0;
        _revision++;
        Changed?.Invoke();
    }

    /// <summary>Сбрасывает кэш стора и перечитывает файл с диска (для тестов/смены сцены).</summary>
    public static void Reload()
    {
        lock (Sync)
        {
            _store = null;
        }

        ClearToasts();
        _ = Store;
        _revision++;
        Changed?.Invoke();
    }

    /// <summary>Поднимает событие изменения (например, после смены активного титула/рамки).</summary>
    public static void NotifyChanged()
    {
        MarkDirty();
        _revision++;
        Changed?.Invoke();
    }

    /// <summary>Помечает состояние изменённым без немедленного сохранения.</summary>
    public static void MarkDirty() => _store?.MarkDirty();

    /// <summary>Пытается получить следующий тост из очереди (без дублей по id).</summary>
    /// <param name="definition">Открытое достижение или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если тост получен.</returns>
    public static bool TryDequeueToast(out AchievementDefinition? definition)
    {
        lock (Sync)
        {
            if (ToastQueue.Count > 0)
            {
                definition = ToastQueue.Dequeue();
                if (definition is not null)
                {
                    QueuedToastIds.Remove(definition.Id);
                    return true;
                }
            }
        }

        definition = null;
        return false;
    }

    /// <summary>Очищает очередь тостов (при смене сцены/сбросе).</summary>
    public static void ClearToasts()
    {
        lock (Sync)
        {
            ToastQueue.Clear();
            QueuedToastIds.Clear();
        }
    }

    /// <summary>Строит доску почёта по текущему состоянию и последней игровой секунде.</summary>
    public static HonorBoard BuildBoard() => Service.BuildBoard(_lastGameSecond);

    /// <summary>Переводит модельное время в неотрицательную игровую секунду.</summary>
    /// <param name="simTime">Модельное время снимка, с.</param>
    public static long GameSecond(double simTime)
    {
        if (!double.IsFinite(simTime) || simTime <= 0.0)
        {
            return 0;
        }

        if (simTime >= long.MaxValue)
        {
            return long.MaxValue;
        }

        long second = (long)Math.Floor(simTime);
        if (second > _lastGameSecond)
        {
            _lastGameSecond = second;
        }

        return second;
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

    private static void EnqueueToasts(IReadOnlyList<AchievementDefinition> definitions)
    {
        List<AchievementDefinition>? accepted = null;
        lock (Sync)
        {
            for (int i = 0; i < definitions.Count; i++)
            {
                AchievementDefinition definition = definitions[i];
                if (ToastQueue.Count >= MaxQueuedToasts)
                {
                    break;
                }

                if (QueuedToastIds.Add(definition.Id))
                {
                    ToastQueue.Enqueue(definition);
                    (accepted ??= new List<AchievementDefinition>()).Add(definition);
                }
            }
        }

        if (accepted is null)
        {
            return;
        }

        Action<AchievementDefinition>? handler = Unlocked;
        if (handler is null)
        {
            return;
        }

        for (int i = 0; i < accepted.Count; i++)
        {
            handler(accepted[i]);
        }
    }
}
