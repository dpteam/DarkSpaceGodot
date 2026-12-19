using System;
using System.Collections.Generic;
using DarkSpace.Core.Station.Mega;

namespace DarkSpace.Core.Station.Elevator;

/// <summary>Состояние кабины лифта (детерминированная модель, без движка).</summary>
public enum ElevatorMotionState
{
    /// <summary>Кабина стоит на палубе, двери закрыты, вызовов нет.</summary>
    Idle = 0,

    /// <summary>Двери открываются.</summary>
    Opening = 1,

    /// <summary>Двери открыты (посадка/высадка).</summary>
    Open = 2,

    /// <summary>Двери закрываются.</summary>
    Closing = 3,

    /// <summary>Кабина едет к целевой палубе.</summary>
    Moving = 4,
}

/// <summary>Направление движения кабины для HUD/дисплея.</summary>
public enum ElevatorDirection
{
    /// <summary>Стоит или двери открыты.</summary>
    None = 0,

    /// <summary>Вверх.</summary>
    Up = 1,

    /// <summary>Вниз.</summary>
    Down = 2,
}

/// <summary>
/// Остановка лифта на палубе мега-плана: код/название палубы, физическая высота пола,
/// комнаты палубы и якорь бесшовного мира (палуба из <c>MegaStationSeamlessBinding</c>).
/// </summary>
/// <remarks>
/// <para>
/// Высота <see cref="FloorY"/> — мировая высота пола остановки в той же сцене хаба,
/// <c>deckIndex * DeckHeightMeters</c>. Это не «сетка палубы» плана, а реальная геометрия:
/// кабина едет по шахте вверх/вниз, двери открываются на площадку своего этажа.
/// </para>
/// <para>
/// Все данные — производные от <c>MegaStationPlan</c> и его бесшовной привязки; собственных
/// сидов и случайности у остановки нет.
/// </para>
/// </remarks>
public sealed class ElevatorDeckStop
{
    /// <summary>Индекс палубы в <see cref="MegaStationPlan.Decks"/>.</summary>
    public int DeckIndex { get; init; }

    /// <summary>Короткий код палубы (A, B, C, …).</summary>
    public string Code { get; init; } = string.Empty;

    /// <summary>Название палубы для UI.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Тема палубы (для цвета и подписи площадки).</summary>
    public StationDeckTheme Theme { get; init; }

    /// <summary>Русская подпись темы палубы (например, «ЖИЛАЯ»).</summary>
    public string ThemeLabel { get; init; } = string.Empty;

    /// <summary>Короткое описание палубы.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Мировая высота пола остановки, метры.</summary>
    public double FloorY { get; init; }

    /// <summary>Истина для скрытой/секретной палубы.</summary>
    public bool IsSecret { get; init; }

    /// <summary>Истина, если палуба уже физически построена в текущем хабе (нижний ярус/галерея).</summary>
    public bool IsPhysicalHubTier { get; init; }

    /// <summary>Идентификаторы комнат палубы в порядке плана.</summary>
    public IReadOnlyList<int> RoomIds { get; init; } = Array.Empty<int>();

    /// <summary>Коды комнат палубы в порядке плана.</summary>
    public IReadOnlyList<string> RoomCodes { get; init; } = Array.Empty<string>();

    /// <summary>Русские подписи комнат палубы (до пяти для табло площадки).</summary>
    public IReadOnlyList<string> RoomLabels { get; init; } = Array.Empty<string>();

    /// <summary>Комната-лифтовой холл на палубе (предпочтительно <see cref="MegaRoomKind.TransitHub"/>) или -1.</summary>
    public int ElevatorRoomId { get; init; } = -1;

    /// <summary>Значение якоря палубы из бесшовной привязки (0, если привязки не было).</summary>
    public ulong AnchorValue { get; init; }

    /// <summary>Стабильный ключ якоря палубы (например, <c>station:interior:deck:A</c>).</summary>
    public string AnchorStableKey { get; init; } = string.Empty;

    /// <summary>Подпись остановки для табло: «ПАЛУБА A · ГЛАВНАЯ».</summary>
    public string Title => string.IsNullOrEmpty(Name) ? $"ПАЛУБА {Code}" : $"ПАЛУБА {Code} · {Name}";

    /// <summary>Есть ли на палубе хотя бы одна обычная комната.</summary>
    public bool HasPublicRooms
    {
        get
        {
            for (int i = 0; i < RoomIds.Count; i++)
            {
                if (RoomIds[i] >= 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}

/// <summary>Настройки построения плана лифта из мега-плана станции.</summary>
public sealed record StationElevatorOptions
{
    /// <summary>Стабильный идентификатор шахты/лифта (ASCII).</summary>
    public string ShaftId { get; init; } = "main";

    /// <summary>Индекс палубы, на которой кабина стоит при старте (0 — главная).</summary>
    public int StartDeckIndex { get; init; }

    /// <summary>Высота одной палубы по вертикали, метры (совпадает с шагом якорей палуб: 4.0).</summary>
    public double DeckHeightMeters { get; init; } = 4.0;

    /// <summary>Максимальная скорость кабины, м/с.</summary>
    public double CarSpeedMetersPerSecond { get; init; } = 2.6;

    /// <summary>Ускорение/торможение кабины, м/с².</summary>
    public double CarAccelerationMetersPerSecondSquared { get; init; } = 2.2;

    /// <summary>Время полного открытия/закрытия дверей, секунды.</summary>
    public double DoorSeconds { get; init; } = 0.55;

    /// <summary>Сколько двери стоят открытыми без выбора палубы, секунды.</summary>
    public double DoorHoldSeconds { get; init; } = 9.0;

    /// <summary>Профиль LowSpec: двери закрываются быстрее, меньше «стояния» (0 — не влиять).</summary>
    public bool LowSpec { get; init; }
}

/// <summary>
/// Детерминированный план лифта станции: остановки на всех палубах мега-плана, параметры
/// движения/дверей, якоря палуб и стартовая палуба.
/// </summary>
/// <remarks>
/// План — чистая производная <c>MegaStationPlan</c> и <c>MegaStationSeamlessBinding</c>:
/// он не меняет симуляцию, снимок и golden-хеш, не содержит времени/GUID/случайности.
/// </remarks>
public sealed class StationElevatorPlan
{
    /// <summary>Идентификатор шахты (ASCII).</summary>
    public string ShaftId { get; init; } = "main";

    /// <summary>Отображаемый код/название шахты для HUD (например, «ЛИФТ-1»).</summary>
    public string ShaftCode { get; init; } = "ЛИФТ-1";

    /// <summary>Остановки лифта в порядке индексов палуб.</summary>
    public IReadOnlyList<ElevatorDeckStop> Decks { get; init; } = Array.Empty<ElevatorDeckStop>();

    /// <summary>Индекс стартовой палубы кабины.</summary>
    public int StartDeckIndex { get; init; }

    /// <summary>Высота одной палубы, метры.</summary>
    public double DeckHeightMeters { get; init; } = 4.0;

    /// <summary>Максимальная скорость кабины, м/с.</summary>
    public double CarSpeedMetersPerSecond { get; init; } = 2.6;

    /// <summary>Ускорение/торможение кабины, м/с².</summary>
    public double CarAccelerationMetersPerSecondSquared { get; init; } = 2.2;

    /// <summary>Время полного открытия/закрытия дверей, секунды.</summary>
    public double DoorSeconds { get; init; } = 0.55;

    /// <summary>Время открытого стояния без выбора, секунды.</summary>
    public double DoorHoldSeconds { get; init; } = 9.0;

    /// <summary>Число остановок (палуб).</summary>
    public int DeckCount => Decks.Count;

    /// <summary>Верхняя высота пола остановки, метры.</summary>
    public double TopFloorY => Decks.Count == 0 ? 0.0 : Decks[Decks.Count - 1].FloorY;

    /// <summary>Находит остановку по индексу палубы или возвращает <see langword="null"/>.</summary>
    /// <param name="deckIndex">Индекс палубы.</param>
    public ElevatorDeckStop? FindDeck(int deckIndex)
        => deckIndex >= 0 && deckIndex < Decks.Count && Decks[deckIndex].DeckIndex == deckIndex
            ? Decks[deckIndex]
            : null;

    /// <summary>Находит остановку по коду палубы (A, B, …) или возвращает <see langword="null"/>.</summary>
    /// <param name="code">Код палубы.</param>
    public ElevatorDeckStop? FindDeckByCode(string? code)
    {
        if (string.IsNullOrEmpty(code))
        {
            return null;
        }

        for (int i = 0; i < Decks.Count; i++)
        {
            if (string.Equals(Decks[i].Code, code, StringComparison.OrdinalIgnoreCase))
            {
                return Decks[i];
            }
        }

        return null;
    }
}

/// <summary>
/// Детерминированная модель лифта: вызовы, выбор палубы, двери, движение кабины и очередь
/// остановок. Не зависит от движка, времени и случайности.
/// </summary>
/// <remarks>
/// <para>
/// Модель — единственный источник истины для состояния лифта: 3D-адаптер хаба только двигает
/// узлы сцены по <see cref="CarY"/> и <see cref="DoorOpenFraction"/>. Никаких телепортов:
/// позиция кабины интегрируется по скорости/ускорению с ограничением, двери открываются только
/// на остановке.
/// </para>
/// <para>
/// Детерминизм: все поля — <see cref="double"/>, интегрирование идёт от переданного
/// <c>dt</c>; одинаковые последовательности вызовов и шагов дают бит-в-бит одинаковое состояние.
/// </para>
/// </remarks>
public sealed class StationElevatorModel
{
    /// <summary>Минимальный шаг симуляции, секунды (защита от нулевого/отрицательного dt).</summary>
    public const double MinStepSeconds = 1.0e-4;

    private readonly List<int> _pendingCalls = new(4);
    private double _speed;
    private double _doorHold;

    /// <summary>Создаёт модель для готового плана лифта.</summary>
    /// <param name="plan">План лифта.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">План не содержит палуб.</exception>
    public StationElevatorModel(StationElevatorPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.Decks.Count == 0)
        {
            throw new ArgumentException("План лифта без палуб.", nameof(plan));
        }

        Plan = plan;
        CurrentDeckIndex = Math.Clamp(plan.StartDeckIndex, 0, plan.Decks.Count - 1);
        CarY = plan.Decks[CurrentDeckIndex].FloorY;
        State = ElevatorMotionState.Idle;
        Direction = ElevatorDirection.None;
        DoorOpenFraction = 0.0;
        TargetDeckIndex = -1;
    }

    /// <summary>План лифта.</summary>
    public StationElevatorPlan Plan { get; }

    /// <summary>Текущая палуба кабины (последняя достигнутая остановка).</summary>
    public int CurrentDeckIndex { get; private set; }

    /// <summary>Текущая высота пола кабины, метры.</summary>
    public double CarY { get; private set; }

    /// <summary>Состояние кабины.</summary>
    public ElevatorMotionState State { get; private set; }

    /// <summary>Открытие дверей: 0 — закрыты, 1 — полностью открыты.</summary>
    public double DoorOpenFraction { get; private set; }

    /// <summary>Целевая палуба или -1, если цель не задана.</summary>
    public int TargetDeckIndex { get; private set; }

    /// <summary>Направление движения для дисплея.</summary>
    public ElevatorDirection Direction { get; private set; }

    /// <summary>Очередь вызовов с палуб (в порядке поступления, без дублей).</summary>
    public IReadOnlyList<int> PendingCalls => _pendingCalls;

    /// <summary>Суммарное время движения кабины, секунды (для HUD и тестов).</summary>
    public double TravelSeconds { get; private set; }

    /// <summary>Число завершённых поездок (достигнутых чужих палуб).</summary>
    public int CompletedTrips { get; private set; }

    /// <summary>Двери полностью открыты.</summary>
    public bool IsDoorOpen => DoorOpenFraction >= 0.999;

    /// <summary>Кабина едет.</summary>
    public bool IsMoving => State == ElevatorMotionState.Moving;

    /// <summary>Текущая остановка плана.</summary>
    public ElevatorDeckStop CurrentStop => Plan.Decks[CurrentDeckIndex];

    /// <summary>Целевая остановка плана или <see langword="null"/>.</summary>
    public ElevatorDeckStop? TargetStop => TargetDeckIndex >= 0 ? Plan.FindDeck(TargetDeckIndex) : null;

    /// <summary>
    /// Вызов лифта с палубы (кнопка на площадке): кабина приедет и откроет двери.
    /// </summary>
    /// <param name="deckIndex">Палуба вызова.</param>
    /// <returns><see langword="true"/>, если вызов принят.</returns>
    public bool Call(int deckIndex)
    {
        if (Plan.FindDeck(deckIndex) is null)
        {
            return false;
        }

        if (deckIndex == CurrentDeckIndex && State is ElevatorMotionState.Idle or ElevatorMotionState.Closing)
        {
            // Кабина уже здесь: открываем двери, вызов не копится.
            TargetDeckIndex = -1;
            if (State == ElevatorMotionState.Idle)
            {
                BeginOpening();
            }

            return true;
        }

        if (!_pendingCalls.Contains(deckIndex) && deckIndex != TargetDeckIndex)
        {
            _pendingCalls.Add(deckIndex);
        }

        if (State == ElevatorMotionState.Idle)
        {
            StartNextCall();
        }

        return true;
    }

    /// <summary>
    /// Выбор палубы изнутри кабины: двери закрываются, кабина едет к цели.
    /// </summary>
    /// <param name="deckIndex">Палуба назначения.</param>
    /// <returns><see langword="true"/>, если выбор принят.</returns>
    public bool SelectDeck(int deckIndex)
    {
        if (Plan.FindDeck(deckIndex) is null)
        {
            return false;
        }

        if (deckIndex == CurrentDeckIndex && State != ElevatorMotionState.Moving)
        {
            TargetDeckIndex = -1;
            _pendingCalls.Remove(deckIndex);
            if (State is ElevatorMotionState.Idle or ElevatorMotionState.Closing)
            {
                BeginOpening();
            }

            return true;
        }

        _pendingCalls.Remove(deckIndex);
        TargetDeckIndex = deckIndex;
        Direction = ResolveDirection(deckIndex);
        if (State is ElevatorMotionState.Idle)
        {
            BeginClosing();
        }
        else if (State is ElevatorMotionState.Open)
        {
            BeginClosing();
        }

        return true;
    }

    /// <summary>Открыть двери на текущей остановке (кнопка «открыть»).</summary>
    /// <returns><see langword="true"/>, если двери начали открываться.</returns>
    public bool OpenDoors()
    {
        if (State is ElevatorMotionState.Idle or ElevatorMotionState.Closing)
        {
            TargetDeckIndex = -1;
            BeginOpening();
            return true;
        }

        return false;
    }

    /// <summary>Закрыть двери и стоять (кнопка «закрыть»).</summary>
    /// <returns><see langword="true"/>, если двери начали закрываться.</returns>
    public bool CloseDoors()
    {
        if (State is ElevatorMotionState.Opening or ElevatorMotionState.Open)
        {
            BeginClosing();
            return true;
        }

        return false;
    }

    /// <summary>
    /// Створки встретили препятствие (например, игрок в проёме): снова открываются,
    /// сохраняя выбранную палубу. Кнопка/вызов не теряется, поездка продолжится после освобождения проёма.
    /// </summary>
    /// <returns><see langword="true"/>, если двери были в движении и пошли на открытие.</returns>
    public bool ReopenDoors()
    {
        if (State is ElevatorMotionState.Closing)
        {
            BeginOpening();
            return true;
        }

        return false;
    }

    /// <summary>
    /// Продвигает модель на шаг <paramref name="dt"/>. Один вызов — один игровой кадр/тик.
    /// </summary>
    /// <param name="dt">Шаг времени, секунды (&gt; 0). Некорректные значения игнорируются.</param>
    public void Tick(double dt)
    {
        if (!double.IsFinite(dt) || dt < MinStepSeconds)
        {
            return;
        }

        switch (State)
        {
            case ElevatorMotionState.Opening:
                DoorOpenFraction = Math.Min(1.0, DoorOpenFraction + (dt / Math.Max(MinStepSeconds, Plan.DoorSeconds)));
                if (DoorOpenFraction >= 1.0)
                {
                    DoorOpenFraction = 1.0;
                    State = ElevatorMotionState.Open;
                    _doorHold = Plan.DoorHoldSeconds;
                }

                break;

            case ElevatorMotionState.Open:
                if (TargetDeckIndex >= 0)
                {
                    BeginClosing();
                    break;
                }

                if (_pendingCalls.Count > 0)
                {
                    StartNextCall();
                    if (TargetDeckIndex >= 0)
                    {
                        BeginClosing();
                    }

                    break;
                }

                _doorHold -= dt;
                if (_doorHold <= 0.0)
                {
                    BeginClosing();
                }

                break;

            case ElevatorMotionState.Closing:
                DoorOpenFraction = Math.Max(0.0, DoorOpenFraction - (dt / Math.Max(MinStepSeconds, Plan.DoorSeconds)));
                if (DoorOpenFraction <= 0.0)
                {
                    DoorOpenFraction = 0.0;
                    if (TargetDeckIndex >= 0)
                    {
                        State = ElevatorMotionState.Moving;
                        Direction = ResolveDirection(TargetDeckIndex);
                    }
                    else
                    {
                        State = ElevatorMotionState.Idle;
                        Direction = ElevatorDirection.None;
                        StartNextCall();
                        if (TargetDeckIndex >= 0)
                        {
                            BeginClosing();
                        }
                    }
                }

                break;

            case ElevatorMotionState.Moving:
                TickMoving(dt);
                break;

            default:
                StartNextCall();
                if (TargetDeckIndex >= 0)
                {
                    BeginClosing();
                }

                break;
        }
    }

    /// <summary>
    /// Прогоняет модель до состояния покоя (двери закрыты, вызовов нет) или до лимита времени.
    /// Удобно для тестов «нет застревания» и headless-проверок.
    /// </summary>
    /// <param name="dt">Шаг, секунды.</param>
    /// <param name="maxSeconds">Лимит модельного времени, секунды.</param>
    /// <returns>Истина, если модель дошла до покоя.</returns>
    public bool Settle(double dt = 1.0 / 60.0, double maxSeconds = 300.0)
    {
        int steps = (int)Math.Ceiling(maxSeconds / Math.Max(MinStepSeconds, dt));
        for (int i = 0; i < steps; i++)
        {
            Tick(dt);
            if (State == ElevatorMotionState.Idle && _pendingCalls.Count == 0 && TargetDeckIndex < 0)
            {
                return true;
            }
        }

        return State == ElevatorMotionState.Idle && _pendingCalls.Count == 0 && TargetDeckIndex < 0;
    }

    /// <summary>
    /// Детерминированный снимок состояния (для тестов и сетевой сверки): палуба, высота, двери,
    /// состояние, очередь. Не использует хеш-коды объектов.
    /// </summary>
    /// <returns>Строка снимка с <see cref="System.Globalization.CultureInfo.InvariantCulture"/>.</returns>
    public string Snapshot()
    {
        var builder = new System.Text.StringBuilder(128);
        builder.Append(CurrentDeckIndex).Append('|')
            .Append(CarY.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
            .Append(State).Append('|')
            .Append(DoorOpenFraction.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
            .Append(TargetDeckIndex).Append('|')
            .Append(Direction).Append('|')
            .Append(CompletedTrips).Append('|');
        for (int i = 0; i < _pendingCalls.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(',');
            }

            builder.Append(_pendingCalls[i]);
        }

        return builder.ToString();
    }

    /// <summary>Русская строка статуса для HUD/табло.</summary>
    public string StatusLine
    {
        get
        {
            string deck = CurrentStop.Code;
            return State switch
            {
                ElevatorMotionState.Opening => $"ДВЕРИ ОТКРЫВАЮТСЯ · ПАЛУБА {deck}",
                ElevatorMotionState.Open => $"ДВЕРИ ОТКРЫТЫ · ПАЛУБА {deck}",
                ElevatorMotionState.Closing => $"ДВЕРИ ЗАКРЫВАЮТСЯ · ПАЛУБА {deck}",
                ElevatorMotionState.Moving => $"{DirectionLabel(Direction)} · ПАЛУБА {deck} → {TargetStop?.Code ?? "?"}",
                _ => $"ГОТОВ · ПАЛУБА {deck}",
            };
        }
    }

    private void TickMoving(double dt)
    {
        if (TargetDeckIndex < 0)
        {
            State = ElevatorMotionState.Idle;
            Direction = ElevatorDirection.None;
            return;
        }

        ElevatorDeckStop target = Plan.Decks[TargetDeckIndex];
        double remaining = target.FloorY - CarY;
        if (Math.Abs(remaining) <= 1.0e-9)
        {
            Arrive(target);
            return;
        }

        Direction = remaining > 0.0 ? ElevatorDirection.Up : ElevatorDirection.Down;
        double maxSpeed = Math.Max(0.05, Plan.CarSpeedMetersPerSecond);
        double accel = Math.Max(0.05, Plan.CarAccelerationMetersPerSecondSquared);
        // Тормозной путь: не разгоняемся выше скорости, с которой успеем остановиться у пола.
        double braking = Math.Sqrt(2.0 * accel * Math.Abs(remaining));
        double desired = Math.Min(maxSpeed, braking);
        _speed = MoveToward(_speed, desired, accel * dt);
        double step = Math.Min(Math.Abs(remaining), _speed * dt);
        CarY += remaining > 0.0 ? step : -step;
        TravelSeconds += dt;
        if (step >= Math.Abs(remaining) - 1.0e-9)
        {
            Arrive(target);
        }
    }

    private void Arrive(ElevatorDeckStop target)
    {
        CarY = target.FloorY;
        CurrentDeckIndex = target.DeckIndex;
        TargetDeckIndex = -1;
        _speed = 0.0;
        _pendingCalls.Remove(target.DeckIndex);
        CompletedTrips++;
        BeginOpening();
    }

    private void BeginOpening()
    {
        State = ElevatorMotionState.Opening;
        Direction = ElevatorDirection.None;
        _doorHold = Plan.DoorHoldSeconds;
    }

    private void BeginClosing()
    {
        State = ElevatorMotionState.Closing;
        Direction = TargetDeckIndex >= 0 ? ResolveDirection(TargetDeckIndex) : ElevatorDirection.None;
    }

    private void StartNextCall()
    {
        if (TargetDeckIndex >= 0 || _pendingCalls.Count == 0)
        {
            return;
        }

        TargetDeckIndex = ChooseNextCall();
        Direction = ResolveDirection(TargetDeckIndex);
        if (TargetDeckIndex == CurrentDeckIndex)
        {
            // Вызов «здесь»: не едем, а открываем двери.
            TargetDeckIndex = -1;
            _pendingCalls.Remove(CurrentDeckIndex);
            Direction = ElevatorDirection.None;
            if (State is ElevatorMotionState.Idle or ElevatorMotionState.Closing)
            {
                BeginOpening();
            }

            StartNextCall();
            return;
        }

        if (State == ElevatorMotionState.Open)
        {
            BeginClosing();
        }
    }

    private int ChooseNextCall()
    {
        // Детерминированный «лифтовый» обход: вверх — ближайшая выше, вниз — ближайшая ниже,
        // если в текущем направлении вызовов нет — крайняя в противоположную сторону.
        if (Direction == ElevatorDirection.Up)
        {
            int best = -1;
            for (int i = 0; i < _pendingCalls.Count; i++)
            {
                int call = _pendingCalls[i];
                if (call > CurrentDeckIndex && (best < 0 || call < best))
                {
                    best = call;
                }
            }

            if (best >= 0)
            {
                return best;
            }
        }
        else if (Direction == ElevatorDirection.Down)
        {
            int best = -1;
            for (int i = 0; i < _pendingCalls.Count; i++)
            {
                int call = _pendingCalls[i];
                if (call < CurrentDeckIndex && (best < 0 || call > best))
                {
                    best = call;
                }
            }

            if (best >= 0)
            {
                return best;
            }
        }

        int highest = -1;
        for (int i = 0; i < _pendingCalls.Count; i++)
        {
            if (_pendingCalls[i] > highest)
            {
                highest = _pendingCalls[i];
            }
        }

        return highest;
    }

    private ElevatorDirection ResolveDirection(int deckIndex)
    {
        if (deckIndex > CurrentDeckIndex)
        {
            return ElevatorDirection.Up;
        }

        return deckIndex < CurrentDeckIndex ? ElevatorDirection.Down : ElevatorDirection.None;
    }

    private static double MoveToward(double value, double target, double maxDelta)
    {
        if (value < target)
        {
            return Math.Min(target, value + maxDelta);
        }

        return Math.Max(target, value - maxDelta);
    }

    private static string DirectionLabel(ElevatorDirection direction) => direction switch
    {
        ElevatorDirection.Up => "ВВЕРХ",
        ElevatorDirection.Down => "ВНИЗ",
        _ => "СТОИТ",
    };
}