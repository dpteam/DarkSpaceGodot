using System;

namespace DarkSpace.Core.Media.Reader;

/// <summary>
/// Сессия терминала инопланетных СМИ: открытие/закрытие модального состояния, привязка живого
/// <see cref="MediaState"/> и сохранение настроек игрока.
/// </summary>
/// <remarks>
/// <para>
/// Сессия — единственное место, где живёт правило «терминал открыт, значит забирает ввод».
/// UI-адаптер (станционный хаб, корабельный компьютер) переводит эти переходы в
/// <c>SetInputBlocked</c>/<c>StationModal</c>, а панель остаётся тонким рисующим слоем.
/// </para>
/// <para>
/// Привязка состояния не теряет закладки и режимы: настройки игрока переезжают в новую модель
/// при каждом <see cref="Bind"/>, а мировой сид проверяется, чтобы закладки одного мира не
/// смешивались с другим.
/// </para>
/// <para>
/// Детерминизм и границы: без Godot, без системных часов, без ГПСЧ и без записи в снимок мира.
/// Время приходит извне через <see cref="SyncClock"/>; JSON настроек — готовый и инвариантный.
/// </para>
/// </remarks>
public sealed class MediaReaderSession
{
    /// <summary>Создаёт закрытую сессию поверх состояния СМИ.</summary>
    /// <param name="state">Живое состояние СМИ (не <see langword="null"/>).</param>
    /// <param name="preferences">Настройки игрока или <see langword="null"/> для новых.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если настройки относятся к другому миру.</exception>
    public MediaReaderSession(MediaState state, MediaReaderPreferences? preferences = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        State = state;
        Model = new MediaReaderModel(state, preferences);
    }

    /// <summary>Живое состояние СМИ, к которому привязана сессия.</summary>
    public MediaState State { get; private set; }

    /// <summary>View-model панели чтения.</summary>
    public MediaReaderModel Model { get; private set; }

    /// <summary>Настройки игрока (закладки и режимы показа).</summary>
    public MediaReaderPreferences Preferences => Model.Preferences;

    /// <summary>Открыт ли терминал.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>
    /// Забирает ли терминал ввод целиком (<see langword="true"/> всегда, когда открыт):
    /// хаб обязан заблокировать прогулку и войти в модальный контекст.
    /// </summary>
    public bool IsModal => IsOpen;

    /// <summary>Терминал открыт.</summary>
    public event Action? Opened;

    /// <summary>Терминал закрыт.</summary>
    public event Action? Closed;

    /// <summary>Живое состояние СМИ перепривязано (модель пересоздана, настройки сохранены).</summary>
    public event Action<MediaState>? StateBound;

    /// <summary>Открывает терминал; повторное открытие ничего не делает.</summary>
    /// <returns><see langword="true"/>, если состояние изменилось.</returns>
    public bool Open()
    {
        if (IsOpen)
        {
            return false;
        }

        IsOpen = true;
        Opened?.Invoke();
        return true;
    }

    /// <summary>Закрывает терминал; повторное закрытие ничего не делает.</summary>
    /// <returns><see langword="true"/>, если состояние изменилось.</returns>
    public bool Close()
    {
        if (!IsOpen)
        {
            return false;
        }

        IsOpen = false;
        Closed?.Invoke();
        return true;
    }

    /// <summary>Переключает терминал.</summary>
    /// <returns><see langword="true"/>, если терминал открыт после вызова.</returns>
    public bool Toggle() => IsOpen ? !Close() : Open();

    /// <summary>
    /// Привязывает новое живое состояние СМИ (например, обновлённый стол станции), сохраняя
    /// закладки и режимы игрока. Часы сессии берутся из состояния.
    /// </summary>
    /// <param name="state">Новое состояние того же мира (не <see langword="null"/>).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если состояние относится к другому миру.</exception>
    public void Bind(MediaState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.WorldSeed != State.WorldSeed)
        {
            throw new ArgumentException("Состояние СМИ относится к другому миру.", nameof(state));
        }

        State = state;
        Model = new MediaReaderModel(state, Preferences);
        StateBound?.Invoke(state);
    }

    /// <summary>Продвигает игровые часы модели и ленты вперёд (обратный ход игнорируется).</summary>
    /// <param name="nowSecond">Текущая игровая секунда.</param>
    public void SyncClock(long nowSecond)
    {
        if (nowSecond <= State.ClockSecond)
        {
            return;
        }

        State.AdvanceTo(nowSecond);
        Model.AdvanceClock(nowSecond);
    }

    /// <summary>Сериализует текущие настройки игрока в детерминированный JSON.</summary>
    public string CapturePreferencesJson() => MediaReaderPreferences.ToJson(Preferences);

    /// <summary>
    /// Загружает настройки из JSON. Пустой или битый JSON, а также настройки другого мира дают
    /// свежие настройки и типизированный статус — терминал остаётся рабочим.
    /// </summary>
    /// <param name="json">JSON настроек (может быть <see langword="null"/>).</param>
    /// <returns>Статус загрузки.</returns>
    public MediaStateLoadStatus LoadPreferences(string? json)
    {
        MediaStateLoadStatus status = MediaReaderPreferences.TryLoad(json, out MediaReaderPreferences loaded);
        bool usable = status is MediaStateLoadStatus.Ok or MediaStateLoadStatus.Repaired;
        if (usable && loaded.WorldSeed != State.WorldSeed)
        {
            status = MediaStateLoadStatus.Corrupt;
            usable = false;
        }

        MediaReaderPreferences applied = usable ? loaded : new MediaReaderPreferences(State.WorldSeed);
        Model = new MediaReaderModel(State, applied);
        return status;
    }

    /// <summary>Читает настройки из хранилища (пустое хранилище даёт свежие настройки).</summary>
    /// <param name="store">Хранилище настроек (не <see langword="null"/>).</param>
    /// <returns>Статус загрузки.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="store"/> равен <see langword="null"/>.</exception>
    public MediaStateLoadStatus LoadPreferences(IMediaReaderPreferencesStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        return LoadPreferences(store.Read());
    }

    /// <summary>Записывает настройки в хранилище.</summary>
    /// <param name="store">Хранилище настроек (не <see langword="null"/>).</param>
    /// <returns><see langword="true"/>, если запись удалась.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="store"/> равен <see langword="null"/>.</exception>
    public bool SavePreferences(IMediaReaderPreferencesStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        return store.Write(CapturePreferencesJson());
    }
}