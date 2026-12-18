using System;

namespace DarkSpace.Core.Ranks;

/// <summary>
/// Экранное состояние панели «Знаки отличия и ранги»: открытие/закрытие, снимок для отрисовки,
/// приём событий мира, надевание косметического титула и сохранение прогресса.
/// </summary>
/// <remarks>
/// <para>
/// Сессия — чистый C# между <see cref="RankService"/> и UI-панелью: без движка, без таймеров и без
/// системных часов. Она не рисует и не читает ввод, поэтому проверяется unit-тестами, а движковый хост
/// лишь вызывает <see cref="Open"/>/<see cref="Close"/> и передаёт <see cref="Model"/> в панель.
/// </para>
/// <para>
/// Прогресс живёт в <see cref="RankFileStore"/>: события помечают состояние изменённым, а повышения
/// степеней и смена титула записываются немедленно, чтобы награда пережила выход из игры сразу
/// после события.
/// </para>
/// </remarks>
public sealed class RankPanelSession
{
    private readonly RankFileStore _store;
    private RankBadgesUiModel _model;

    /// <summary>Создаёт сессию над хранилищем и сразу загружает прогресс с диска.</summary>
    /// <param name="store">Хранилище прогресса знаков.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="store"/> равен <see langword="null"/>.</exception>
    public RankPanelSession(RankFileStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        if (!store.Loaded)
        {
            store.Load();
        }

        _model = RankBadgesUiModel.From(store.Service);
    }

    /// <summary>Хранилище прогресса (для сохранения и диагностики).</summary>
    public RankFileStore Store => _store;

    /// <summary>Текущий сервис знаков отличия.</summary>
    public RankService Service => _store.Service;

    /// <summary>Панель открыта логически (видимостью управляет хост).</summary>
    public bool IsOpen { get; private set; }

    /// <summary>Снимок для отрисовки панели (обновляется при открытии и после изменений).</summary>
    public RankBadgesUiModel Model => _model;

    /// <summary>Номер версии состояния в текущем процессе (увеличивается при каждом изменении).</summary>
    public int Revision { get; private set; }

    /// <summary>Последний результат обработки события или переоценки.</summary>
    public RankEvaluationResult? LastResult { get; private set; }

    /// <summary>Последнее повышение степени из <see cref="LastResult"/> или <see langword="null"/>.</summary>
    public RankPromotion? LastPromotion
    {
        get
        {
            RankEvaluationResult? result = LastResult;
            return result is { Promotions.Count: > 0 } ? result.Promotions[result.Promotions.Count - 1] : null;
        }
    }

    /// <summary>Есть ли несохранённые изменения прогресса.</summary>
    public bool IsDirty => _store.Dirty;

    /// <summary>Открывает панель и пересобирает снимок по актуальному состоянию.</summary>
    public void Open()
    {
        Refresh();
        IsOpen = true;
    }

    /// <summary>Закрывает панель и сохраняет несохранённые изменения.</summary>
    /// <returns><see langword="true"/>, если панель была открыта.</returns>
    public bool Close()
    {
        if (!IsOpen)
        {
            return false;
        }

        IsOpen = false;
        _store.SaveNowIfDirty();
        return true;
    }

    /// <summary>Переключает панель: открывает закрытую и закрывает открытую.</summary>
    /// <returns><see langword="true"/>, если панель теперь открыта.</returns>
    public bool Toggle()
    {
        if (IsOpen)
        {
            Close();
            return false;
        }

        Open();
        return true;
    }

    /// <summary>
    /// Обрабатывает событие мира, обновляет снимок и сохраняет прогресс при повышении степени/ранга.
    /// </summary>
    /// <param name="evt">Событие рангов с видом, приращением и игровой секундой.</param>
    /// <returns>Результат оценки ядра (в песочнице изменения подавлены).</returns>
    public RankEvaluationResult ApplyEvent(RankEvent evt)
    {
        RankEvaluationResult result = _store.Service.RecordEvent(evt);
        LastResult = result;
        if (!result.SuppressedBySandbox)
        {
            _store.MarkDirty();
            if (result.Changed || result.RankUp)
            {
                _store.SaveNow();
            }

            Refresh();
        }

        Revision++;
        return result;
    }

    /// <summary>
    /// Переводит открытое достижение в событие рангов и применяет его.
    /// </summary>
    /// <param name="achievementId">Идентификатор достижения.</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    /// <returns><see langword="true"/>, если событие было применено.</returns>
    /// <remarks>
    /// Виды, которые интеграция полёта уже пишет напрямую из снимков (<see cref="RankEventMapper.IsObservedDirectly"/>),
    /// пропускаются, чтобы счётчики не удваивались.
    /// </remarks>
    public bool ApplyAchievement(string? achievementId, long gameSecond)
    {
        RankEvent? evt = RankEventMapper.Achievement(achievementId, gameSecond);
        if (evt is null || RankEventMapper.IsObservedDirectly(evt.Value.Kind))
        {
            return false;
        }

        ApplyEvent(evt.Value);
        return true;
    }

    /// <summary>
    /// Надевает открытый косметический титул; пустая строка снимает титул. Изменение сохраняется сразу.
    /// </summary>
    /// <param name="titleId">Идентификатор косметической награды-титула или пустая строка.</param>
    /// <returns><see langword="true"/>, если титул существует, открыт и теперь активен (или снят).</returns>
    public bool SetActiveTitle(string? titleId)
    {
        if (!_store.Service.SetActiveTitle(titleId))
        {
            return false;
        }

        _store.MarkDirty();
        _store.SaveNow();
        Refresh();
        Revision++;
        return true;
    }

    /// <summary>Пересобирает снимок панели по актуальному состоянию сервиса.</summary>
    public void Refresh()
    {
        _model = RankBadgesUiModel.From(_store.Service);
    }
}