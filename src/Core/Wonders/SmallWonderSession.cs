using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Wonders;

/// <summary>
/// Сессия маленьких чудес: текущая площадка, журнал и детерминированные триггеры
/// (близость, сканирование, наблюдение).
/// </summary>
/// <remarks>
/// <para>
/// Сессия — чистый C#-контракт для бесшовного мира: она не создаёт сцен, не грузит уровни,
/// не телепортирует игрока и не трогает состояние симуляции. Хост (полёт, хаб, поверхность)
/// передаёт позицию в единицах площадки и игровое время, а сессия решает, сработало ли чудо,
/// записала ли она журнал и выдала ли коллекционную награду.
/// </para>
/// <para>
/// Пока <see cref="Suppressed"/> включён (бой, посадка, диалог, открытая панель, «Тихий HUD»),
/// новые срабатывания не происходят и состояние не меняется. Кулдаун и одноразовость хранит
/// <see cref="SmallWonderJournal"/>, поэтому они переживают перезагрузку и смену площадки.
/// </para>
/// </remarks>
public sealed class SmallWonderSession
{
    private readonly Dictionary<ulong, double> _insideSince = new();
    private bool _hasWorld;

    /// <summary>Журнал открытий и наград.</summary>
    public SmallWonderJournal Journal { get; private set; } = new();

    /// <summary>Текущая площадка или <see langword="null"/>.</summary>
    public SmallWonderSite? Site { get; private set; }

    /// <summary>Задан ли мировой сид.</summary>
    public bool HasWorld => _hasWorld;

    /// <summary>Загружена ли площадка.</summary>
    public bool HasSite => Site is not null;

    /// <summary>Подавлены ли новые срабатывания (бой, посадка, диалог, панель).</summary>
    public bool Suppressed { get; set; }

    /// <summary>Полностью сбрасывает сессию и журнал.</summary>
    public void Reset()
    {
        Journal = new SmallWonderJournal();
        Site = null;
        _hasWorld = false;
        _insideSince.Clear();
        Suppressed = false;
    }

    /// <summary>Сбрасывает сессию и задаёт новый мировой сид.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public void Reset(ulong worldSeed)
    {
        Reset();
        Journal = new SmallWonderJournal(worldSeed);
        _hasWorld = true;
    }

    /// <summary>
    /// Загружает площадку чудес. При смене мирового сида журнал сбрасывается; израсходованные
    /// одноразовые чудеса исключаются из новой выборки.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="realm">Пространство площадки.</param>
    /// <param name="siteIndex">Индекс площадки.</param>
    /// <param name="config">Настройки генерации; <see langword="null"/> — значения по умолчанию.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если адрес площадки или конфигурация некорректны.</exception>
    public void LoadSite(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        SmallWonderRealm realm,
        int siteIndex,
        SmallWonderGenerationConfig? config = null)
    {
        if (!_hasWorld || Journal.WorldSeed != worldSeed)
        {
            Reset(worldSeed);
        }

        // Сначала генерируем: исключение не должно оставить сессию в полусостоянии.
        SmallWonderSite generated = SmallWonderGenerator.GenerateSite(
            worldSeed,
            galaxyIndex,
            systemIndex,
            realm,
            siteIndex,
            Journal.ConsumedIds,
            config);
        Site = generated;
        _insideSince.Clear();
    }

    /// <summary>Сериализует журнал сессии в JSON.</summary>
    public string ExportJson() => Journal.ToJson();

    /// <summary>Восстанавливает журнал из JSON и проверяет, что он принадлежит тому же миру.</summary>
    /// <param name="worldSeed">Ожидаемый мировой сид.</param>
    /// <param name="journalJson">JSON журнала.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="journalJson"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON повреждён или относится к другому миру.</exception>
    public void LoadJournalFromJson(ulong worldSeed, string journalJson)
    {
        SmallWonderJournal journal = SmallWonderJournal.FromJson(journalJson);
        if (journal.WorldSeed != worldSeed)
        {
            throw new InvalidDataException("Журнал маленьких чудес относится к другому мировому сиду.");
        }

        Journal = journal;
        _hasWorld = true;
        Site = null;
        _insideSince.Clear();
    }

    /// <summary>
    /// Обновляет близость к точкам интереса. Срабатывает не больше одного чуда за вызов;
    /// для чудес с выдержкой время в радиусе накапливается детерминированно.
    /// </summary>
    /// <param name="position">Позиция игрока в единицах площадки (а.е. или метры).</param>
    /// <param name="simTime">Игровое время, секунды.</param>
    /// <returns>Результат срабатывания или <see langword="null"/>, если тихо.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если позиция или время некорректны.</exception>
    public SmallWonderTriggerResult? UpdateProximity(Vector3D position, double simTime)
    {
        RequirePosition(position);
        RequireTime(simTime);
        SmallWonderSite? site = Site;
        if (site is null || Suppressed)
        {
            return null;
        }

        SmallWonderInstance? nearest = null;
        double nearestDistance = double.PositiveInfinity;
        var inRange = new HashSet<ulong>();
        for (int i = 0; i < site.Wonders.Count; i++)
        {
            SmallWonderInstance instance = site.Wonders[i];
            if (instance.Definition.Trigger != SmallWonderTriggerKind.Proximity)
            {
                continue;
            }

            double distance = instance.DistanceTo(position);
            if (distance > instance.TriggerRadius)
            {
                continue;
            }

            inRange.Add(instance.Id);
            double dwell = instance.DwellSeconds;
            if (dwell > 0.0)
            {
                if (!_insideSince.TryGetValue(instance.Id, out double since))
                {
                    _insideSince[instance.Id] = simTime;
                    continue;
                }

                if (simTime - since < dwell)
                {
                    continue;
                }
            }

            if (distance < nearestDistance
                || (distance == nearestDistance && nearest is not null && instance.Id < nearest.Id))
            {
                nearest = instance;
                nearestDistance = distance;
            }
        }

        RemoveStaleDwell(inRange);
        if (nearest is null)
        {
            return null;
        }

        SmallWonderTriggerResult result = Journal.TryTrigger(nearest.Definition, simTime).WithInstance(nearest);
        if (result.IsSuccess)
        {
            _insideSince.Remove(nearest.Id);
        }

        return result;
    }

    /// <summary>
    /// Сканирует ближайшую точку интереса типа <see cref="SmallWonderTriggerKind.Scan"/> в радиусе.
    /// </summary>
    /// <param name="position">Позиция игрока в единицах площадки.</param>
    /// <param name="simTime">Игровое время, секунды.</param>
    /// <returns>Результат; при отсутствии цели — <see cref="SmallWonderTriggerOutcome.NotFound"/> или <see cref="SmallWonderTriggerOutcome.OutOfRange"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если позиция или время некорректны.</exception>
    public SmallWonderTriggerResult TryScanNearest(Vector3D position, double simTime)
    {
        RequirePosition(position);
        RequireTime(simTime);
        long second = SmallWonderTime.GameSecond(simTime);
        SmallWonderSite? site = Site;
        if (site is null)
        {
            return SmallWonderTriggerResult.Reject(SmallWonderTriggerOutcome.NoSite, null, second);
        }

        if (Suppressed)
        {
            return SmallWonderTriggerResult.Reject(SmallWonderTriggerOutcome.Suppressed, null, second);
        }

        SmallWonderInstance? nearest = null;
        double nearestDistance = double.PositiveInfinity;
        for (int i = 0; i < site.Wonders.Count; i++)
        {
            SmallWonderInstance instance = site.Wonders[i];
            if (instance.Definition.Trigger != SmallWonderTriggerKind.Scan)
            {
                continue;
            }

            double distance = instance.DistanceTo(position);
            if (distance < nearestDistance
                || (distance == nearestDistance && nearest is not null && instance.Id < nearest.Id))
            {
                nearest = instance;
                nearestDistance = distance;
            }
        }

        if (nearest is null)
        {
            return SmallWonderTriggerResult.Reject(SmallWonderTriggerOutcome.NotFound, null, second);
        }

        if (nearestDistance > nearest.TriggerRadius)
        {
            return SmallWonderTriggerResult
                .Reject(SmallWonderTriggerOutcome.OutOfRange, nearest.Definition, second)
                .WithInstance(nearest);
        }

        return Journal.TryTrigger(nearest.Definition, simTime).WithInstance(nearest);
    }

    /// <summary>
    /// Сообщает о событии-наблюдении (окно, пыль на визоре, реплика автопилота).
    /// </summary>
    /// <param name="wonderId">Идентификатор чуда из каталога.</param>
    /// <param name="simTime">Игровое время, секунды.</param>
    /// <returns>Результат; при отсутствии чуда на площадке — <see cref="SmallWonderTriggerOutcome.NotFound"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="wonderId"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если время некорректно.</exception>
    public SmallWonderTriggerResult ObserveEvent(string wonderId, double simTime)
    {
        ArgumentNullException.ThrowIfNull(wonderId);
        RequireTime(simTime);
        long second = SmallWonderTime.GameSecond(simTime);
        SmallWonderSite? site = Site;
        if (site is null)
        {
            return SmallWonderTriggerResult.Reject(SmallWonderTriggerOutcome.NoSite, null, second);
        }

        SmallWonderInstance? instance = site.Find(wonderId);
        if (instance is null)
        {
            return SmallWonderTriggerResult.Reject(SmallWonderTriggerOutcome.NotFound, null, second);
        }

        if (Suppressed)
        {
            return SmallWonderTriggerResult
                .Reject(SmallWonderTriggerOutcome.Suppressed, instance.Definition, second)
                .WithInstance(instance);
        }

        if (instance.Definition.Trigger != SmallWonderTriggerKind.Observation)
        {
            return SmallWonderTriggerResult
                .Reject(SmallWonderTriggerOutcome.WrongTrigger, instance.Definition, second)
                .WithInstance(instance);
        }

        return Journal.TryTrigger(instance.Definition, simTime).WithInstance(instance);
    }

    private void RemoveStaleDwell(HashSet<ulong> inRange)
    {
        if (_insideSince.Count == 0)
        {
            return;
        }

        var stale = new List<ulong>();
        foreach (ulong id in _insideSince.Keys)
        {
            if (!inRange.Contains(id))
            {
                stale.Add(id);
            }
        }

        for (int i = 0; i < stale.Count; i++)
        {
            _insideSince.Remove(stale[i]);
        }
    }

    private static void RequireTime(double simTime)
    {
        _ = SmallWonderTime.GameSecond(simTime);
    }

    private static void RequirePosition(Vector3D position)
    {
        if (!double.IsFinite(position.X) || !double.IsFinite(position.Y) || !double.IsFinite(position.Z))
        {
            throw new ArgumentOutOfRangeException(nameof(position), position, "Позиция игрока должна быть конечной.");
        }
    }
}
