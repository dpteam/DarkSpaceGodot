using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Secrets;

/// <summary>
/// Изменяемое состояние прогресса по одной секретной системе: слухи, координаты, визиты,
/// израсходованные события, изменённые тела и разблокированные достижения.
/// </summary>
/// <remarks>
/// <para>
/// Состояние хранится отдельно от определений каталога и не входит в <c>SimulationSnapshot</c>:
/// это слой приключения, который можно потерять без последствий для физики и экономики.
/// </para>
/// <para>
/// Все коллекции сохраняют порядок добавления: JSON-сейв и тесты воспроизводимы, а сравнение
/// идёт по <see cref="StringComparer.Ordinal"/>.
/// </para>
/// </remarks>
public sealed class SecretAccessState
{
    /// <summary>Максимальное число слухов.</summary>
    public const int MaxRumors = SecretAccessRule.MaxRequiredRumors;

    /// <summary>Максимальное число израсходованных событий.</summary>
    public const int MaxConsumedEvents = 32;

    /// <summary>Максимальное число изменённых тел.</summary>
    public const int MaxAlteredBodies = 16;

    /// <summary>Максимальное число разблокированных достижений.</summary>
    public const int MaxAchievements = 16;

    /// <summary>Максимальное число визитов.</summary>
    public const int MaxVisits = 1_000_000;

    private readonly List<string> _consumedEventIds = new();
    private readonly List<int> _alteredBodyIndices = new();
    private readonly List<int> _destroyedBodyIndices = new();
    private readonly List<string> _achievementIds = new();

    /// <summary>Создаёт пустое состояние прогресса.</summary>
    /// <param name="secretId">Идентификатор секретной системы.</param>
    /// <exception cref="ArgumentException">Если идентификатор пуст или длиннее 64 символов.</exception>
    public SecretAccessState(string secretId)
    {
        if (string.IsNullOrWhiteSpace(secretId) || secretId.Length > 64)
        {
            throw new ArgumentException(
                "Идентификатор секрета не может быть пустым или длиннее 64 символов.",
                nameof(secretId));
        }

        SecretId = secretId.Trim();
    }

    /// <summary>Идентификатор секретной системы.</summary>
    public string SecretId { get; }

    /// <summary>Сколько слухов услышано, 0..9.</summary>
    public int RumorsHeard { get; private set; }

    /// <summary>Известны ли точные координаты системы.</summary>
    public bool CoordinatesKnown { get; private set; }

    /// <summary>Завершён ли квест входа.</summary>
    public bool QuestCompleted { get; private set; }

    /// <summary>Сколько раз игрок входил в систему.</summary>
    public int VisitCount { get; private set; }

    /// <summary>Игровая секунда первого входа или −1.</summary>
    public long FirstVisitSecond { get; private set; } = -1L;

    /// <summary>Игровая секунда последнего входа или −1.</summary>
    public long LastVisitSecond { get; private set; } = -1L;

    /// <summary>Текущая доступность системы.</summary>
    public SecretAvailability Availability { get; private set; } = SecretAvailability.Available;

    /// <summary>Израсходованные события в порядке срабатывания.</summary>
    public IReadOnlyList<string> ConsumedEventIds => _consumedEventIds;

    /// <summary>Изменённые (терраформированные) тела в порядке изменения.</summary>
    public IReadOnlyList<int> AlteredBodyIndices => _alteredBodyIndices;

    /// <summary>Разрушенные тела в порядке разрушения.</summary>
    public IReadOnlyList<int> DestroyedBodyIndices => _destroyedBodyIndices;

    /// <summary>Разблокированные достижения в порядке получения.</summary>
    public IReadOnlyList<string> AchievementIds => _achievementIds;

    /// <summary>Записывает услышанный слух (не больше <see cref="MaxRumors"/>).</summary>
    public void RecordRumor()
    {
        if (RumorsHeard < MaxRumors)
        {
            RumorsHeard++;
        }
    }

    /// <summary>Отмечает, что координаты системы стали известны.</summary>
    public void RevealCoordinates() => CoordinatesKnown = true;

    /// <summary>Отмечает завершение квеста входа.</summary>
    public void CompleteQuest() => QuestCompleted = true;

    /// <summary>Записывает вход в систему.</summary>
    /// <param name="clockSecond">Игровая секунда входа (отрицательная трактуется как 0).</param>
    public void RecordVisit(long clockSecond)
    {
        long second = Math.Max(0L, clockSecond);
        if (VisitCount < MaxVisits)
        {
            VisitCount++;
        }

        if (FirstVisitSecond < 0L)
        {
            FirstVisitSecond = second;
        }

        if (second > LastVisitSecond)
        {
            LastVisitSecond = second;
        }
    }

    /// <summary>Пытается отметить событие как израсходованное.</summary>
    /// <param name="eventId">Идентификатор события.</param>
    /// <returns><see langword="false"/>, если событие уже израсходовано, журнал полон или id некорректен.</returns>
    public bool TryConsumeEvent(string eventId)
    {
        if (!IsValidId(eventId) || _consumedEventIds.Count >= MaxConsumedEvents)
        {
            return false;
        }

        if (_consumedEventIds.Contains(eventId, StringComparer.Ordinal))
        {
            return false;
        }

        _consumedEventIds.Add(eventId);
        return true;
    }

    /// <summary>Израсходовано ли событие.</summary>
    /// <param name="eventId">Идентификатор события.</param>
    public bool IsEventConsumed(string eventId)
        => !string.IsNullOrWhiteSpace(eventId) && _consumedEventIds.Contains(eventId, StringComparer.Ordinal);

    /// <summary>Пытается отметить тело как терраформированное.</summary>
    /// <param name="bodyIndex">Индекс тела 0..63.</param>
    /// <returns><see langword="false"/>, если индекс некорректен или тело уже изменено.</returns>
    public bool TryAlterBody(int bodyIndex)
    {
        if (!AddBody(_alteredBodyIndices, bodyIndex))
        {
            return false;
        }

        MarkAltered();
        return true;
    }

    /// <summary>Пытается отметить тело как разрушенное.</summary>
    /// <param name="bodyIndex">Индекс тела 0..63.</param>
    /// <returns><see langword="false"/>, если индекс некорректен или тело уже разрушено.</returns>
    public bool TryDestroyBody(int bodyIndex)
    {
        if (!AddBody(_destroyedBodyIndices, bodyIndex))
        {
            return false;
        }

        MarkAltered();
        return true;
    }

    /// <summary>Пытается разблокировать достижение.</summary>
    /// <param name="achievementId">Идентификатор достижения.</param>
    /// <returns><see langword="false"/>, если достижение уже получено, список полон или id некорректен.</returns>
    public bool TryUnlockAchievement(string achievementId)
    {
        if (!IsValidId(achievementId) || _achievementIds.Count >= MaxAchievements)
        {
            return false;
        }

        if (_achievementIds.Contains(achievementId, StringComparer.Ordinal))
        {
            return false;
        }

        _achievementIds.Add(achievementId);
        return true;
    }

    /// <summary>Получено ли достижение.</summary>
    /// <param name="achievementId">Идентификатор достижения.</param>
    public bool HasAchievement(string achievementId)
        => !string.IsNullOrWhiteSpace(achievementId) && _achievementIds.Contains(achievementId, StringComparer.Ordinal);

    /// <summary>Отмечает систему как израсходованную (одноразовый вход).</summary>
    public void MarkConsumed()
    {
        if (Availability == SecretAvailability.Available || Availability == SecretAvailability.Altered)
        {
            Availability = SecretAvailability.Consumed;
        }
    }

    /// <summary>Отмечает систему как исчезнувшую.</summary>
    public void MarkVanished() => Availability = SecretAvailability.Vanished;

    /// <summary>Возвращает независимую копию состояния.</summary>
    public SecretAccessState Clone()
    {
        var copy = new SecretAccessState(SecretId)
        {
            RumorsHeard = RumorsHeard,
            CoordinatesKnown = CoordinatesKnown,
            QuestCompleted = QuestCompleted,
            VisitCount = VisitCount,
            FirstVisitSecond = FirstVisitSecond,
            LastVisitSecond = LastVisitSecond,
            Availability = Availability,
        };

        copy._consumedEventIds.AddRange(_consumedEventIds);
        copy._alteredBodyIndices.AddRange(_alteredBodyIndices);
        copy._destroyedBodyIndices.AddRange(_destroyedBodyIndices);
        copy._achievementIds.AddRange(_achievementIds);
        return copy;
    }

    /// <inheritdoc />
    public override string ToString()
        => SecretId + " · визитов " + VisitCount.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + " · " + Availability;

    /// <summary>Проверяет, что достижение ещё можно добавить, и добавляет без учёта дублей.</summary>
    /// <param name="achievementId">Идентификатор достижения.</param>
    internal void AddAchievementUnchecked(string achievementId)
    {
        if (IsValidId(achievementId) && _achievementIds.Count < MaxAchievements)
        {
            _achievementIds.Add(achievementId);
        }
    }

    /// <summary>Добавляет событие без проверок (используется загрузкой из сейва).</summary>
    /// <param name="eventId">Идентификатор события.</param>
    internal void AddConsumedEventUnchecked(string eventId)
    {
        if (IsValidId(eventId)
            && _consumedEventIds.Count < MaxConsumedEvents
            && !_consumedEventIds.Contains(eventId, StringComparer.Ordinal))
        {
            _consumedEventIds.Add(eventId);
        }
    }

    /// <summary>Добавляет изменённое тело без проверок (используется загрузкой из сейва).</summary>
    /// <param name="bodyIndex">Индекс тела 0..63.</param>
    internal void AddAlteredBodyUnchecked(int bodyIndex)
    {
        if (bodyIndex is >= 0 and <= SecretBodyDefinition.MaxBodyIndex
            && _alteredBodyIndices.Count < MaxAlteredBodies
            && !_alteredBodyIndices.Contains(bodyIndex))
        {
            _alteredBodyIndices.Add(bodyIndex);
        }
    }

    /// <summary>Добавляет разрушенное тело без проверок (используется загрузкой из сейва).</summary>
    /// <param name="bodyIndex">Индекс тела 0..63.</param>
    internal void AddDestroyedBodyUnchecked(int bodyIndex)
    {
        if (bodyIndex is >= 0 and <= SecretBodyDefinition.MaxBodyIndex
            && _destroyedBodyIndices.Count < MaxAlteredBodies
            && !_destroyedBodyIndices.Contains(bodyIndex))
        {
            _destroyedBodyIndices.Add(bodyIndex);
        }
    }

    /// <summary>Восстанавливает счётчики из сейва с клампами.</summary>
    internal void RestoreProgress(int rumorsHeard, bool coordinatesKnown, bool questCompleted)
    {
        RumorsHeard = Math.Clamp(rumorsHeard, 0, MaxRumors);
        CoordinatesKnown = coordinatesKnown;
        QuestCompleted = questCompleted;
    }

    /// <summary>Восстанавливает визиты из сейва с клампами и согласованием порядка.</summary>
    internal void RestoreVisits(int visitCount, long firstVisitSecond, long lastVisitSecond)
    {
        VisitCount = Math.Clamp(visitCount, 0, MaxVisits);
        FirstVisitSecond = firstVisitSecond < 0L ? -1L : firstVisitSecond;
        LastVisitSecond = lastVisitSecond < 0L ? -1L : lastVisitSecond;
        if (FirstVisitSecond >= 0L && LastVisitSecond >= 0L && FirstVisitSecond > LastVisitSecond)
        {
            (FirstVisitSecond, LastVisitSecond) = (LastVisitSecond, FirstVisitSecond);
        }
    }

    /// <summary>Восстанавливает доступность из сейва.</summary>
    internal void RestoreAvailability(SecretAvailability availability)
    {
        Availability = Enum.IsDefined(availability) ? availability : SecretAvailability.Available;
    }

    private void MarkAltered()
    {
        if (Availability == SecretAvailability.Available)
        {
            Availability = SecretAvailability.Altered;
        }
    }

    private static bool AddBody(List<int> list, int bodyIndex)
    {
        if (bodyIndex is < 0 or > SecretBodyDefinition.MaxBodyIndex || list.Count >= MaxAlteredBodies)
        {
            return false;
        }

        if (list.Contains(bodyIndex))
        {
            return false;
        }

        list.Add(bodyIndex);
        return true;
    }

    private static bool IsValidId(string? value)
        => !string.IsNullOrWhiteSpace(value) && value.Length <= 64;
}
