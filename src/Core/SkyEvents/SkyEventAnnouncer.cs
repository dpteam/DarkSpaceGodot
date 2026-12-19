using System;
using System.Collections.Generic;

namespace DarkSpace.Core.SkyEvents;

/// <summary>Место наблюдения для правил уведомлений: поверхность или полёт.</summary>
public enum SkyAnnouncementScope
{
    /// <summary>Прогулка/кокпит на площадке: сообщаем обо всех явлениях, но с паузами.</summary>
    Ground = 0,

    /// <summary>Полёт: только то, что требует внимания или действительно редко.</summary>
    Flight = 1,
}

/// <summary>
/// Настройки уведомлений о событиях неба: минимальный зазор между сообщениями и кулдауны по
/// категориям/редким явлениям. Всё в игровых секундах, никаких часов реального времени.
/// </summary>
public sealed record SkyEventAnnouncementPolicy
{
    /// <summary>Минимальный зазор между обычными уведомлениями, секунды.</summary>
    public const double DefaultMinGapSeconds = 25.0;

    /// <summary>Минимальный зазор для важных событий (опасность/радиация), секунды.</summary>
    public const double DefaultImportantGapSeconds = 8.0;

    /// <summary>Кулдаун на уведомления одной категории, секунды.</summary>
    public const double DefaultCategoryCooldownSeconds = 150.0;

    /// <summary>Кулдаун на редкие/исключительные уведомления, секунды.</summary>
    public const double DefaultRareCooldownSeconds = 420.0;

    /// <summary>Максимально допустимый зазор/кулдаун, секунды.</summary>
    public const double MaxCooldownSeconds = 3600.0;

    /// <summary>Минимальный зазор между обычными уведомлениями, секунды.</summary>
    public double MinGapSeconds { get; init; } = DefaultMinGapSeconds;

    /// <summary>Минимальный зазор между важными уведомлениями, секунды.</summary>
    public double ImportantGapSeconds { get; init; } = DefaultImportantGapSeconds;

    /// <summary>Кулдаун одной категории, секунды (0 — без кулдауна).</summary>
    public double CategoryCooldownSeconds { get; init; } = DefaultCategoryCooldownSeconds;

    /// <summary>Кулдаун редких явлений, секунды (0 — без кулдауна).</summary>
    public double RareCooldownSeconds { get; init; } = DefaultRareCooldownSeconds;

    /// <summary>Уведомления поверхности: частые явления разрешены, паузы умеренные.</summary>
    public static SkyEventAnnouncementPolicy Ground { get; } = new();

    /// <summary>Уведомления полёта: тот же зазор, но категории остывают дольше.</summary>
    public static SkyEventAnnouncementPolicy Flight { get; } = new()
    {
        CategoryCooldownSeconds = 240.0,
        RareCooldownSeconds = 600.0,
    };

    /// <summary>Проверяет инварианты настроек.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если зазор или кулдаун вне диапазона.</exception>
    /// <exception cref="ArgumentException">Если важный зазор больше обычного.</exception>
    public void Validate()
    {
        if (!double.IsFinite(MinGapSeconds) || MinGapSeconds < 0.0 || MinGapSeconds > MaxCooldownSeconds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MinGapSeconds),
                MinGapSeconds,
                $"Зазор между уведомлениями должен быть 0..{MaxCooldownSeconds} с.");
        }

        if (!double.IsFinite(ImportantGapSeconds) || ImportantGapSeconds < 0.0 || ImportantGapSeconds > MaxCooldownSeconds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(ImportantGapSeconds),
                ImportantGapSeconds,
                $"Зазор важных уведомлений должен быть 0..{MaxCooldownSeconds} с.");
        }

        if (ImportantGapSeconds > MinGapSeconds)
        {
            // Важные события не должны ждать дольше обычных: иначе пиратский заход глушил бы тревогу.
            throw new ArgumentException("Зазор важных уведомлений не может быть больше обычного.", nameof(ImportantGapSeconds));
        }

        if (!double.IsFinite(CategoryCooldownSeconds)
            || CategoryCooldownSeconds < 0.0
            || CategoryCooldownSeconds > MaxCooldownSeconds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(CategoryCooldownSeconds),
                CategoryCooldownSeconds,
                $"Кулдаун категории должен быть 0..{MaxCooldownSeconds} с.");
        }

        if (!double.IsFinite(RareCooldownSeconds) || RareCooldownSeconds < 0.0 || RareCooldownSeconds > MaxCooldownSeconds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(RareCooldownSeconds),
                RareCooldownSeconds,
                $"Кулдаун редких явлений должен быть 0..{MaxCooldownSeconds} с.");
        }
    }
}

/// <summary>Решение об уведомлении: какое событие и когда озвучено.</summary>
/// <param name="Id">Идентификатор события.</param>
/// <param name="TypeId">Идентификатор типа из каталога.</param>
/// <param name="Kind">Тип события.</param>
/// <param name="Category">Категория.</param>
/// <param name="Rarity">Редкость.</param>
/// <param name="DangerLevel">Уровень опасности 0..3.</param>
/// <param name="Second">Игровая секунда, на которой показано уведомление.</param>
/// <param name="Important">true — событие требует реакции (опасность/радиация/помощь).</param>
public readonly record struct SkyEventAnnouncement(
    ulong Id,
    string TypeId,
    SkyEventKind Kind,
    SkyEventCategory Category,
    SkyEventRarity Rarity,
    int DangerLevel,
    double Second,
    bool Important);

/// <summary>
/// Детерминированный фильтр уведомлений о событиях неба: без спама, с кулдаунами и без потери
/// важных сообщений.
/// </summary>
/// <remarks>
/// <para>
/// Фильтр не планирует события (это <see cref="SkyEventPlanner"/>) и не хранит состояние мира: он
/// лишь решает, стоит ли показать уведомление о уже начавшемся событии. Решение зависит только от
/// последовательности событий и игрового времени, поэтому одинаковый вход даёт одинаковый выход
/// (без генераторов псевдослучайных чисел, часов реального времени, <c>Guid</c> и строковых хешей).
/// </para>
/// <para>
/// Правила: одно событие — не больше одного уведомления; между сообщениями выдерживается зазор;
/// категория и редкие явления остывают раздельно. В полёте визуальные «просто посмотреть»
/// события остаются только строкой HUD, а уведомление получают опасное и редкое.
/// </para>
/// </remarks>
public sealed class SkyEventAnnouncer
{
    /// <summary>Сколько идентификаторов событий помнить для защиты от повторов.</summary>
    public const int MaxRememberedIds = 256;

    private readonly HashSet<ulong> _seen = new();
    private readonly Queue<ulong> _seenOrder = new();
    private readonly Dictionary<SkyEventCategory, double> _lastByCategory = new();
    private double _lastSecond = double.NegativeInfinity;
    private double _lastRareSecond = double.NegativeInfinity;

    /// <summary>Создаёт фильтр уведомлений для места наблюдения.</summary>
    /// <param name="scope">Поверхность или полёт.</param>
    /// <param name="policy">Настройки; <see langword="null"/> — пресет места наблюдения.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если настройки некорректны.</exception>
    public SkyEventAnnouncer(SkyAnnouncementScope scope, SkyEventAnnouncementPolicy? policy = null)
    {
        Scope = scope;
        Policy = policy ?? (scope == SkyAnnouncementScope.Flight
            ? SkyEventAnnouncementPolicy.Flight
            : SkyEventAnnouncementPolicy.Ground);
        Policy.Validate();
    }

    /// <summary>Место наблюдения.</summary>
    public SkyAnnouncementScope Scope { get; }

    /// <summary>Настройки уведомлений.</summary>
    public SkyEventAnnouncementPolicy Policy { get; }

    /// <summary>Сколько уведомлений уже показано.</summary>
    public int AnnouncedCount { get; private set; }

    /// <summary>Игровая секунда последнего уведомления (или <see cref="double.NegativeInfinity"/>).</summary>
    public double LastAnnouncementSecond => _lastSecond;

    /// <summary>
    /// Решает, показывать ли уведомление о начавшемся событии.
    /// </summary>
    /// <param name="instance">Событие неба.</param>
    /// <param name="simTime">Текущее игровое время, секунды.</param>
    /// <returns>Решение или <see langword="null"/>, если событие нужно молча пропустить.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если время не конечно.</exception>
    public SkyEventAnnouncement? Consider(SkyEventInstance instance, double simTime)
    {
        ArgumentNullException.ThrowIfNull(instance);
        if (!double.IsFinite(simTime))
        {
            throw new ArgumentOutOfRangeException(nameof(simTime), simTime, "Время должно быть конечным.");
        }

        // Событие запоминаем даже при отказе: повторный кадр того же события не должен «дождаться»
        // конца кулдауна и всплыть позже — иначе уведомление станет ложным.
        if (!Remember(instance.Id))
        {
            return null;
        }

        bool important = IsImportant(instance);
        if (Scope == SkyAnnouncementScope.Flight && !important && instance.Rarity < SkyEventRarity.Rare)
        {
            return null;
        }

        double gap = important ? Policy.ImportantGapSeconds : Policy.MinGapSeconds;
        if (simTime - _lastSecond < gap)
        {
            return null;
        }

        if (Policy.CategoryCooldownSeconds > 0.0
            && _lastByCategory.TryGetValue(instance.Category, out double categorySecond)
            && simTime - categorySecond < Policy.CategoryCooldownSeconds)
        {
            return null;
        }

        bool rare = instance.Rarity >= SkyEventRarity.Rare;
        if (rare && Policy.RareCooldownSeconds > 0.0 && simTime - _lastRareSecond < Policy.RareCooldownSeconds)
        {
            return null;
        }

        _lastSecond = simTime;
        _lastByCategory[instance.Category] = simTime;
        if (rare)
        {
            _lastRareSecond = simTime;
        }

        AnnouncedCount++;
        return new SkyEventAnnouncement(
            instance.Id,
            instance.TypeId,
            instance.Kind,
            instance.Category,
            instance.Rarity,
            instance.DangerLevel,
            simTime,
            important);
    }

    /// <summary>Сбрасывает историю уведомлений (новая площадка/смена).</summary>
    public void Reset()
    {
        _seen.Clear();
        _seenOrder.Clear();
        _lastByCategory.Clear();
        _lastSecond = double.NegativeInfinity;
        _lastRareSecond = double.NegativeInfinity;
        AnnouncedCount = 0;
    }

    /// <summary>Требует ли событие реакции игрока (опасность или радиация).</summary>
    /// <param name="instance">Событие неба.</param>
    /// <remarks>
    /// «Помощь» сюда не входит: торговый борт с предложением груза — приятная новость, но не повод
    /// прерывать полёт сообщением. Капсула и прочие находки проходят по редкости.
    /// </remarks>
    public static bool IsImportant(SkyEventInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        return instance.DangerLevel >= 2
            || instance.Consequence is SkyConsequenceKind.Danger or SkyConsequenceKind.Radiation;
    }

    private bool Remember(ulong id)
    {
        if (!_seen.Add(id))
        {
            return false;
        }

        _seenOrder.Enqueue(id);
        while (_seenOrder.Count > MaxRememberedIds)
        {
            _seen.Remove(_seenOrder.Dequeue());
        }

        return true;
    }
}