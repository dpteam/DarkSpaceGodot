using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Diary;

/// <summary>
/// Долгоживущий дневник пилота: держит <see cref="DiaryState"/> и типизированные
/// <see cref="DiaryEventHooks"/>, помнит, были ли изменения после последней записи, и решает,
/// когда пора сохранить JSON.
/// </summary>
/// <remarks>
/// <para>
/// Это граница между чистой логикой дневника и хостами (полёт, хаб, пауза, бортовой компьютер):
/// хост передаёт игровые события и игровое время, а не работает с <see cref="DiaryState"/>
/// напрямую. Загрузка и сохранение выполняются <see cref="DiaryJournalFileStore"/>, поэтому сам
/// журнал не знает ни о <c>user://</c>, ни о файловой системе и тестируется без движка.
/// </para>
/// <para>
/// Журнал привязан к мировому сиду: сохранение другого мира не подмешивается в текущую летопись
/// (см. <see cref="LoadedOtherWorld"/>). Все решения о времени принимаются по игровым секундам,
/// без системных часов, поэтому результат воспроизводим при одинаковом сценарии.
/// </para>
/// </remarks>
public sealed class DiaryJournal
{
    /// <summary>Интервал автосохранения по игровому времени, секунды.</summary>
    public const int AutoSaveIntervalSeconds = 120;

    private DiaryState _state;
    private DiaryEventHooks _hooks;
    private bool _dirty;
    private long _lastSaveSecond;

    /// <summary>Создаёт пустой журнал для мирового сида.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="config">Настройки автозаписи (необязательно).</param>
    /// <param name="capacity">Ёмкость хранилища.</param>
    public DiaryJournal(
        ulong worldSeed,
        DiaryAutoWriterConfig? config = null,
        int capacity = DiaryStore.DefaultCapacity)
    {
        WorldSeed = worldSeed;
        _state = new DiaryState(worldSeed, config, capacity);
        _hooks = new DiaryEventHooks(_state);
    }

    /// <summary>Мировой сид, к которому привязана летопись.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Текущее состояние дневника (живой объект для панели).</summary>
    public DiaryState State => _state;

    /// <summary>Типизированные хуки автозаписи поверх текущего состояния.</summary>
    public DiaryEventHooks Hooks => _hooks;

    /// <summary>Есть ли изменения, не записанные в JSON.</summary>
    public bool Dirty => _dirty;

    /// <summary>Игровая секунда последнего успешного сохранения (0 — ещё не сохраняли).</summary>
    public long LastSaveSecond => _lastSaveSecond;

    /// <summary>Статус последней загрузки.</summary>
    public DiaryLoadStatus LoadStatus { get; private set; } = DiaryLoadStatus.Empty;

    /// <summary>
    /// Сохранение относилось к другому мировому сиду: летопись начата заново, а старый файл
    /// не смешан с текущим миром.
    /// </summary>
    public bool LoadedOtherWorld { get; private set; }

    /// <summary>Загружает журнал из JSON; пустой или битый JSON даёт пустую летопись.</summary>
    /// <param name="json">JSON schema 1 или <see langword="null"/>.</param>
    /// <returns>Статус загрузки.</returns>
    public DiaryLoadStatus Load(string? json)
    {
        DiaryLoadStatus status = DiarySaveState.TryLoad(json, out DiarySaveState data);
        LoadedOtherWorld = status is DiaryLoadStatus.Ok or DiaryLoadStatus.Repaired
            && data.WorldSeed != 0UL
            && data.WorldSeed != WorldSeed;
        if (LoadedOtherWorld)
        {
            // Летопись локальна, но сиды записей принадлежат миру: чужой мир не переиспользуем.
            Reset();
            LoadStatus = DiaryLoadStatus.Empty;
            return LoadStatus;
        }

        DiaryState.TryLoad(json, WorldSeed, out DiaryState loaded);
        _state = loaded;
        _hooks = new DiaryEventHooks(_state);
        _dirty = false;
        _lastSaveSecond = 0L;
        LoadStatus = status;
        return status;
    }

    /// <summary>Начинает пустую летопись для текущего мира, сохраняя настройки автозаписи и тон.</summary>
    public void Reset()
    {
        DiaryAutoWriterConfig config = new()
        {
            Enabled = _state.Writer.Config.Enabled,
            Verbosity = _state.Verbosity,
            MaxEntriesPerHour = _state.Writer.Config.MaxEntriesPerHour,
            DedupWindowSeconds = _state.Writer.Config.DedupWindowSeconds,
            MaxRememberedFingerprints = _state.Writer.Config.MaxRememberedFingerprints,
            CooldownOverrides = _state.Writer.Config.CooldownOverrides,
        };
        int capacity = _state.Store.Capacity;
        DiaryTone tone = _state.Tone;
        _state = new DiaryState(WorldSeed, config, capacity)
        {
            Tone = tone,
        };
        _hooks = new DiaryEventHooks(_state);
        _dirty = false;
        _lastSaveSecond = 0L;
    }

    /// <summary>Помечает летопись изменённой вручную (правка записи в панели).</summary>
    public void MarkDirty() => _dirty = true;

    /// <summary>Отмечает успешное сохранение на указанной игровой секунде.</summary>
    /// <param name="gameSecond">Игровая секунда сохранения.</param>
    public void MarkSaved(long gameSecond)
    {
        _dirty = false;
        _lastSaveSecond = Math.Max(0L, gameSecond);
    }

    /// <summary>Пора ли сохранять журнал по игровому времени.</summary>
    /// <param name="gameSecond">Текущая игровая секунда.</param>
    /// <returns><see langword="true"/>, если есть изменения и прошёл интервал автосохранения.</returns>
    public bool ShouldAutoSave(long gameSecond)
    {
        if (!_dirty)
        {
            return false;
        }

        long now = Math.Max(0L, gameSecond);
        if (now < _lastSaveSecond)
        {
            // Время откатилось (загрузка слота): сохраняем при следующей возможности.
            return true;
        }

        return now - _lastSaveSecond >= AutoSaveIntervalSeconds;
    }

    /// <summary>Сериализует журнал в детерминированный JSON schema 1.</summary>
    public string ToJson() => _state.ToJson();

    /// <summary>Записывает посещение планеты и возвращает итог конвейера автозаписи.</summary>
    /// <param name="planetKey">Стабильный ключ планеты.</param>
    /// <param name="planetName">Название планеты.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="place">Место события.</param>
    /// <param name="secret">Секретная планета/система.</param>
    /// <param name="firstVisit">Первое посещение.</param>
    public DiaryWriteResult PlanetVisited(
        string planetKey,
        string planetName,
        long gameSecond,
        DiaryPlace place,
        bool secret = false,
        bool firstVisit = true)
        => Register(_hooks.PlanetVisited(planetKey, planetName, gameSecond, place, secret, firstVisit));

    /// <summary>Записывает посещение системы/станции (визит).</summary>
    /// <param name="visitId">Стабильный ключ места.</param>
    /// <param name="placeName">Название места.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="place">Место события.</param>
    /// <param name="secret">Секретное место.</param>
    public DiaryWriteResult VisitLogged(
        string visitId,
        string placeName,
        long gameSecond,
        DiaryPlace place,
        bool secret = false)
        => Register(_hooks.VisitLogged(visitId, placeName, gameSecond, place, secret));

    /// <summary>Записывает заключение контракта.</summary>
    /// <param name="contractId">Идентификатор контракта.</param>
    /// <param name="title">Название контракта.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="place">Место (необязательно).</param>
    /// <param name="reward">Награда или 0.</param>
    /// <param name="employer">Заказчик (необязательно).</param>
    public DiaryWriteResult ContractSigned(
        string contractId,
        string title,
        long gameSecond,
        DiaryPlace? place = null,
        long reward = 0L,
        string? employer = null)
        => Register(_hooks.ContractSigned(contractId, title, gameSecond, place, reward, employer));

    /// <summary>Записывает успешное выполнение контракта.</summary>
    /// <param name="contractId">Идентификатор контракта.</param>
    /// <param name="title">Название контракта.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="place">Место (необязательно).</param>
    /// <param name="reward">Награда или 0.</param>
    /// <param name="employer">Заказчик (необязательно).</param>
    public DiaryWriteResult ContractCompleted(
        string contractId,
        string title,
        long gameSecond,
        DiaryPlace? place = null,
        long reward = 0L,
        string? employer = null)
        => Register(_hooks.ContractCompleted(contractId, title, gameSecond, place, reward, employer));

    /// <summary>Записывает провал контракта.</summary>
    /// <param name="contractId">Идентификатор контракта.</param>
    /// <param name="title">Название контракта.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="place">Место (необязательно).</param>
    /// <param name="penalty">Штраф или 0.</param>
    /// <param name="employer">Заказчик (необязательно).</param>
    public DiaryWriteResult ContractFailed(
        string contractId,
        string title,
        long gameSecond,
        DiaryPlace? place = null,
        long penalty = 0L,
        string? employer = null)
        => Register(_hooks.ContractFailed(contractId, title, gameSecond, place, penalty, employer));

    /// <summary>Записывает открытое достижение.</summary>
    /// <param name="achievementId">Идентификатор достижения.</param>
    /// <param name="title">Название достижения.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="place">Место (необязательно).</param>
    public DiaryWriteResult AchievementUnlocked(
        string achievementId,
        string title,
        long gameSecond,
        DiaryPlace? place = null)
        => Register(_hooks.AchievementUnlocked(achievementId, title, gameSecond, place));

    /// <summary>Записывает знакомство с NPC.</summary>
    /// <param name="friendId">Идентификатор NPC.</param>
    /// <param name="name">Имя NPC.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="place">Место (необязательно).</param>
    public DiaryWriteResult FriendMet(
        string friendId,
        string name,
        long gameSecond,
        DiaryPlace? place = null)
        => Register(_hooks.FriendMet(friendId, name, gameSecond, place));

    /// <summary>Передаёт готовое событие мира в конвейер автозаписи.</summary>
    /// <param name="evt">Событие мира.</param>
    public DiaryWriteResult Record(DiaryEvent evt) => Register(_hooks.Record(evt));

    private DiaryWriteResult Register(DiaryWriteResult result)
    {
        if (result.Written)
        {
            _dirty = true;
        }

        return result;
    }
}