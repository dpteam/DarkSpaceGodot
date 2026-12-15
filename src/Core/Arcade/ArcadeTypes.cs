using System;
using DarkSpace.Core.Minigames;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Arcade;

/// <summary>Фаза жизни сетевого аркадного стола в буфете «Усталый штурман».</summary>
public enum ArcadeTablePhase
{
    /// <summary>Ожидание игроков: места занимаются, идёт готовность, хост может начать матч.</summary>
    Waiting = 0,

    /// <summary>Матч идёт: хост-авторитетно принимает вводы и рассылает состояние.</summary>
    Playing = 1,

    /// <summary>Матч завершён: показан результат, игроки могут проголосовать за реванш.</summary>
    Finished = 2,

    /// <summary>Стол закрыт хостом (или все места освободились); запись нужно удалить.</summary>
    Closed = 3,
}

/// <summary>Действие ввода игрока за сетевым аркадным столом (поле <c>action</c> сообщения <c>arcade_input</c>).</summary>
public enum ArcadeInputAction
{
    /// <summary>Поворот змейки вверх (в «Змейке»).</summary>
    Up = 1,

    /// <summary>Поворот змейки вниз (в «Змейке»).</summary>
    Down = 2,

    /// <summary>Поворот змейки влево (в «Змейке»).</summary>
    Left = 3,

    /// <summary>Поворот змейки вправо (в «Змейке»).</summary>
    Right = 4,

    /// <summary>Бросок дротика: <c>value</c> — угол прицела, <c>value2</c> — сила 0..1.</summary>
    ThrowDart = 5,

    /// <summary>«Взять карту» в «Очке 21» (только в свой ход).</summary>
    CardsHit = 6,

    /// <summary>«Хватит» в «Очке 21» (только в свой ход).</summary>
    CardsStand = 7,

    /// <summary>Увеличить ставку следующего раунда «Очка 21» (в окне ставок).</summary>
    CardsBetUp = 8,

    /// <summary>Уменьшить ставку следующего раунда «Очка 21» (в окне ставок).</summary>
    CardsBetDown = 9,

    /// <summary>Установить готовность в лобби стола: <c>value</c> ≥ 0.5 — готов, иначе не готов.</summary>
    Ready = 10,

    /// <summary>Подтвердить ставку и начать следующий раунд «Очка 21» (в окне ставок).</summary>
    CardsDeal = 11,
}

/// <summary>Результат операции над сетевым аркадным столом (успех/код ошибки/идентификатор стола).</summary>
public sealed class ArcadeActionResult
{
    private ArcadeActionResult(bool ok, string error, string tableId)
    {
        Ok = ok;
        Error = error;
        TableId = tableId;
    }

    /// <summary>Операция выполнена.</summary>
    public bool Ok { get; }

    /// <summary>Код ошибки (пусто при успехе): <c>arcade_not_found</c>, <c>arcade_full</c> и т. п.</summary>
    public string Error { get; }

    /// <summary>Идентификатор стола (для успешного создания/входа; иначе пустая строка).</summary>
    public string TableId { get; }

    /// <summary>Создаёт успешный результат.</summary>
    /// <param name="tableId">Идентификатор стола (если применимо).</param>
    /// <returns>Результат <c>Ok = true</c>.</returns>
    public static ArcadeActionResult Success(string tableId = "") => new(true, string.Empty, tableId);

    /// <summary>Создаёт результат-ошибку.</summary>
    /// <param name="error">Код ошибки.</param>
    /// <returns>Результат <c>Ok = false</c>.</returns>
    public static ArcadeActionResult Fail(string error) => new(false, error, string.Empty);
}

/// <summary>Коды ошибок сетевых аркадных столов (для сообщений <c>error</c> и русских подсказок).</summary>
public static class ArcadeErrors
{
    /// <summary>Стол не найден.</summary>
    public const string NotFound = "arcade_not_found";

    /// <summary>Все места (или наблюдательские слоты) заняты.</summary>
    public const string Full = "arcade_full";

    /// <summary>Действие запрещено для этого игрока (не за столом, не хост и т. п.).</summary>
    public const string Forbidden = "arcade_forbidden";

    /// <summary>Действие недоступно в текущей фазе стола.</summary>
    public const string WrongPhase = "arcade_wrong_phase";

    /// <summary>Не все игроки готовы или мест меньше двух.</summary>
    public const string NotReady = "arcade_not_ready";

    /// <summary>Ход принадлежит другому игроку.</summary>
    public const string NotYourTurn = "arcade_not_your_turn";

    /// <summary>Слишком частый ввод (троттлинг на игрока).</summary>
    public const string Throttled = "arcade_throttled";

    /// <summary>Некорректные параметры ввода.</summary>
    public const string Invalid = "arcade_invalid";

    /// <summary>Достигнут лимит одновременно открытых столов.</summary>
    public const string Limit = "arcade_limit";

    /// <summary>Игрок уже находится за другим столом.</summary>
    public const string Busy = "arcade_busy";

    /// <summary>Для реванша или старта не хватает игроков (нужно минимум два).</summary>
    public const string NotEnoughPlayers = "arcade_not_enough_players";

    /// <summary>Стол уже существует (при явном идентификаторе).</summary>
    public const string Exists = "arcade_exists";
}

/// <summary>
/// Лимиты, тайминги и детерминированные правила мультиплеерных аркадных столов.
/// </summary>
/// <remarks>
/// Всё время матчей считается целыми тиками хоста (50 мс на аркадный тик, 1/3 шага
/// фиксированной симуляции 60 Гц) — без <c>DateTime</c> и <c>System.Random</c>.
/// Сид матча детерминированно выводится из <c>(worldSeed, roomCode, tableId, matchIndex)</c>.
/// </remarks>
public static class ArcadeTableRules
{
    /// <summary>Минимум игроков за столом для старта матча.</summary>
    public const int MinSeats = 2;

    /// <summary>Максимум игровых мест за столом.</summary>
    public const int MaxSeats = 4;

    /// <summary>Максимум одновременно существующих столов на хосте.</summary>
    public const int MaxTables = 16;

    /// <summary>Максимум наблюдателей за одним столом.</summary>
    public const int MaxObservers = 8;

    /// <summary>Максимальная длина идентификатора стола.</summary>
    public const int MaxTableIdLength = 24;

    /// <summary>Длительность одного аркадного тика хоста, миллисекунды.</summary>
    public const int ArcadeTickMs = 50;

    /// <summary>Сколько фиксированных тиков симуляции (1/60 с) приходится на один аркадный тик.</summary>
    public const int HostTicksPerArcadeTick = 3;

    /// <summary>Минимальный интервал между принятыми вводами одного игрока, миллисекунды.</summary>
    public const int InputThrottleMs = 20;

    /// <summary>Таймаут хода в «Дартсе» и «Очке 21», миллисекунды (30 с).</summary>
    public const int TurnTimeoutMs = 30_000;

    /// <summary>Таймаут окна ставок «Очка 21», миллисекунды (15 с).</summary>
    public const int BettingTimeoutMs = 15_000;

    /// <summary>Максимальная длительность матча «Змейки», миллисекунды (90 с).</summary>
    public const int SnakeMatchTimeoutMs = 90_000;

    /// <summary>Периодичность рассылки состояния «Змейки» без изменений, миллисекунды.</summary>
    public const int SnakeStatePeriodMs = 200;

    /// <summary>Число раундов матча «Дартса» (в каждом раунде каждый делает ход из 3 дротиков).</summary>
    public const int DartsRounds = 3;

    /// <summary>Число раундов матча «Очка 21» (в каждом раунде у каждого игрока своя рука против дилера).</summary>
    public const int CardsRounds = 3;

    /// <summary>Сколько яблок даёт очко в «Змейке» (совпадает с соло-правилами).</summary>
    public const int SnakeScorePerFood = SnakeRules.FoodScore;

    /// <summary>Проверяет, является ли вид игры допустимым для сетевого стола.</summary>
    /// <param name="kind">Вид игры.</param>
    /// <returns><see langword="true"/>, если значение определено.</returns>
    public static bool IsValidKind(ArcadeGameKind kind) => kind is ArcadeGameKind.Snake or ArcadeGameKind.Darts or ArcadeGameKind.Cards;

    /// <summary>Сетевое имя вида игры (<c>snake</c>, <c>darts</c>, <c>cards</c>).</summary>
    /// <param name="kind">Вид игры.</param>
    /// <returns>Строковое имя для JSON.</returns>
    public static string KindToWire(ArcadeGameKind kind) => kind switch
    {
        ArcadeGameKind.Snake => "snake",
        ArcadeGameKind.Darts => "darts",
        ArcadeGameKind.Cards => "cards",
        _ => "unknown",
    };

    /// <summary>Разбирает сетевое имя вида игры (без учёта регистра и пробелов).</summary>
    /// <param name="wire">Строка из JSON.</param>
    /// <param name="kind">Разобранный вид игры.</param>
    /// <returns><see langword="true"/>, если имя известно.</returns>
    public static bool TryParseKind(string? wire, out ArcadeGameKind kind)
    {
        kind = default;
        if (string.IsNullOrWhiteSpace(wire))
        {
            return false;
        }

        switch (wire.Trim().ToLowerInvariant())
        {
            case "snake":
                kind = ArcadeGameKind.Snake;
                return true;
            case "darts":
                kind = ArcadeGameKind.Darts;
                return true;
            case "cards":
                kind = ArcadeGameKind.Cards;
                return true;
            default:
                return false;
        }
    }

    /// <summary>Русское название вида игры для панели и приглашений в чат.</summary>
    /// <param name="kind">Вид игры.</param>
    /// <returns>Название.</returns>
    public static string KindTitle(ArcadeGameKind kind) => kind switch
    {
        ArcadeGameKind.Snake => "Змейка на Archi-16",
        ArcadeGameKind.Darts => "Дартс колобка",
        ArcadeGameKind.Cards => "Очко 21",
        _ => "Аркада",
    };

    /// <summary>Нормализует идентификатор стола: обрезает пробелы, верхний регистр, только A-Z, 0-9, '_' и '-'.</summary>
    /// <param name="raw">Сырой идентификатор.</param>
    /// <returns>Нормализованный идентификатор (возможно, пустой).</returns>
    public static string NormalizeTableId(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        string trimmed = raw.Trim().ToUpperInvariant();
        if (trimmed.Length > MaxTableIdLength)
        {
            trimmed = trimmed[..MaxTableIdLength];
        }

        var chars = new char[trimmed.Length];
        int count = 0;
        foreach (char c in trimmed)
        {
            bool allowed = (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-';
            if (allowed)
            {
                chars[count++] = c;
            }
        }

        return new string(chars, 0, count);
    }

    /// <summary>Проверяет, что идентификатор стола непуст и состоит из допустимых символов.</summary>
    /// <param name="tableId">Идентификатор.</param>
    /// <returns><see langword="true"/>, если идентификатор валиден.</returns>
    public static bool IsValidTableId(string? tableId)
    {
        if (string.IsNullOrEmpty(tableId) || tableId.Length > MaxTableIdLength)
        {
            return false;
        }

        foreach (char c in tableId)
        {
            bool allowed = (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-';
            if (!allowed)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Выводит детерминированный сид матча из мирового сида, кода комнаты, идентификатора стола
    /// и номера матча (реванши увеличивают номер). Не зависит от времени и культуры.
    /// </summary>
    /// <param name="worldSeed">Мировой сид комнаты.</param>
    /// <param name="roomCode">Код комнаты (может быть пустым в direct-режиме).</param>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <param name="matchIndex">Номер матча за столом (0 — первый, 1 — первый реванш, …).</param>
    /// <returns>Детерминированный 64-битный сид.</returns>
    public static ulong ComputeMatchSeed(ulong worldSeed, string? roomCode, string? tableId, int matchIndex)
    {
        string code = string.IsNullOrWhiteSpace(roomCode) ? string.Empty : roomCode.Trim().ToUpperInvariant();
        string table = NormalizeTableId(tableId);
        ulong tableHash = SeedHelper.Combine(SeedHelper.FromString(code), SeedHelper.FromString(table));
        ulong indexed = SeedHelper.Combine(tableHash, unchecked((ulong)Math.Max(0, matchIndex)));
        return SeedHelper.Combine(worldSeed, "arcade-mp", indexed);
    }

    /// <summary>Максимальное число мест, зажатое в диапазон <see cref="MinSeats"/>..<see cref="MaxSeats"/>.</summary>
    /// <param name="maxSeats">Запрошенное число мест.</param>
    /// <returns>Допустимое число мест.</returns>
    public static int ClampMaxSeats(int maxSeats) => Math.Clamp(maxSeats, MinSeats, MaxSeats);

    /// <summary>Проверяет, прошёл ли интервал троттлинга ввода.</summary>
    /// <param name="lastInputMs">Время последнего принятого ввода (мс хоста).</param>
    /// <param name="nowMs">Текущее время хоста (мс).</param>
    /// <returns><see langword="true"/>, если ввод можно принять.</returns>
    public static bool IsInputThrottleElapsed(int lastInputMs, int nowMs)
        => lastInputMs <= int.MinValue / 2 || nowMs - lastInputMs >= InputThrottleMs;
}
