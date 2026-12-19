using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Station.Nav;

/// <summary>Фаза детерминированного автомата кабины лифта.</summary>
public enum StationLiftPhase
{
    /// <summary>Кабина стоит на палубе, двери закрыты.</summary>
    Idle = 0,

    /// <summary>Кабина едет к палубе вызова.</summary>
    ToCall = 1,

    /// <summary>Кабина на месте, двери открыты (можно войти).</summary>
    DoorsOpen = 2,

    /// <summary>Кабина едет к выбранной палубе (игрок внутри).</summary>
    ToTarget = 3,
}

/// <summary>Снимок состояния одной кабины для HUD/карты.</summary>
/// <param name="LiftIndex">Индекс вертикальной связи.</param>
/// <param name="CabinDeck">Палуба, где находится (или куда едет) кабина.</param>
/// <param name="TargetDeck">Целевая палуба текущей фазы.</param>
/// <param name="Phase">Текущая фаза.</param>
/// <param name="RemainingMs">Остаток текущей фазы в миллисекундах.</param>
/// <param name="CanBoard">Истина, если двери открыты и можно войти.</param>
/// <param name="StatusLine">Готовая строка статуса для карты/HUD.</param>
public sealed record StationLiftState(
    int LiftIndex,
    int CabinDeck,
    int TargetDeck,
    StationLiftPhase Phase,
    long RemainingMs,
    bool CanBoard,
    string StatusLine);

/// <summary>
/// Детерминированный диспетчер лифтов станции: вызов кабины, ожидание, посадка и поездка.
/// </summary>
/// <remarks>
/// <para>
/// Время идёт только через <see cref="Advance"/> с целыми миллисекундами, которые передаёт хост
/// (кадровый аккумулятор в UI). Никаких системных часов, таймеров и случайности: одинаковый
/// набор вызовов и одинаковые тики дают одинаковое состояние на любом рантайме — это удобно и
/// для тестов, и для будущей сетевой синхронизации интерьера.
/// </para>
/// <para>
/// Диспетчер — презентационная навигация: он не двигает игрока и не меняет снимок симуляции.
/// Кабина «живёт» на вертикальной связи реального плана (лифт/подъёмник/лестница), а сама
/// геометрия кабины в 3D-хабе — часть бесшовного интерьера (без сцен и загрузок).
/// </para>
/// </remarks>
public sealed class StationLiftDirector
{
    /// <summary>Время проезда одной палубы, миллисекунды.</summary>
    public const int MillisecondsPerDeck = 900;

    /// <summary>Время открытия/закрытия дверей, миллисекунды.</summary>
    public const int DoorTransitionMilliseconds = 350;

    /// <summary>Сколько двери остаются открытыми без посадки, миллисекунды.</summary>
    public const int DoorDwellMilliseconds = 1800;

    /// <summary>Предел одного шага времени (защита от скачка кадра после паузы).</summary>
    public const long MaxAdvanceMilliseconds = 5_000;

    private readonly IReadOnlyList<StationLiftSpec> _lifts;
    private readonly Cabin[] _cabins;
    private long _nowMs;

    private StationLiftDirector(IReadOnlyList<StationLiftSpec> lifts)
    {
        _lifts = lifts;
        _cabins = new Cabin[lifts.Count];
        for (int i = 0; i < lifts.Count; i++)
        {
            // Стартовая палуба кабины — палуба первой комнаты связи. Детерминированно от плана.
            _cabins[i] = new Cabin { CabinDeck = lifts[i].DeckA };
        }
    }

    /// <summary>Создаёт диспетчер для вертикальных связей станции.</summary>
    /// <param name="lifts">Связи из <see cref="StationNavigator.Lifts"/>.</param>
    /// <returns>Диспетчер с кабинами на палубах <see cref="StationLiftSpec.DeckA"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="lifts"/> равен <see langword="null"/>.</exception>
    public static StationLiftDirector Create(IReadOnlyList<StationLiftSpec> lifts)
    {
        ArgumentNullException.ThrowIfNull(lifts);
        return new StationLiftDirector(lifts);
    }

    /// <summary>Диспетчерское время в миллисекундах (только через <see cref="Advance"/>).</summary>
    public long NowMs => _nowMs;

    /// <summary>Все вертикальные связи диспетчера.</summary>
    public IReadOnlyList<StationLiftSpec> Lifts => _lifts;

    /// <summary>Продвигает время диспетчера на указанное число миллисекунд.</summary>
    /// <param name="deltaMs">Шаг времени; отрицательный игнорируется, больше <see cref="MaxAdvanceMilliseconds"/> обрезается.</param>
    public void Advance(long deltaMs)
    {
        if (deltaMs <= 0)
        {
            return;
        }

        deltaMs = Math.Min(deltaMs, MaxAdvanceMilliseconds);
        _nowMs += deltaMs;
        for (int i = 0; i < _cabins.Length; i++)
        {
            AdvanceCabin(i, deltaMs);
        }
    }

    /// <summary>
    /// Вызывает кабину на указанную палубу. Если кабина уже здесь, двери открываются (или
    /// продлевается стоянка). Возвращает <see langword="false"/> для неизвестной связи/палубы.
    /// </summary>
    /// <param name="liftIndex">Индекс связи.</param>
    /// <param name="fromDeck">Палуба вызова.</param>
    public bool Call(int liftIndex, int fromDeck)
    {
        if (!IsValidLiftDeck(liftIndex, fromDeck))
        {
            return false;
        }

        ref Cabin cabin = ref _cabins[liftIndex];
        if (cabin.CabinDeck == fromDeck)
        {
            if (cabin.Phase != StationLiftPhase.DoorsOpen)
            {
                cabin.Phase = StationLiftPhase.DoorsOpen;
                cabin.PhaseElapsedMs = 0;
            }
            else if (cabin.PhaseElapsedMs > DoorDwellMilliseconds - DoorTransitionMilliseconds)
            {
                // Повторный вызов у открытых дверей продлевает стоянку, но не бесконечно.
                cabin.PhaseElapsedMs = 0;
            }

            return true;
        }

        cabin.Phase = StationLiftPhase.ToCall;
        cabin.TargetDeck = fromDeck;
        cabin.PhaseElapsedMs = 0;
        return true;
    }

    /// <summary>
    /// Вход в кабину и поездка на палубу. Работает только при открытых дверях на текущей палубе.
    /// </summary>
    /// <param name="liftIndex">Индекс связи.</param>
    /// <param name="targetDeck">Палуба назначения.</param>
    /// <returns><see langword="true"/>, если поездка началась (или уже идёт к этой палубе).</returns>
    public bool Board(int liftIndex, int targetDeck)
    {
        if (!IsValidLiftDeck(liftIndex, targetDeck))
        {
            return false;
        }

        ref Cabin cabin = ref _cabins[liftIndex];
        if (cabin.Phase == StationLiftPhase.DoorsOpen && cabin.CabinDeck == targetDeck)
        {
            // Уже на месте: двери остаются открытыми, поездка не нужна.
            cabin.PhaseElapsedMs = Math.Min(cabin.PhaseElapsedMs, DoorDwellMilliseconds - DoorTransitionMilliseconds);
            return true;
        }

        if (cabin.Phase != StationLiftPhase.DoorsOpen)
        {
            return false;
        }

        cabin.Phase = StationLiftPhase.ToTarget;
        cabin.TargetDeck = targetDeck;
        cabin.PhaseElapsedMs = 0;
        return true;
    }

    /// <summary>Возвращает снимок состояния кабины (или пустую строку статуса для плохого индекса).</summary>
    /// <param name="liftIndex">Индекс связи.</param>
    public StationLiftState GetState(int liftIndex)
    {
        if (liftIndex < 0 || liftIndex >= _lifts.Count)
        {
            return new StationLiftState(liftIndex, -1, -1, StationLiftPhase.Idle, 0, false, "лифт недоступен");
        }

        Cabin cabin = _cabins[liftIndex];
        long remaining = RemainingMilliseconds(cabin);
        string status = cabin.Phase switch
        {
            StationLiftPhase.ToCall => string.Create(
                CultureInfo.InvariantCulture,
                $"кабина на палубе {cabin.CabinDeck + 1} → вызов на {cabin.TargetDeck + 1} · {remaining / 1000.0:0.0} c"),
            StationLiftPhase.DoorsOpen => string.Create(
                CultureInfo.InvariantCulture,
                $"двери открыты · палуба {cabin.CabinDeck + 1} · посадка [L]"),
            StationLiftPhase.ToTarget => string.Create(
                CultureInfo.InvariantCulture,
                $"в кабине · {cabin.CabinDeck + 1} → {cabin.TargetDeck + 1} · {remaining / 1000.0:0.0} c"),
            _ => string.Create(
                CultureInfo.InvariantCulture,
                $"кабина на палубе {cabin.CabinDeck + 1} · ожидает вызова"),
        };
        return new StationLiftState(
            liftIndex,
            cabin.CabinDeck,
            cabin.TargetDeck,
            cabin.Phase,
            remaining,
            cabin.Phase == StationLiftPhase.DoorsOpen,
            status);
    }

    /// <summary>Время проезда между палубами в миллисекундах (для подсказок и тестов).</summary>
    /// <param name="fromDeck">Палуба отправления.</param>
    /// <param name="toDeck">Палуба назначения.</param>
    public static long TravelMilliseconds(int fromDeck, int toDeck)
        => Math.Abs(toDeck - fromDeck) * (long)MillisecondsPerDeck;

    private void AdvanceCabin(int liftIndex, long deltaMs)
    {
        ref Cabin cabin = ref _cabins[liftIndex];
        long remaining = deltaMs;
        int guard = 0;
        while (remaining > 0 && guard++ < 8)
        {
            if (cabin.Phase == StationLiftPhase.Idle)
            {
                cabin.PhaseElapsedMs = 0;
                return;
            }

            long phaseLength = PhaseLengthMilliseconds(cabin);
            long left = phaseLength - cabin.PhaseElapsedMs;
            if (remaining < left)
            {
                cabin.PhaseElapsedMs += remaining;
                return;
            }

            remaining -= left;
            cabin.PhaseElapsedMs = 0;
            if (cabin.Phase is StationLiftPhase.ToCall or StationLiftPhase.ToTarget)
            {
                cabin.CabinDeck = cabin.TargetDeck;
                cabin.Phase = StationLiftPhase.DoorsOpen;
            }
            else if (cabin.Phase == StationLiftPhase.DoorsOpen)
            {
                cabin.Phase = StationLiftPhase.Idle;
                return;
            }
        }
    }

    private static long RemainingMilliseconds(in Cabin cabin)
    {
        if (cabin.Phase == StationLiftPhase.Idle)
        {
            return 0;
        }

        long left = PhaseLengthMilliseconds(cabin) - cabin.PhaseElapsedMs;
        return Math.Max(0, left);
    }

    private static long PhaseLengthMilliseconds(in Cabin cabin) => cabin.Phase switch
    {
        StationLiftPhase.ToCall => DoorTransitionMilliseconds + TravelMilliseconds(cabin.CabinDeck, cabin.TargetDeck),
        StationLiftPhase.ToTarget => DoorTransitionMilliseconds + TravelMilliseconds(cabin.CabinDeck, cabin.TargetDeck),
        StationLiftPhase.DoorsOpen => DoorDwellMilliseconds,
        _ => 0,
    };

    private bool IsValidLiftDeck(int liftIndex, int deck)
        => liftIndex >= 0 && liftIndex < _lifts.Count && _lifts[liftIndex].ServesDeck(deck);

    private struct Cabin
    {
        public int CabinDeck;
        public int TargetDeck;
        public StationLiftPhase Phase;
        public long PhaseElapsedMs;
    }
}