using DarkSpace.Core.CharacterCreation;
using DarkSpace.Core.Companion;
using DarkSpace.Core.Data;
using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Buffet;
using DarkSpace.Core.Simulation.Start;
using DarkSpace.Core.Utils.Logging;
using Godot;

namespace DarkSpace.Gameplay;

/// <summary>
/// Предрейсовое состояние хаба станции, которое переносится в старт полёта: остаток кредитов
/// после покупок в буфете и накопленный снимок буфета (счётчики и запас «с собой»).
/// </summary>
/// <param name="Credits">Стартовый баланс кредитов для <c>WorldSimulation</c>/<c>GameServer</c>.</param>
/// <param name="Buffet">Снимок буфета для <c>WorldSimulation</c>/<c>GameServer</c> (<c>initialBuffet</c>).</param>
public sealed record PreRunHubState(double Credits, BuffetSnapshot Buffet);

/// <summary>
/// Глобальный контекст игровой сессии, разделяемый между сценами.
/// </summary>
/// <remarks>
/// Простая статическая точка доступа: UI-сцены (меню, обзор вселенной) читают и пишут
/// текущую сессию здесь, не завися от порядка загрузки сцен и без Autoload-синглтона.
/// Не хранит игровые данные сверх необходимого: только сессию и каталог сохранений.
/// </remarks>
public static partial class GameContext
{
    /// <summary>Мировой сид по умолчанию (используется, если сессия ещё не создана).</summary>
    public const ulong DefaultWorldSeed = 0x4F4459414C555441UL; // "ODYALUTA"

    /// <summary>Текущая игровая сессия или <see langword="null"/>, если игра ещё не начата.</summary>
    public static GameSession? Session { get; private set; }

    /// <summary>
    /// План старта последней игры (профессия, режим/песочница, ник, бонусы), восстановленный
    /// при «Продолжить» из <c>SaveGame.StartSetup</c>, или <see langword="null"/> для сети,
    /// сессии по умолчанию и старых сейвов без блока старта.
    /// </summary>
    public static NewGameStartPlan? CurrentStartPlan { get; private set; }

    /// <summary>
    /// Запрошенный главным меню план бесшовного старта смены (док станции + 3D-хаб поверх полёта),
    /// который забирает первая же сцена мира. <see langword="null"/> — обычный старт в полёте.
    /// </summary>
    /// <remarks>
    /// Заменяет прежнюю отдельную сцену хаба в меню: «Новая игра» и одиночное «Продолжить»
    /// открывают сразу полётную сцену, где смена начинается в доке станции (AGENT.md §3.2).
    /// </remarks>
    public static RunStartPlan? PendingStartPlan { get; private set; }

    /// <summary>Каталог сохранений (в слое движка — путь к <c>user://saves</c>).</summary>
    public static string SaveDirectory { get; set; } = string.Empty;

    private static BarLedger _hubBar = new();

    private static readonly object StartProfileLock = new();
    private static StartProfile? _startProfile;

    /// <summary>
    /// Состояние редкого компаньона «Фанат Архитектора» в рамках текущей сессии:
    /// переживает переход «хаб станции → полёт → доковый хаб», сбрасывается в
    /// <see cref="StartNew"/> и <see cref="Reset"/>.
    /// </summary>
    public static FanCompanionState FanCompanion { get; private set; } = new();

    /// <summary>
    /// Предрейсовый кошелёк хаба станции: стартует с <see cref="WorldSimulation.StartingCredits"/> (1000)
    /// и уменьшается при покупках в буфете до старта полёта. Сбрасывается в <see cref="StartNew"/> и <see cref="Reset"/>.
    /// </summary>
    public static double HubCredits { get; private set; } = WorldSimulation.StartingCredits;

    /// <summary>Накопленный снимок буфета предрейсового хаба (счётчики и личный запас «с собой»).</summary>
    public static BuffetSnapshot HubBuffet => _hubBar.Capture();

    /// <summary>
    /// Покупает позицию буфета в предрейсовом хабе: проверяет меню/режим/кредиты через
    /// <see cref="BarOrderRules.Evaluate"/>, списывает кредиты из <see cref="HubCredits"/> и пишет счётчики.
    /// </summary>
    /// <param name="itemId">Стабильный id позиции меню (<see cref="BarMenu"/>).</param>
    /// <param name="takeaway"><see langword="true"/> — «с собой», <see langword="false"/> — «здесь».</param>
    /// <returns>Итог с кодом и готовой репликой бармена; при отказе кошелёк и счётчики не меняются.</returns>
    public static BarOrderOutcome TryBuyHubBuffet(int itemId, bool takeaway)
    {
        BarOrderOutcome outcome = BarOrderRules.Evaluate(itemId, takeaway, HubCredits);
        if (!outcome.Success || outcome.Item is null)
        {
            return outcome;
        }

        HubCredits -= outcome.PriceCredits;
        if (Math.Abs(HubCredits) < 1e-9)
        {
            HubCredits = 0.0;
        }

        _hubBar.Record(outcome.Item, takeaway);
        return outcome;
    }

    /// <summary>Сбрасывает предрейсовый кошелёк и счётчики буфета к стартовым значениям (новая игра/выход в меню).</summary>
    public static void ResetHubBuffet()
    {
        _hubBar = new BarLedger();
        HubCredits = WorldSimulation.StartingCredits;
    }

    /// <summary>
    /// Начисляет кредиты в предрейсовый кошелёк хаба (награда за научные исследования, найденные
    /// данные и продажу материалов до старта рейса). Неотрицательные конечные суммы прибавляются
    /// к <see cref="HubCredits"/>; остальные игнорируются, чтобы награда не ломала баланс.
    /// </summary>
    /// <param name="amount">Сумма кредитов; ноль/отрицательное/NaN/бесконечность игнорируются.</param>
    public static void AddHubCredits(double amount)
    {
        if (!double.IsFinite(amount) || amount <= 0.0)
        {
            return;
        }

        HubCredits += amount;
    }

    /// <summary>Возвращает предрейсовое состояние хаба для старта полёта, не сбрасывая его.</summary>
    public static PreRunHubState PeekHubStateForFlight() => new(HubCredits + QuestRewards.Credits, _hubBar.Capture());

    /// <summary>
    /// Возвращает предрейсовое состояние хаба для старта полёта и сразу сбрасывает кошелёк/буфет,
    /// чтобы покупки не применились повторно в следующем старте или после «Продолжить».
    /// </summary>
    public static PreRunHubState ConsumeHubStateForFlight()
    {
        PreRunHubState state = new(HubCredits + QuestRewards.TakeCredits(), _hubBar.Capture());
        ResetHubBuffet();
        return state;
    }

    /// <summary>
    /// Абсолютный <c>OfferIndex</c> контракта, принятого в 3D-хабе станции до старта полётной сцены,
    /// либо <see langword="null"/>, если контракт не выбран. Сбрасывается при <see cref="StartNew"/>,
    /// <see cref="Reset"/> и при чтении через <see cref="ConsumePendingMissionOffer"/>.
    /// </summary>
    public static int? PendingMissionOfferIndex { get; private set; }

    /// <summary>
    /// Запоминает (или очищает) контракт, принятый в хабе станции перед стартом полёта.
    /// </summary>
    /// <param name="offerIndex">Абсолютный индекс предложения с доски системы станции или <see langword="null"/>.</param>
    public static void SetPendingMissionOffer(int? offerIndex)
    {
        PendingMissionOfferIndex = offerIndex;
    }

    /// <summary>
    /// Возвращает сохранённый индекс контракта из хаба и сразу очищает его, чтобы контракт
    /// не перенёсся в следующую смену или в «Продолжить».
    /// </summary>
    /// <returns>Абсолютный <c>OfferIndex</c> или <see langword="null"/>.</returns>
    public static int? ConsumePendingMissionOffer()
    {
        int? value = PendingMissionOfferIndex;
        PendingMissionOfferIndex = null;
        return value;
    }

    /// <summary>
    /// Запрашивает бесшовный старт смены: главное меню открывает полётную сцену, а мир
    /// начинается в доке станции с 3D-хабом поверх той же сцены (без интро-карточки и шторки).
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной новой/продолжаемой сессии.</param>
    public static void RequestSeamlessStart(ulong worldSeed)
    {
        // Индекс стартовой системы берём из общего кэша профиля старта (тем же путём, что полёт),
        // чтобы не генерировать стартовый район второй раз на кнопке «Новая игра».
        RunStartPlan plan = RunStartPlan.Seamless(worldSeed, FindFirstStationSystemIndex(worldSeed));
        PendingStartPlan = plan;
        Log.Info(
            "GameContext",
            $"Запрошен бесшовный старт смены: док станции «{plan.StationName}», система {plan.SystemIndex}, планета {plan.PlanetType}.");
    }

    /// <summary>
    /// Забирает запрошенный план старта (однократно): полётная сцена применяет его на тике 0
    /// и сбрасывает, чтобы станция/док не открывались повторно.
    /// </summary>
    /// <returns>План старта или <see langword="null"/>, если запроса не было.</returns>
    public static RunStartPlan? ConsumeStartPlan()
    {
        RunStartPlan? plan = PendingStartPlan;
        PendingStartPlan = null;
        return plan;
    }

    /// <summary>
    /// Находит индекс стартовой системы галактики 0 — той же, с которой стартует
    /// <c>SystemFlightView</c> и хаб «Новой игры». Детерминирован от мирового сида:
    /// выбор идёт по <see cref="StartingSystemSelector"/> (приоритет — обжитой умеренный мир
    /// в стартовом районе, см. <see cref="StarterNeighborhood"/>).
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <returns>Индекс системы (0, если стартовый профиль не удалось построить).</returns>
    public static int FindFirstStationSystemIndex(ulong worldSeed)
    {
        try
        {
            return GetStartProfile(worldSeed).SystemIndex;
        }
        catch (Exception ex)
        {
            Log.Warning("GameContext", $"Не удалось найти систему со станцией: {ex.Message}");
        }

        return 0;
    }

    /// <summary>
    /// Возвращает (и кеширует) профиль старта: систему, планету у хаба, биом, развитие и опасность.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <returns>Детерминированный профиль старта.</returns>
    public static StartProfile GetStartProfile(ulong worldSeed)
    {
        lock (StartProfileLock)
        {
            if (_startProfile is null || _startProfile.WorldSeed != worldSeed)
            {
                _startProfile = StartingSystemSelector.Select(worldSeed);
            }

            return _startProfile;
        }
    }

    /// <summary>
    /// Короткая сводка старта для HUD (биом, развитие, опасность) или пустая строка,
    /// если сессия ещё не создана.
    /// </summary>
    public static string StartProfileSummary =>
        Session is null ? string.Empty : GetStartProfile(Session.WorldSeed).Summary;

    /// <summary>
    /// Гарантирует, что каталог сохранений задан, даже если сцена запущена напрямую
    /// (без прохода через главное меню). Использует путь Godot <c>user://saves</c>.
    /// </summary>
    public static void EnsureSaveDirectory()
    {
        if (string.IsNullOrEmpty(SaveDirectory))
        {
            SaveDirectory = ProjectSettings.GlobalizePath("user://saves");
        }
    }

    /// <summary>
    /// Создаёт новую сессию с заданным мировым сидом без выбора профессии/режима
    /// (внутренние вызовы, сеть, сессия по умолчанию). Одиночное «Продолжить» использует
    /// <see cref="ContinueOffline"/>, который восстанавливает режим старта из сейва.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <returns>Созданная сессия.</returns>
    public static GameSession StartNew(ulong worldSeed) => StartNewWithSetup(worldSeed, setup: null);

    /// <summary>
    /// Создаёт новую сессию с заданным мировым сидом и выбором экрана создания персонажа:
    /// профессия, режим (дефолт/креатив-песочница), ник и бонусы применяются через
    /// <see cref="CharacterCreationService.BuildStartPlan"/>.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="setup">Настройки новой игры; <see langword="null"/> — обычная сессия без плана.</param>
    /// <returns>Созданная сессия.</returns>
    public static GameSession StartNewWithSetup(ulong worldSeed, NewGameSetup? setup)
    {
        NewGameStartPlan? plan = setup is null ? null : CharacterCreationService.BuildStartPlan(setup, worldSeed);
        return BeginSession(worldSeed, plan);
    }

    /// <summary>
    /// Создаёт новую сессию с готовым планом старта. Используется «Продолжить», когда режим
    /// (креатив/песочница) восстанавливается из сохранения (<see cref="StartSetupPersistence"/>).
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="plan">Восстановленный план старта или <see langword="null"/> для обычной игры.</param>
    /// <returns>Созданная сессия.</returns>
    public static GameSession StartNewWithPlan(ulong worldSeed, NewGameStartPlan? plan)
        => BeginSession(worldSeed, plan);

    /// <summary>
    /// Общий старт сессии: сбрасывает предрейсовое состояние хаба и применяет план старта
    /// (новая игра или восстановленный из сейва режим).
    /// </summary>
    private static GameSession BeginSession(ulong worldSeed, NewGameStartPlan? plan)
    {
        EnsureSaveDirectory();
        PendingMissionOfferIndex = null;
        ResetHubBuffet();
        ResetQuestRewards();
        FanCompanion = new FanCompanionState();
        CurrentStartPlan = plan;
        Session = new GameSession(worldSeed, SaveDirectory, SaveBackupManager.DefaultMaxBackups, plan?.Setup, plan);
        if (plan is null)
        {
            Log.Info("GameContext", $"Новая сессия. Мировой сид: 0x{worldSeed:X16}.");
        }
        else
        {
            Log.Info(
                "GameContext",
                $"Новая сессия. Мировой сид: 0x{worldSeed:X16}. Игрок «{plan.PlayerName}», профессия {plan.Setup.ProfessionInfo.DisplayName}, режим {plan.Setup.ModeInfo.Title}, сложность {plan.Setup.DifficultyInfo.Title} (в планах).");
            if (plan.IsSandbox)
            {
                Log.Info(
                    "GameContext",
                    $"Песочница включена: сессия {plan.Sandbox.SessionId}, слоты {plan.SaveSlotPrefix}*, достижения не учитываются.");
            }
        }

        return Session;
    }

    /// <summary>
    /// Возвращает пилота на станцию с сохранённым кошельком и снаряжением для следующего рейса.
    /// Восстанавливает и режим старта: креатив/песочница из <c>SaveGame.StartSetup</c> снова
    /// включает права песочницы, изоляцию прогресса и креативную навигацию.
    /// </summary>
    /// <param name="save">Локальное сохранение, проверенное при загрузке.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="save"/> равен <see langword="null"/>.</exception>
    public static void ContinueOffline(SaveGame save)
    {
        ArgumentNullException.ThrowIfNull(save);
        NewGameStartPlan? plan = StartSetupPersistence.RestorePlan(save.StartSetup, save.World.WorldSeed);
        GameSession session = StartNewWithPlan(save.World.WorldSeed, plan);
        session.RestoreProgress(save);
        HubCredits = save.Player.Credits;
        if (plan is not null)
        {
            Log.Info(
                "GameContext",
                $"Продолжение: режим {plan.Setup.ModeInfo.Title}, песочница {(plan.IsSandbox ? "включена" : "выключена")}.");
        }
    }

    /// <summary>Возвращает текущую сессию, создавая её с сидом по умолчанию при необходимости.</summary>
    public static GameSession GetOrCreate()
        => Session ?? StartNew(DefaultWorldSeed);

    /// <summary>Генерирует галактику в текущей сессии по индексу.</summary>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    public static GalaxyData GetGalaxy(int galaxyIndex)
        => GetOrCreate().GetGalaxy(galaxyIndex);

    /// <summary>Сбрасывает сессию (например, при выходе в главное меню с опцией «начать заново»).</summary>
    public static void Reset()
    {
        Session = null;
        CurrentStartPlan = null;
        PendingStartPlan = null;
        PendingMissionOfferIndex = null;
        ResetHubBuffet();
        ResetQuestRewards();
        FanCompanion = new FanCompanionState();
    }
}
