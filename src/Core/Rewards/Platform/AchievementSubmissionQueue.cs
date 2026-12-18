using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Rewards.Platform;

/// <summary>
/// Очередь отправки достижений во внешнюю платформу с ограничением одновременных заявок.
/// </summary>
/// <remarks>
/// <para>
/// Идея перенесена из XNA-эпохи Dark Space (AchievementSystem): сначала <c>BeginAward</c>,
/// затем <c>Update</c>/<c>Poll</c> до подтверждения, после чего слот освобождается. Здесь
/// контракт отделён интерфейсом <see cref="IAchievementPlatformProvider"/> и не зависит
/// от GamerServices/Xbox.
/// </para>
/// <para>
/// Очередь детерминирована: порядок заявок — FIFO, идентификаторы берутся из
/// <see cref="AchievementPlatformCatalog"/>, системные часы и случайность не используются.
/// Исключения провайдера и колбэка изолированы: заявка помечается ошибкой, слот освобождается,
/// остальные заявки продолжают обрабатываться.
/// </para>
/// <para>
/// Класс не потокобезопасен и рассчитан на вызов из игрового потока (как и XNA-сервисы).
/// </para>
/// </remarks>
public sealed class AchievementSubmissionQueue
{
    /// <summary>Максимум одновременно отправленных и ещё не подтверждённых достижений.</summary>
    public const int MaxConcurrentAwards = 10;

    private readonly IAchievementPlatformProvider _provider;
    private readonly List<AchievementAward> _pending = new(MaxConcurrentAwards);
    private int _nextSequence = 1;

    /// <summary>
    /// Создаёт очередь поверх провайдера платформы.
    /// </summary>
    /// <param name="provider">Провайдер платформы; не может быть <see langword="null"/>.</param>
    /// <param name="catalog">Каталог отображения; <see langword="null"/> — основной каталог.</param>
    /// <param name="earned">Готовая битовая маска; <see langword="null"/> — создать новую.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="provider"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если маска принадлежит другому каталогу.</exception>
    public AchievementSubmissionQueue(
        IAchievementPlatformProvider provider,
        AchievementPlatformCatalog? catalog = null,
        EarnedAchievementBits? earned = null)
    {
        ArgumentNullException.ThrowIfNull(provider);
        _provider = provider;
        Catalog = catalog ?? earned?.Catalog ?? AchievementPlatformCatalog.Default;
        if (earned is not null && !ReferenceEquals(earned.Catalog, Catalog))
        {
            throw new ArgumentException("Маска получена для другого платформенного каталога.", nameof(earned));
        }

        Earned = earned ?? new EarnedAchievementBits(Catalog);
    }

    /// <summary>Каталог отображения достижений.</summary>
    public AchievementPlatformCatalog Catalog { get; }

    /// <summary>Локальная маска подтверждённых достижений.</summary>
    public EarnedAchievementBits Earned { get; }

    /// <summary>Колбэк завершённых достижений (XNA-подобный); может быть <see langword="null"/>.</summary>
    public EarnedAchievementsCallback? Callback { get; set; }

    /// <summary>Событие завершённых достижений; вызывается после обработки пачки в <see cref="Update"/>.</summary>
    public event EarnedAchievementsCallback? AchievementsEarned;

    /// <summary>Сколько заявок сейчас ждёт ответа платформы.</summary>
    public int PendingCount => _pending.Count;

    /// <summary>Сколько заявок принято провайдером за время жизни очереди.</summary>
    public int SubmittedCount { get; private set; }

    /// <summary>Сколько заявок подтверждено платформой.</summary>
    public int CompletedCount { get; private set; }

    /// <summary>Сколько принятых заявок завершилось ошибкой платформы.</summary>
    public int FailedCount { get; private set; }

    /// <summary>Сколько попыток отклонено очередью или провайдером.</summary>
    public int RejectedCount { get; private set; }

    /// <summary>Сколько исключений провайдера/колбэка перехвачено.</summary>
    public int ErrorCount { get; private set; }

    /// <summary>Последняя ошибка провайдера/колбэка; <see langword="null"/>, если ошибок не было.</summary>
    public string? LastError { get; private set; }

    /// <summary>Возвращает копию текущих заявок в порядке постановки.</summary>
    public AchievementAward[] GetPendingAwards() => _pending.ToArray();

    /// <summary>
    /// Пытается поставить достижение в очередь по стабильному идентификатору.
    /// </summary>
    /// <param name="achievementId">Идентификатор достижения Dark Space.</param>
    /// <param name="gameSecond">Игровая секунда разблокировки; отрицательные значения заменяются нулём.</param>
    /// <returns>Результат постановки; при <see cref="AchievementSubmitResult.Accepted"/> слот занят.</returns>
    public AchievementSubmitResult BeginAward(string? achievementId, long gameSecond = 0)
    {
        if (!Catalog.TryGetIndex(achievementId, out int index))
        {
            RejectedCount++;
            return AchievementSubmitResult.UnknownAchievement;
        }

        return BeginAward(index, gameSecond);
    }

    /// <summary>
    /// Пытается поставить достижение в очередь по индексу платформенной маски.
    /// </summary>
    /// <param name="index">Индекс в <see cref="Catalog"/>.</param>
    /// <param name="gameSecond">Игровая секунда разблокировки; отрицательные значения заменяются нулём.</param>
    /// <returns>Результат постановки; при <see cref="AchievementSubmitResult.Accepted"/> слот занят.</returns>
    public AchievementSubmitResult BeginAward(int index, long gameSecond = 0)
    {
        if ((uint)index >= (uint)Catalog.Count)
        {
            RejectedCount++;
            return AchievementSubmitResult.UnknownAchievement;
        }

        if (Earned.IsEarned(index))
        {
            RejectedCount++;
            return AchievementSubmitResult.AlreadyEarned;
        }

        if (FindPending(index) >= 0)
        {
            RejectedCount++;
            return AchievementSubmitResult.Duplicate;
        }

        if (_pending.Count >= MaxConcurrentAwards)
        {
            RejectedCount++;
            return AchievementSubmitResult.QueueFull;
        }

        var award = new AchievementAward(
            index,
            Catalog.GetId(index),
            Math.Max(0, gameSecond),
            _nextSequence);
        _nextSequence++;

        bool accepted;
        try
        {
            accepted = _provider.BeginAward(award);
        }
        catch (Exception exception)
        {
            ErrorCount++;
            RejectedCount++;
            LastError = $"BeginAward({award.Id}): {exception.Message}";
            return AchievementSubmitResult.ProviderError;
        }

        if (!accepted)
        {
            RejectedCount++;
            LastError = $"Платформа отклонила заявку {award.Id}.";
            return AchievementSubmitResult.ProviderRejected;
        }

        _pending.Add(award);
        SubmittedCount++;
        return AchievementSubmitResult.Accepted;
    }

    /// <summary>
    /// Опрашивает платформу по всем текущим заявкам и освобождает завершённые слоты.
    /// </summary>
    /// <remarks>
    /// Ошибка одного опроса не прерывает обработку остальных. Колбэк и событие вызываются
    /// не более одного раза за вызов и получают все подтверждённые за этот вызов достижения.
    /// Исключение колбэка перехватывается и не влияет на очередь.
    /// </remarks>
    /// <returns>Количество подтверждённых достижений за этот вызов.</returns>
    public int Update()
    {
        List<EarnedAchievement>? completed = null;

        for (int i = 0; i < _pending.Count;)
        {
            AchievementAward award = _pending[i];
            AchievementAwardStatus status;
            try
            {
                status = _provider.PollAward(award);
            }
            catch (Exception exception)
            {
                ErrorCount++;
                FailedCount++;
                LastError = $"PollAward({award.Id}): {exception.Message}";
                _pending.RemoveAt(i);
                continue;
            }

            switch (status)
            {
                case AchievementAwardStatus.Pending:
                    i++;
                    break;

                case AchievementAwardStatus.Completed:
                    Earned.MarkEarned(award.Index);
                    CompletedCount++;
                    _pending.RemoveAt(i);
                    completed ??= new List<EarnedAchievement>();
                    completed.Add(new EarnedAchievement(award.Index, award.Id, award.GameSecond, award.Sequence));
                    break;

                case AchievementAwardStatus.Failed:
                    FailedCount++;
                    LastError = $"Платформа не подтвердила достижение {award.Id}.";
                    _pending.RemoveAt(i);
                    break;

                default:
                    ErrorCount++;
                    FailedCount++;
                    LastError = $"Неизвестный статус платформы для {award.Id}: {status}.";
                    _pending.RemoveAt(i);
                    break;
            }
        }

        if (completed is null)
        {
            return 0;
        }

        Notify(completed);
        return completed.Count;
    }

    private int FindPending(int index)
    {
        for (int i = 0; i < _pending.Count; i++)
        {
            if (_pending[i].Index == index)
            {
                return i;
            }
        }

        return -1;
    }

    private void Notify(IReadOnlyList<EarnedAchievement> completed)
    {
        if (Callback is { } callback)
        {
            Invoke(callback, completed);
        }

        if (AchievementsEarned is { } handlers)
        {
            foreach (EarnedAchievementsCallback handler in handlers.GetInvocationList())
            {
                Invoke((EarnedAchievementsCallback)handler, completed);
            }
        }
    }

    private void Invoke(EarnedAchievementsCallback callback, IReadOnlyList<EarnedAchievement> completed)
    {
        try
        {
            callback(completed);
        }
        catch (Exception exception)
        {
            ErrorCount++;
            LastError = $"Callback: {exception.Message}";
        }
    }
}