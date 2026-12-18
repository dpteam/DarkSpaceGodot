using System;
using System.Collections.Generic;
using DarkSpace.Core.Arcade;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Social.DrawingBoard;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

namespace DarkSpace.Core.Network.Net;

/// <summary>Строковые значения поля <c>type</c> замороженного JSON-контракта.</summary>
public static class NetMessageTypes
{
    /// <summary>Клиент → хост: приветствие и запрос слота.</summary>
    public const string Hello = "hello";

    /// <summary>Хост → клиент: назначенные PlayerId/слот и параметры мира.</summary>
    public const string Welcome = "welcome";

    /// <summary>Хост → клиенты: состояние лобби/ростера.</summary>
    public const string Lobby = "lobby";

    /// <summary>Клиент → хост: готовность в лобби.</summary>
    public const string Ready = "ready";

    /// <summary>Клиент → хост: выбор роли.</summary>
    public const string Role = "role";

    /// <summary>Хост → клиенты: старт симуляции.</summary>
    public const string Start = "start";

    /// <summary>Клиент → хост: игровая команда (JSON внутри строки).</summary>
    public const string Command = "command";

    /// <summary>Хост → клиенты: снимок мира (JSON внутри строки).</summary>
    public const string Snapshot = "snapshot";

    /// <summary>Чат (клиент → хост и хост → клиенты).</summary>
    public const string Chat = "chat";

    /// <summary>Пинг-маркер экипажа (клиент → хост и хост → клиенты).</summary>
    public const string PingMarker = "ping_marker";

    /// <summary>Кооп-присутствие игрока в хабе станции (клиент → хост и хост → всем).</summary>
    public const string HubPresence = "hub_presence";

    /// <summary>Клиент → хост: создать аркадный стол в буфете (только хост комнаты).</summary>
    public const string ArcadeCreate = "arcade_create";

    /// <summary>Клиент → хост: занять место или стать наблюдателем за аркадным столом.</summary>
    public const string ArcadeJoin = "arcade_join";

    /// <summary>Клиент → хост: покинуть аркадный стол.</summary>
    public const string ArcadeLeave = "arcade_leave";

    /// <summary>Клиент → хост: игровой ввод/готовность за аркадным столом.</summary>
    public const string ArcadeInput = "arcade_input";

    /// <summary>Клиент → хост: запрос реванша после завершённого матча.</summary>
    public const string ArcadeRematch = "arcade_rematch";

    /// <summary>Хост → всем: хост-авторитетное состояние аркадного стола.</summary>
    public const string ArcadeState = "arcade_state";

    /// <summary>Хост → всем: итог завершённого аркадного матча.</summary>
    public const string ArcadeResult = "arcade_result";

    /// <summary>Клиент → хост: действие над стенной доской буфета (мазок/очистка/отмена).</summary>
    public const string DrawingBoardSubmit = "drawing_board_submit";

    /// <summary>Хост → всем: хост-авторитетный снимок стенной доски буфета.</summary>
    public const string DrawingBoardState = "drawing_board_state";

    /// <summary>Клиент → хост: запрос текущего снимка стенной доски (панель открылась позже старта).</summary>
    public const string DrawingBoardRequest = "drawing_board_request";

    /// <summary>Запрос RTT.</summary>
    public const string Ping = "ping";

    /// <summary>Ответ RTT.</summary>
    public const string Pong = "pong";

    /// <summary>Ошибка протокола/команды.</summary>
    public const string Error = "error";

    /// <summary>Хост закрывает комнату.</summary>
    public const string HostClosed = "host_closed";

    /// <summary>Отказ после <c>hello</c>.</summary>
    public const string Reject = "reject";

    /// <summary>Хост → relay: регистрация комнаты.</summary>
    public const string RelayRegister = "relay_register";

    /// <summary>Relay → хост: регистрация принята.</summary>
    public const string RelayRegistered = "relay_registered";

    /// <summary>Клиент → relay: вход в комнату.</summary>
    public const string RelayJoin = "relay_join";

    /// <summary>Relay → клиент: вход принят.</summary>
    public const string RelayJoined = "relay_joined";

    /// <summary>Relay → хост: клиент подключился/отключился.</summary>
    public const string RelayPeer = "relay_peer";

    /// <summary>Relay → хост: кадр от клиента.</summary>
    public const string RelayFromClient = "relay_from_client";

    /// <summary>Хост → relay: кадр клиенту.</summary>
    public const string RelayToClient = "relay_to_client";

    /// <summary>Relay → хост/клиент: ошибка регистрации/входа.</summary>
    public const string RelayError = "relay_error";
}

/// <summary>Базовый класс JSON-сообщения протокола (поле <c>type</c>).</summary>
public abstract class NetMessage
{
    /// <summary>Создаёт сообщение с фиксированным строковым типом.</summary>
    /// <param name="type">Значение поля <c>type</c>.</param>
    protected NetMessage(string type)
    {
        Type = type;
    }

    /// <summary>Конструктор для десериализации.</summary>
    protected NetMessage()
    {
        Type = string.Empty;
    }

    /// <summary>Строковый дискриминатор сообщения (поле <c>type</c>).</summary>
    [JsonProperty("type", Order = -100)]
    public string Type { get; protected init; }
}

/// <summary>Сообщение <c>hello</c>: первый кадр клиента после подключения/входа через relay.</summary>
public sealed class HelloMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public HelloMessage() : base(NetMessageTypes.Hello)
    {
    }

    /// <summary>Создаёт сообщение <c>hello</c>.</summary>
    /// <param name="version">Версия протокола (должна быть 1).</param>
    /// <param name="playerName">Желаемое имя игрока.</param>
    /// <param name="roomCode">Код комнаты (в direct-режиме информационный).</param>
    public HelloMessage(int version, string playerName, string roomCode) : base(NetMessageTypes.Hello)
    {
        Version = version;
        PlayerName = playerName;
        RoomCode = roomCode;
    }

    /// <summary>Версия протокола.</summary>
    public int Version { get; init; }

    /// <summary>Желаемое имя игрока.</summary>
    public string PlayerName { get; init; } = string.Empty;

    /// <summary>Код комнаты.</summary>
    public string RoomCode { get; init; } = string.Empty;
}

/// <summary>Сообщение <c>welcome</c>: хост назначает клиенту PlayerId/слот и сообщает параметры мира.</summary>
public sealed class WelcomeMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public WelcomeMessage() : base(NetMessageTypes.Welcome)
    {
    }

    /// <summary>Создаёт сообщение <c>welcome</c>.</summary>
    /// <param name="playerId">Назначенный PlayerId (2..4).</param>
    /// <param name="slot">Назначенный слот (1..3).</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="runIndex">Номер смены.</param>
    /// <param name="maxPlayers">Максимум игроков в комнате.</param>
    /// <param name="hostName">Имя хоста.</param>
    public WelcomeMessage(int playerId, int slot, ulong worldSeed, int runIndex, int maxPlayers, string hostName)
        : base(NetMessageTypes.Welcome)
    {
        PlayerId = playerId;
        Slot = slot;
        WorldSeed = worldSeed;
        RunIndex = runIndex;
        MaxPlayers = maxPlayers;
        HostName = hostName;
    }

    /// <summary>Назначенный PlayerId (2..4).</summary>
    public int PlayerId { get; init; }

    /// <summary>Назначенный слот (1..3).</summary>
    public int Slot { get; init; }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Номер смены.</summary>
    public int RunIndex { get; init; }

    /// <summary>Максимум игроков в комнате.</summary>
    public int MaxPlayers { get; init; }

    /// <summary>Имя хоста.</summary>
    public string HostName { get; init; } = string.Empty;
}

/// <summary>Запись игрока в сообщении <c>lobby</c>.</summary>
public sealed class LobbyPlayerDto
{
    /// <summary>PlayerId (1 — хост, 2..4 — клиенты).</summary>
    public int PlayerId { get; init; }

    /// <summary>Слот (0 — хост, 1..3 — клиенты).</summary>
    public int Slot { get; init; }

    /// <summary>Отображаемое имя.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Роль: <c>pilot</c>, <c>navigator</c>, <c>quartermaster</c> или <c>crew</c>.</summary>
    public string Role { get; init; } = NetRoleParserWire.Crew;

    /// <summary>Готовность в лобби.</summary>
    public bool Ready { get; init; }

    /// <summary>Является ли игрок хостом.</summary>
    public bool IsHost { get; init; }

    /// <summary>Последний измеренный пинг в миллисекундах (0 — ещё не измерен).</summary>
    public int PingMs { get; init; }
}

/// <summary>Сообщение <c>lobby</c>: полный снимок ростера и фазы комнаты.</summary>
public sealed class LobbyMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public LobbyMessage() : base(NetMessageTypes.Lobby)
    {
    }

    /// <summary>Создаёт сообщение <c>lobby</c>.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="runIndex">Номер смены.</param>
    /// <param name="status">Фаза: <c>lobby</c> или <c>playing</c>.</param>
    /// <param name="players">Список игроков (хост первым).</param>
    /// <param name="maxPlayers">Максимум игроков.</param>
    /// <param name="freeAccess">Включён ли свободный доступ клиентов к командам корабля.</param>
    public LobbyMessage(
        ulong worldSeed,
        int runIndex,
        string status,
        List<LobbyPlayerDto> players,
        int maxPlayers,
        bool freeAccess = false) : base(NetMessageTypes.Lobby)
    {
        WorldSeed = worldSeed;
        RunIndex = runIndex;
        Status = status;
        Players = players;
        MaxPlayers = maxPlayers;
        FreeAccess = freeAccess;
    }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Номер смены.</summary>
    public int RunIndex { get; init; }

    /// <summary>Фаза комнаты: <c>lobby</c> или <c>playing</c>.</summary>
    public string Status { get; init; } = "lobby";

    /// <summary>Игроки комнаты (хост первым, затем по возрастанию слота).</summary>
    public List<LobbyPlayerDto> Players { get; init; } = new();

    /// <summary>Максимум игроков.</summary>
    public int MaxPlayers { get; init; }

    /// <summary>
    /// Включён ли «Свободный доступ» хоста (любые команды клиентов, кроме host-only).
    /// Отсутствует в сообщениях старых хостов — тогда <see langword="false"/>.
    /// </summary>
    public bool FreeAccess { get; init; }
}

/// <summary>Сообщение <c>ready</c>: клиент меняет готовность в лобби.</summary>
public sealed class ReadyMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public ReadyMessage() : base(NetMessageTypes.Ready)
    {
    }

    /// <summary>Создаёт сообщение <c>ready</c>.</summary>
    /// <param name="ready">Готовность.</param>
    public ReadyMessage(bool ready) : base(NetMessageTypes.Ready)
    {
        Ready = ready;
    }

    /// <summary>Готовность.</summary>
    public bool Ready { get; init; }
}

/// <summary>Сообщение <c>role</c>: клиент выбирает роль.</summary>
public sealed class RoleMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public RoleMessage() : base(NetMessageTypes.Role)
    {
    }

    /// <summary>Создаёт сообщение <c>role</c>.</summary>
    /// <param name="role">Строковое имя роли.</param>
    public RoleMessage(string role) : base(NetMessageTypes.Role)
    {
        Role = role;
    }

    /// <summary>Роль: <c>pilot</c>, <c>navigator</c>, <c>quartermaster</c> или <c>crew</c>.</summary>
    public string Role { get; init; } = string.Empty;
}

/// <summary>Сообщение <c>start</c>: хост запускает симуляцию и рассылку снимков.</summary>
public sealed class StartMessage : NetMessage
{
    private const string NewtonianWireName = "newtonian";

    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public StartMessage() : base(NetMessageTypes.Start)
    {
    }

    /// <summary>Создаёт сообщение <c>start</c>.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="runIndex">Номер смены.</param>
    /// <param name="initialMissionOfferIndex">Индекс стартового контракта или <see langword="null"/>.</param>
    /// <param name="flightMode">Режим полёта общего корабля на всю сессию.</param>
    public StartMessage(
        ulong worldSeed,
        int runIndex,
        int? initialMissionOfferIndex,
        FlightMode flightMode = FlightMode.EliteAligned) : base(NetMessageTypes.Start)
    {
        WorldSeed = worldSeed;
        RunIndex = runIndex;
        InitialMissionOfferIndex = initialMissionOfferIndex;
        FlightMode = flightMode;
    }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Номер смены.</summary>
    public int RunIndex { get; init; }

    /// <summary>Абсолютный индекс стартового контракта или <see langword="null"/>.</summary>
    [JsonProperty("initialMissionOfferIndex", NullValueHandling = NullValueHandling.Include)]
    public int? InitialMissionOfferIndex { get; init; }

    /// <summary>Режим полёта хоста, по умолчанию EliteAligned для старых и неизвестных значений.</summary>
    [JsonIgnore]
    public FlightMode FlightMode { get; private init; } = FlightMode.EliteAligned;

    // Обычный старт сохраняет прежний формат. Расширение неизвестного типа не должно срывать вход в игру.
    [JsonProperty("flightMode", NullValueHandling = NullValueHandling.Ignore)]
    private JToken? FlightModeWire
    {
        get => FlightMode == FlightMode.Newtonian ? new JValue(NewtonianWireName) : null;
        init => FlightMode = value?.Type == JTokenType.String
            && string.Equals((string?)value, NewtonianWireName, StringComparison.OrdinalIgnoreCase)
            ? FlightMode.Newtonian
            : FlightMode.EliteAligned;
    }
}

/// <summary>Сообщение <c>command</c>: клиент → хост, внутри строки — JSON <see cref="CommandCodec"/>.</summary>
public sealed class CommandMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public CommandMessage() : base(NetMessageTypes.Command)
    {
    }

    /// <summary>Создаёт сообщение <c>command</c>.</summary>
    /// <param name="command">JSON-строка команды.</param>
    public CommandMessage(string command) : base(NetMessageTypes.Command)
    {
        Command = command;
    }

    /// <summary>JSON-строка команды, закодированная <see cref="CommandCodec"/>.</summary>
    public string Command { get; init; } = string.Empty;
}

/// <summary>Сообщение <c>snapshot</c>: хост → клиенты, внутри строки — JSON <c>SimulationSnapshot</c>.</summary>
public sealed class SnapshotMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public SnapshotMessage() : base(NetMessageTypes.Snapshot)
    {
    }

    /// <summary>Создаёт сообщение <c>snapshot</c>.</summary>
    /// <param name="snapshot">JSON-строка снимка.</param>
    public SnapshotMessage(string snapshot) : base(NetMessageTypes.Snapshot)
    {
        Snapshot = snapshot;
    }

    /// <summary>JSON-строка снимка мира.</summary>
    public string Snapshot { get; init; } = string.Empty;
}

/// <summary>Сообщение <c>chat</c> от клиента к хосту.</summary>
public sealed class ChatClientMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public ChatClientMessage() : base(NetMessageTypes.Chat)
    {
    }

    /// <summary>Создаёт сообщение чата клиента (совместимый общий канал).</summary>
    /// <param name="text">Текст сообщения.</param>
    public ChatClientMessage(string text) : base(NetMessageTypes.Chat)
    {
        Text = text;
    }

    /// <summary>Создаёт сообщение чата клиента с аддитивными полями канала/получателя.</summary>
    /// <param name="text">Текст сообщения.</param>
    /// <param name="channel">Сетевое имя канала (<c>general/crew/local/direct</c>; <see langword="null"/> — общий).</param>
    /// <param name="toName">Имя получателя для личного сообщения (иначе <see langword="null"/>).</param>
    public ChatClientMessage(string text, string? channel, string? toName = null) : base(NetMessageTypes.Chat)
    {
        Text = text;
        Channel = channel;
        ToName = toName;
    }

    /// <summary>Текст сообщения.</summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>Аддитивное поле: сетевое имя канала; <see langword="null"/> у старых клиентов (общий).</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string? Channel { get; init; }

    /// <summary>Аддитивное поле: имя получателя личного сообщения; <see langword="null"/> для обычных.</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string? ToName { get; init; }
}

/// <summary>Сообщение <c>chat</c> от хоста всем клиентам (с отправителем).</summary>
public sealed class ChatServerMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public ChatServerMessage() : base(NetMessageTypes.Chat)
    {
    }

    /// <summary>Создаёт широковещательное сообщение чата.</summary>
    /// <param name="from">PlayerId отправителя.</param>
    /// <param name="fromName">Имя отправителя.</param>
    /// <param name="text">Текст сообщения.</param>
    public ChatServerMessage(int from, string fromName, string text) : base(NetMessageTypes.Chat)
    {
        From = from;
        FromName = fromName;
        Text = text;
    }

    /// <summary>Создаёт широковещательное сообщение чата с аддитивными полями канала/получателя.</summary>
    /// <param name="from">PlayerId отправителя.</param>
    /// <param name="fromName">Имя отправителя.</param>
    /// <param name="text">Текст сообщения.</param>
    /// <param name="channel">Сетевое имя канала (<see langword="null"/> — старый общий канал).</param>
    /// <param name="to">PlayerId получателя личного сообщения (0 — не ЛС).</param>
    /// <param name="toName">Имя получателя личного сообщения.</param>
    public ChatServerMessage(
        int from,
        string fromName,
        string text,
        string? channel,
        int to = 0,
        string? toName = null) : base(NetMessageTypes.Chat)
    {
        From = from;
        FromName = fromName;
        Text = text;
        Channel = channel;
        To = to;
        ToName = toName;
    }

    /// <summary>PlayerId отправителя.</summary>
    public int From { get; init; }

    /// <summary>Имя отправителя.</summary>
    public string FromName { get; init; } = string.Empty;

    /// <summary>Текст сообщения.</summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>Аддитивное поле: сетевое имя канала; <see langword="null"/> у старых хостов (общий).</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string? Channel { get; init; }

    /// <summary>Аддитивное поле: PlayerId получателя личного сообщения (0 — не ЛС).</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore, DefaultValueHandling = DefaultValueHandling.Ignore)]
    public int To { get; init; }

    /// <summary>Аддитивное поле: имя получателя личного сообщения.</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string? ToName { get; init; }
}

/// <summary>
/// Сообщение <c>ping_marker</c> от клиента к хосту: выбранный тип пинга и координаты в AU.
/// Хост проверяет поля, подставляет отправителя и рассылает <see cref="PingMarkerMessage"/>.
/// </summary>
public sealed class PingMarkerClientMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public PingMarkerClientMessage() : base(NetMessageTypes.PingMarker)
    {
    }

    /// <summary>Создаёт клиентское сообщение пинг-маркера.</summary>
    /// <param name="kind">Тип пинга (wire-имя: <c>here</c>, <c>target</c>, <c>danger</c>, <c>help</c>, <c>thanks</c>, <c>ack</c>).</param>
    /// <param name="x">Позиция корабля/точки по X в AU.</param>
    /// <param name="y">Позиция по Y в AU.</param>
    /// <param name="z">Позиция по Z в AU.</param>
    /// <param name="targetBodyIndex">Индекс цели-тела, <c>-2</c> — станция, <c>-1</c> — нет цели.</param>
    /// <param name="simTime">Модельное время снимка отправителя, секунды.</param>
    /// <param name="id">Клиентский номер пинга (хост может заменить своим).</param>
    public PingMarkerClientMessage(
        string kind,
        double x,
        double y,
        double z,
        int targetBodyIndex,
        double simTime,
        long id) : base(NetMessageTypes.PingMarker)
    {
        Kind = kind;
        X = x;
        Y = y;
        Z = z;
        TargetBodyIndex = targetBodyIndex;
        SimTime = simTime;
        Id = id;
    }

    /// <summary>Тип пинга (wire-имя).</summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>Координата X позиции пинга в AU.</summary>
    public double X { get; init; }

    /// <summary>Координата Y позиции пинга в AU.</summary>
    public double Y { get; init; }

    /// <summary>Координата Z позиции пинга в AU.</summary>
    public double Z { get; init; }

    /// <summary>Индекс выбранной цели-тела (<c>-2</c> — станция, <c>-1</c> — нет цели).</summary>
    public int TargetBodyIndex { get; init; } = -1;

    /// <summary>Модельное время отправителя в секундах.</summary>
    public double SimTime { get; init; }

    /// <summary>Номер пинга отправителя.</summary>
    public long Id { get; init; }
}

/// <summary>
/// Широковещательное сообщение <c>ping_marker</c> от хоста всем игрокам (включая отправителя):
/// проверенный пинг с авторитетными PlayerId/слотом/именем и модельным временем хоста.
/// </summary>
public sealed class PingMarkerMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public PingMarkerMessage() : base(NetMessageTypes.PingMarker)
    {
    }

    /// <summary>Создаёт широковещательный пинг-маркер.</summary>
    /// <param name="playerId">PlayerId отправителя.</param>
    /// <param name="slot">Слот отправителя (0 — хост).</param>
    /// <param name="playerName">Имя отправителя.</param>
    /// <param name="kind">Тип пинга (wire-имя).</param>
    /// <param name="x">Позиция по X в AU.</param>
    /// <param name="y">Позиция по Y в AU.</param>
    /// <param name="z">Позиция по Z в AU.</param>
    /// <param name="targetBodyIndex">Индекс цели-тела, <c>-2</c> — станция, <c>-1</c> — нет цели.</param>
    /// <param name="simTime">Модельное время хоста в секундах.</param>
    /// <param name="id">Номер пинга.</param>
    public PingMarkerMessage(
        int playerId,
        int slot,
        string playerName,
        string kind,
        double x,
        double y,
        double z,
        int targetBodyIndex,
        double simTime,
        long id) : base(NetMessageTypes.PingMarker)
    {
        PlayerId = playerId;
        Slot = slot;
        PlayerName = playerName;
        Kind = kind;
        X = x;
        Y = y;
        Z = z;
        TargetBodyIndex = targetBodyIndex;
        SimTime = simTime;
        Id = id;
    }

    /// <summary>PlayerId отправителя (1 — хост, 2..4 — клиенты).</summary>
    public int PlayerId { get; init; }

    /// <summary>Слот отправителя (0 — хост, 1..3 — клиенты).</summary>
    public int Slot { get; init; }

    /// <summary>Имя отправителя.</summary>
    public string PlayerName { get; init; } = string.Empty;

    /// <summary>Тип пинга (wire-имя).</summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>Координата X позиции пинга в AU.</summary>
    public double X { get; init; }

    /// <summary>Координата Y позиции пинга в AU.</summary>
    public double Y { get; init; }

    /// <summary>Координата Z позиции пинга в AU.</summary>
    public double Z { get; init; }

    /// <summary>Индекс выбранной цели-тела (<c>-2</c> — станция, <c>-1</c> — нет цели).</summary>
    public int TargetBodyIndex { get; init; } = -1;

    /// <summary>Модельное время хоста в секундах.</summary>
    public double SimTime { get; init; }

    /// <summary>Номер пинга.</summary>
    public long Id { get; init; }
}

/// <summary>
/// Сообщение <c>hub_presence</c> от клиента к хосту: позиция/поворот/анимация в локальном
/// пространстве 3D-хаба станции (метры). Хост проверяет поля, подставляет авторитетные
/// PlayerId/слот/имя и рассылает <see cref="HubPresenceMessage"/> всем участникам.
/// </summary>
public sealed class HubPresenceClientMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public HubPresenceClientMessage() : base(NetMessageTypes.HubPresence)
    {
    }

    /// <summary>Создаёт клиентское обновление присутствия.</summary>
    /// <param name="x">Координата X, метры.</param>
    /// <param name="y">Координата Y, метры.</param>
    /// <param name="z">Координата Z, метры.</param>
    /// <param name="yaw">Поворот вокруг вертикальной оси, радианы.</param>
    /// <param name="anim">Идентификатор анимации/эмоции.</param>
    /// <param name="id">Номер обновления (0 — хост назначит свой).</param>
    /// <param name="left">Игрок покинул хаб.</param>
    public HubPresenceClientMessage(
        double x,
        double y,
        double z,
        double yaw,
        string anim,
        long id = 0,
        bool left = false) : base(NetMessageTypes.HubPresence)
    {
        X = x;
        Y = y;
        Z = z;
        Yaw = yaw;
        Anim = anim;
        Id = id;
        Left = left;
    }

    /// <summary>Координата X в метрах локального пространства хаба.</summary>
    public double X { get; init; }

    /// <summary>Координата Y в метрах.</summary>
    public double Y { get; init; }

    /// <summary>Координата Z в метрах.</summary>
    public double Z { get; init; }

    /// <summary>Поворот вокруг вертикальной оси, радианы.</summary>
    public double Yaw { get; init; }

    /// <summary>Идентификатор анимации/эмоции.</summary>
    public string Anim { get; init; } = string.Empty;

    /// <summary>Номер обновления отправителя.</summary>
    public long Id { get; init; }

    /// <summary>Признак выхода игрока из хаба.</summary>
    public bool Left { get; init; }
}

/// <summary>
/// Широковещательное сообщение <c>hub_presence</c> от хоста всем игрокам (включая отправителя):
/// проверенное присутствие с авторитетными PlayerId/слотом/именем.
/// </summary>
public sealed class HubPresenceMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public HubPresenceMessage() : base(NetMessageTypes.HubPresence)
    {
    }

    /// <summary>Создаёт широковещательное обновление присутствия.</summary>
    /// <param name="playerId">PlayerId игрока (1 — хост, 2..4 — клиенты).</param>
    /// <param name="slot">Слот игрока (0 — хост, 1..3 — клиенты).</param>
    /// <param name="name">Имя игрока.</param>
    /// <param name="x">Координата X, метры.</param>
    /// <param name="y">Координата Y, метры.</param>
    /// <param name="z">Координата Z, метры.</param>
    /// <param name="yaw">Поворот вокруг вертикальной оси, радианы.</param>
    /// <param name="anim">Идентификатор анимации/эмоции.</param>
    /// <param name="id">Номер обновления.</param>
    /// <param name="left">Игрок покинул хаб.</param>
    public HubPresenceMessage(
        int playerId,
        int slot,
        string name,
        double x,
        double y,
        double z,
        double yaw,
        string anim,
        long id,
        bool left = false) : base(NetMessageTypes.HubPresence)
    {
        PlayerId = playerId;
        Slot = slot;
        Name = name;
        X = x;
        Y = y;
        Z = z;
        Yaw = yaw;
        Anim = anim;
        Id = id;
        Left = left;
    }

    /// <summary>PlayerId игрока (1 — хост, 2..4 — клиенты).</summary>
    public int PlayerId { get; init; }

    /// <summary>Слот игрока (0 — хост, 1..3 — клиенты).</summary>
    public int Slot { get; init; }

    /// <summary>Имя игрока.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Координата X в метрах локального пространства хаба.</summary>
    public double X { get; init; }

    /// <summary>Координата Y в метрах.</summary>
    public double Y { get; init; }

    /// <summary>Координата Z в метрах.</summary>
    public double Z { get; init; }

    /// <summary>Поворот вокруг вертикальной оси, радианы.</summary>
    public double Yaw { get; init; }

    /// <summary>Идентификатор анимации/эмоции.</summary>
    public string Anim { get; init; } = string.Empty;

    /// <summary>Номер обновления.</summary>
    public long Id { get; init; }

    /// <summary>Игрок покинул хаб (запись нужно удалить).</summary>
    public bool Left { get; init; }
}

/// <summary>Сообщение <c>arcade_create</c>: клиент просит хоста создать аркадный стол в буфете.</summary>
public sealed class ArcadeCreateClientMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public ArcadeCreateClientMessage() : base(NetMessageTypes.ArcadeCreate)
    {
    }

    /// <summary>Создаёт запрос на создание стола.</summary>
    /// <param name="kind">Вид игры: <c>snake</c>, <c>darts</c> или <c>cards</c>.</param>
    /// <param name="maxSeats">Максимум мест (зажимается хостом в 2..4).</param>
    /// <param name="tableId">Желаемый идентификатор стола (пусто — хост назначит сам).</param>
    public ArcadeCreateClientMessage(string kind, int maxSeats = ArcadeTableRules.MaxSeats, string tableId = "")
        : base(NetMessageTypes.ArcadeCreate)
    {
        Kind = kind;
        MaxSeats = maxSeats;
        TableId = tableId;
    }

    /// <summary>Вид игры (<c>snake</c>/<c>darts</c>/<c>cards</c>).</summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>Максимум мест.</summary>
    public int MaxSeats { get; init; } = ArcadeTableRules.MaxSeats;

    /// <summary>Желаемый идентификатор стола (может быть пустым).</summary>
    public string TableId { get; init; } = string.Empty;
}

/// <summary>Сообщение <c>arcade_join</c>: клиент занимает место (или становится наблюдателем) за столом.</summary>
public sealed class ArcadeJoinClientMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public ArcadeJoinClientMessage() : base(NetMessageTypes.ArcadeJoin)
    {
    }

    /// <summary>Создаёт запрос на вход за стол.</summary>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <param name="observe">Только наблюдать (не занимать место).</param>
    public ArcadeJoinClientMessage(string tableId, bool observe = false) : base(NetMessageTypes.ArcadeJoin)
    {
        TableId = tableId;
        Observe = observe;
    }

    /// <summary>Идентификатор стола.</summary>
    public string TableId { get; init; } = string.Empty;

    /// <summary>Стать наблюдателем.</summary>
    public bool Observe { get; init; }
}

/// <summary>Сообщение <c>arcade_leave</c>: клиент покидает аркадный стол.</summary>
public sealed class ArcadeLeaveClientMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public ArcadeLeaveClientMessage() : base(NetMessageTypes.ArcadeLeave)
    {
    }

    /// <summary>Создаёт запрос на выход из-за стола.</summary>
    /// <param name="tableId">Идентификатор стола.</param>
    public ArcadeLeaveClientMessage(string tableId) : base(NetMessageTypes.ArcadeLeave)
    {
        TableId = tableId;
    }

    /// <summary>Идентификатор стола.</summary>
    public string TableId { get; init; } = string.Empty;
}

/// <summary>Сообщение <c>arcade_input</c>: игровой ввод или готовность за аркадным столом.</summary>
public sealed class ArcadeInputClientMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public ArcadeInputClientMessage() : base(NetMessageTypes.ArcadeInput)
    {
    }

    /// <summary>Создаёт сообщение ввода.</summary>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <param name="action">Числовое значение <see cref="ArcadeInputAction"/>.</param>
    /// <param name="value">Первый числовой аргумент (угол дротика и т. п.).</param>
    /// <param name="value2">Второй числовой аргумент (сила дротика и т. п.).</param>
    public ArcadeInputClientMessage(string tableId, int action, double value = 0.0, double value2 = 0.0)
        : base(NetMessageTypes.ArcadeInput)
    {
        TableId = tableId;
        Action = action;
        Value = value;
        Value2 = value2;
    }

    /// <summary>Идентификатор стола.</summary>
    public string TableId { get; init; } = string.Empty;

    /// <summary>Действие <see cref="ArcadeInputAction"/>.</summary>
    public int Action { get; init; }

    /// <summary>Первый числовой аргумент.</summary>
    public double Value { get; init; }

    /// <summary>Второй числовой аргумент.</summary>
    public double Value2 { get; init; }
}

/// <summary>Сообщение <c>arcade_rematch</c>: голос игрока за реванш после завершённого матча.</summary>
public sealed class ArcadeRematchClientMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public ArcadeRematchClientMessage() : base(NetMessageTypes.ArcadeRematch)
    {
    }

    /// <summary>Создаёт запрос реванша.</summary>
    /// <param name="tableId">Идентификатор стола.</param>
    public ArcadeRematchClientMessage(string tableId) : base(NetMessageTypes.ArcadeRematch)
    {
        TableId = tableId;
    }

    /// <summary>Идентификатор стола.</summary>
    public string TableId { get; init; } = string.Empty;
}

/// <summary>Широковещательное сообщение <c>arcade_state</c>: хост-авторитетное состояние аркадного стола.</summary>
public sealed class ArcadeStateMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public ArcadeStateMessage() : base(NetMessageTypes.ArcadeState)
    {
    }

    /// <summary>Создаёт сообщение состояния стола.</summary>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <param name="kind">Вид игры (<c>snake</c>/<c>darts</c>/<c>cards</c>).</param>
    /// <param name="phase">Фаза стола <see cref="ArcadeTablePhase"/>.</param>
    /// <param name="revision">Ревизия состояния.</param>
    /// <param name="state">Полное состояние стола.</param>
    public ArcadeStateMessage(string tableId, string kind, int phase, int revision, ArcadeTableView state)
        : base(NetMessageTypes.ArcadeState)
    {
        TableId = tableId;
        Kind = kind;
        Phase = phase;
        Revision = revision;
        State = state;
    }

    /// <summary>Идентификатор стола.</summary>
    public string TableId { get; init; } = string.Empty;

    /// <summary>Вид игры.</summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>Фаза стола.</summary>
    public int Phase { get; init; }

    /// <summary>Ревизия состояния.</summary>
    public int Revision { get; init; }

    /// <summary>Полное хост-авторитетное состояние стола.</summary>
    public ArcadeTableView State { get; init; } = new();
}

/// <summary>Широковещательное сообщение <c>arcade_result</c>: итог завершённого матча за столом.</summary>
public sealed class ArcadeResultMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public ArcadeResultMessage() : base(NetMessageTypes.ArcadeResult)
    {
    }

    /// <summary>Создаёт сообщение результата матча.</summary>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <param name="kind">Вид игры.</param>
    /// <param name="matchIndex">Номер завершённого матча.</param>
    /// <param name="revision">Ревизия состояния.</param>
    /// <param name="result">Итоговая таблица.</param>
    public ArcadeResultMessage(string tableId, string kind, int matchIndex, int revision, ArcadeResultView result)
        : base(NetMessageTypes.ArcadeResult)
    {
        TableId = tableId;
        Kind = kind;
        MatchIndex = matchIndex;
        Revision = revision;
        Result = result;
    }

    /// <summary>Идентификатор стола.</summary>
    public string TableId { get; init; } = string.Empty;

    /// <summary>Вид игры.</summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>Номер завершённого матча.</summary>
    public int MatchIndex { get; init; }

    /// <summary>Ревизия состояния.</summary>
    public int Revision { get; init; }

    /// <summary>Итоговая таблица матча.</summary>
    public ArcadeResultView Result { get; init; } = new();
}

/// <summary>
/// Сообщение <c>drawing_board_submit</c>: клиент просит хоста применить действие к стенной доске
/// буфета. Строка действия кодируется <see cref="DrawingBoardActionCodec"/>.
/// </summary>
public sealed class DrawingBoardSubmitClientMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public DrawingBoardSubmitClientMessage() : base(NetMessageTypes.DrawingBoardSubmit)
    {
    }

    /// <summary>Создаёт запрос действия над доской.</summary>
    /// <param name="action">Строка действия кодекa (<c>s|…</c>, <c>c</c> или <c>u</c>).</param>
    /// <param name="revision">Ревизия, которую видел клиент (диагностика, не блокирует применение).</param>
    public DrawingBoardSubmitClientMessage(string action, int revision = 0)
        : base(NetMessageTypes.DrawingBoardSubmit)
    {
        Action = action;
        Revision = revision;
    }

    /// <summary>Строка действия (<see cref="DrawingBoardActionCodec"/>).</summary>
    public string Action { get; init; } = string.Empty;

    /// <summary>Ревизия доски на стороне клиента.</summary>
    public int Revision { get; init; }
}

/// <summary>
/// Широковещательное сообщение <c>drawing_board_state</c>: хост-авторитетный снимок стенной доски
/// буфета, которым поделились все игроки комнаты.
/// </summary>
public sealed class DrawingBoardStateMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public DrawingBoardStateMessage() : base(NetMessageTypes.DrawingBoardState)
    {
    }

    /// <summary>Создаёт сообщение состояния доски.</summary>
    /// <param name="playerId">PlayerId автора последнего действия (0 — состояние без изменения).</param>
    /// <param name="action">Строка действия, вызвавшего снимок (может быть пустой).</param>
    /// <param name="state">Полный хост-авторитетный снимок доски.</param>
    public DrawingBoardStateMessage(int playerId, string action, DrawingBoardSnapshot state)
        : base(NetMessageTypes.DrawingBoardState)
    {
        PlayerId = playerId;
        Action = action;
        State = state;
    }

    /// <summary>PlayerId автора последнего действия (0 — состояние без изменения).</summary>
    public int PlayerId { get; init; }

    /// <summary>Строка действия, вызвавшего снимок (может быть пустой).</summary>
    public string Action { get; init; } = string.Empty;

    /// <summary>Полный хост-авторитетный снимок доски.</summary>
    public DrawingBoardSnapshot? State { get; init; }
}

/// <summary>
/// Сообщение <c>drawing_board_request</c>: клиент просит текущий снимок стенной доски
/// (панель доски открылась после старта и не видела широковещательных снимков).
/// </summary>
public sealed class DrawingBoardRequestClientMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public DrawingBoardRequestClientMessage() : base(NetMessageTypes.DrawingBoardRequest)
    {
    }
}

/// <summary>Сообщение <c>ping</c> с меткой времени <c>t</c>.</summary>
public sealed class PingMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public PingMessage() : base(NetMessageTypes.Ping)
    {
    }

    /// <summary>Создаёт сообщение <c>ping</c>.</summary>
    /// <param name="t">Произвольная метка, возвращаемая в <c>pong</c>.</param>
    public PingMessage(long t) : base(NetMessageTypes.Ping)
    {
        T = t;
    }

    /// <summary>Метка запроса.</summary>
    [JsonProperty("t")]
    public long T { get; init; }
}

/// <summary>Сообщение <c>pong</c> — эхо метки <c>t</c> из <c>ping</c>.</summary>
public sealed class PongMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public PongMessage() : base(NetMessageTypes.Pong)
    {
    }

    /// <summary>Создаёт сообщение <c>pong</c>.</summary>
    /// <param name="t">Метка из соответствующего <c>ping</c>.</param>
    public PongMessage(long t) : base(NetMessageTypes.Pong)
    {
        T = t;
    }

    /// <summary>Метка запроса.</summary>
    [JsonProperty("t")]
    public long T { get; init; }
}

/// <summary>Сообщение <c>error</c> с текстом ошибки.</summary>
public sealed class ErrorMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public ErrorMessage() : base(NetMessageTypes.Error)
    {
    }

    /// <summary>Создаёт сообщение <c>error</c>.</summary>
    /// <param name="message">Текст ошибки.</param>
    public ErrorMessage(string message) : base(NetMessageTypes.Error)
    {
        Message = message;
    }

    /// <summary>Текст ошибки.</summary>
    public string Message { get; init; } = string.Empty;
}

/// <summary>Сообщение <c>host_closed</c>: хост закрывает комнату и соединения.</summary>
public sealed class HostClosedMessage : NetMessage
{
    /// <summary>Создаёт сообщение <c>host_closed</c>.</summary>
    public HostClosedMessage() : base(NetMessageTypes.HostClosed)
    {
    }
}

/// <summary>Сообщение <c>reject</c>: отказ после <c>hello</c>.</summary>
public sealed class RejectMessage : NetMessage
{
    /// <summary>Код причины <c>full</c>.</summary>
    public const string ReasonFull = "full";

    /// <summary>Код причины <c>version</c>.</summary>
    public const string ReasonVersion = "version";

    /// <summary>Код причины <c>lobby_full</c>.</summary>
    public const string ReasonLobbyFull = "lobby_full";

    /// <summary>Код причины <c>name</c>.</summary>
    public const string ReasonName = "name";

    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public RejectMessage() : base(NetMessageTypes.Reject)
    {
    }

    /// <summary>Создаёт сообщение <c>reject</c>.</summary>
    /// <param name="reason">Код причины отказа.</param>
    public RejectMessage(string reason) : base(NetMessageTypes.Reject)
    {
        Reason = reason;
    }

    /// <summary>Причина отказа: <c>full</c>, <c>version</c>, <c>lobby_full</c> или <c>name</c>.</summary>
    public string Reason { get; init; } = string.Empty;
}

/// <summary>Relay-сообщение <c>relay_register</c>: хост регистрирует комнату.</summary>
public sealed class RelayRegisterMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public RelayRegisterMessage() : base(NetMessageTypes.RelayRegister)
    {
    }

    /// <summary>Создаёт сообщение <c>relay_register</c>.</summary>
    /// <param name="room">Код комнаты.</param>
    /// <param name="token">Токен комнаты, выданный мастером.</param>
    public RelayRegisterMessage(string room, string token) : base(NetMessageTypes.RelayRegister)
    {
        Room = room;
        Token = token;
    }

    /// <summary>Код комнаты.</summary>
    public string Room { get; init; } = string.Empty;

    /// <summary>Токен комнаты.</summary>
    public string Token { get; init; } = string.Empty;
}

/// <summary>Relay-сообщение <c>relay_registered</c>: комната зарегистрирована.</summary>
public sealed class RelayRegisteredMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public RelayRegisteredMessage() : base(NetMessageTypes.RelayRegistered)
    {
    }

    /// <summary>Создаёт сообщение <c>relay_registered</c>.</summary>
    /// <param name="room">Код комнаты.</param>
    public RelayRegisteredMessage(string room) : base(NetMessageTypes.RelayRegistered)
    {
        Room = room;
    }

    /// <summary>Код комнаты.</summary>
    public string Room { get; init; } = string.Empty;
}

/// <summary>Relay-сообщение <c>relay_join</c>: клиент входит в комнату через relay.</summary>
public sealed class RelayJoinMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public RelayJoinMessage() : base(NetMessageTypes.RelayJoin)
    {
    }

    /// <summary>Создаёт сообщение <c>relay_join</c>.</summary>
    /// <param name="room">Код комнаты.</param>
    /// <param name="name">Имя клиента.</param>
    public RelayJoinMessage(string room, string name) : base(NetMessageTypes.RelayJoin)
    {
        Room = room;
        Name = name;
    }

    /// <summary>Код комнаты.</summary>
    public string Room { get; init; } = string.Empty;

    /// <summary>Имя клиента.</summary>
    public string Name { get; init; } = string.Empty;
}

/// <summary>Relay-сообщение <c>relay_joined</c>: клиент подключён к комнате.</summary>
public sealed class RelayJoinedMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public RelayJoinedMessage() : base(NetMessageTypes.RelayJoined)
    {
    }

    /// <summary>Создаёт сообщение <c>relay_joined</c>.</summary>
    /// <param name="connId">Идентификатор подключения клиента на relay.</param>
    /// <param name="room">Код комнаты.</param>
    public RelayJoinedMessage(int connId, string room) : base(NetMessageTypes.RelayJoined)
    {
        ConnId = connId;
        Room = room;
    }

    /// <summary>Идентификатор подключения клиента на relay.</summary>
    public int ConnId { get; init; }

    /// <summary>Код комнаты.</summary>
    public string Room { get; init; } = string.Empty;
}

/// <summary>Relay-сообщение <c>relay_peer</c>: хост получает событие подключения/отключения клиента.</summary>
public sealed class RelayPeerMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public RelayPeerMessage() : base(NetMessageTypes.RelayPeer)
    {
    }

    /// <summary>Создаёт сообщение <c>relay_peer</c>.</summary>
    /// <param name="connId">Идентификатор подключения клиента на relay.</param>
    /// <param name="evt">Событие: <c>joined</c> или <c>left</c>.</param>
    /// <param name="name">Имя клиента.</param>
    public RelayPeerMessage(int connId, string evt, string name) : base(NetMessageTypes.RelayPeer)
    {
        ConnId = connId;
        Event = evt;
        Name = name;
    }

    /// <summary>Идентификатор подключения клиента на relay.</summary>
    public int ConnId { get; init; }

    /// <summary>Событие: <c>joined</c> или <c>left</c>.</summary>
    public string Event { get; init; } = string.Empty;

    /// <summary>Имя клиента.</summary>
    public string Name { get; init; } = string.Empty;
}

/// <summary>Relay-сообщение <c>relay_from_client</c>: relay передаёт хосту сырой кадр клиента.</summary>
public sealed class RelayFromClientMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public RelayFromClientMessage() : base(NetMessageTypes.RelayFromClient)
    {
    }

    /// <summary>Создаёт сообщение <c>relay_from_client</c>.</summary>
    /// <param name="connId">Идентификатор подключения клиента на relay.</param>
    /// <param name="data">Сырой JSON-кадр клиента.</param>
    public RelayFromClientMessage(int connId, string data) : base(NetMessageTypes.RelayFromClient)
    {
        ConnId = connId;
        Data = data;
    }

    /// <summary>Идентификатор подключения клиента на relay.</summary>
    public int ConnId { get; init; }

    /// <summary>Сырой JSON-кадр клиента.</summary>
    public string Data { get; init; } = string.Empty;
}

/// <summary>Relay-сообщение <c>relay_to_client</c>: хост просит relay передать кадр клиенту.</summary>
public sealed class RelayToClientMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public RelayToClientMessage() : base(NetMessageTypes.RelayToClient)
    {
    }

    /// <summary>Создаёт сообщение <c>relay_to_client</c>.</summary>
    /// <param name="connId">Идентификатор подключения клиента на relay.</param>
    /// <param name="data">Сырой JSON-кадр для клиента.</param>
    public RelayToClientMessage(int connId, string data) : base(NetMessageTypes.RelayToClient)
    {
        ConnId = connId;
        Data = data;
    }

    /// <summary>Идентификатор подключения клиента на relay.</summary>
    public int ConnId { get; init; }

    /// <summary>Сырой JSON-кадр для клиента.</summary>
    public string Data { get; init; } = string.Empty;
}

/// <summary>Relay-сообщение <c>relay_error</c>: ошибка регистрации/входа.</summary>
public sealed class RelayErrorMessage : NetMessage
{
    /// <summary>Создаёт пустое сообщение для десериализации.</summary>
    public RelayErrorMessage() : base(NetMessageTypes.RelayError)
    {
    }

    /// <summary>Создаёт сообщение <c>relay_error</c>.</summary>
    /// <param name="message">Текст ошибки.</param>
    public RelayErrorMessage(string message) : base(NetMessageTypes.RelayError)
    {
        Message = message;
    }

    /// <summary>Текст ошибки.</summary>
    public string Message { get; init; } = string.Empty;
}

/// <summary>Кодек JSON-сообщений протокола (Newtonsoft.Json, camelCase, устойчивая десериализация).</summary>
public static class NetMessageCodec
{
    private static readonly JsonSerializerSettings Settings = CreateSettings();
    private static readonly JsonSerializer Serializer = JsonSerializer.Create(Settings);

    /// <summary>Сериализует сообщение в JSON-строку с camelCase-именами полей.</summary>
    /// <param name="message">Сообщение.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="message"/> равен <see langword="null"/>.</exception>
    public static string Encode(NetMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return JsonConvert.SerializeObject(message, message.GetType(), Settings);
    }

    /// <summary>
    /// Разбирает JSON-сообщение в типизированный DTO по полю <c>type</c>.
    /// </summary>
    /// <param name="json">JSON-объект.</param>
    /// <returns>Типизированное сообщение.</returns>
    /// <exception cref="FormatException">Некорректный JSON, отсутствует/неизвестен <c>type</c> или тело не подходит.</exception>
    public static NetMessage Decode(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new FormatException("Пустое сетевое сообщение.");
        }

        JObject obj;
        try
        {
            obj = JObject.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new FormatException("Некорректный JSON сети.", ex);
        }

        JToken? typeToken = obj.GetValue("type", StringComparison.OrdinalIgnoreCase);
        string? type = typeToken?.Type == JTokenType.String ? typeToken.Value<string>() : null;
        if (string.IsNullOrEmpty(type))
        {
            throw new FormatException("В сообщении отсутствует поле type.");
        }

        type = type.ToLowerInvariant();
        try
        {
            return type switch
            {
                NetMessageTypes.Hello => obj.ToObject<HelloMessage>(Serializer)!,
                NetMessageTypes.Welcome => obj.ToObject<WelcomeMessage>(Serializer)!,
                NetMessageTypes.Lobby => obj.ToObject<LobbyMessage>(Serializer)!,
                NetMessageTypes.Ready => obj.ToObject<ReadyMessage>(Serializer)!,
                NetMessageTypes.Role => obj.ToObject<RoleMessage>(Serializer)!,
                NetMessageTypes.Start => obj.ToObject<StartMessage>(Serializer)!,
                NetMessageTypes.Command => obj.ToObject<CommandMessage>(Serializer)!,
                NetMessageTypes.Snapshot => obj.ToObject<SnapshotMessage>(Serializer)!,
                NetMessageTypes.Chat => DecodeChat(obj),
                NetMessageTypes.PingMarker => DecodePingMarker(obj),
                NetMessageTypes.HubPresence => DecodeHubPresence(obj),
                NetMessageTypes.ArcadeCreate => obj.ToObject<ArcadeCreateClientMessage>(Serializer)!,
                NetMessageTypes.ArcadeJoin => obj.ToObject<ArcadeJoinClientMessage>(Serializer)!,
                NetMessageTypes.ArcadeLeave => obj.ToObject<ArcadeLeaveClientMessage>(Serializer)!,
                NetMessageTypes.ArcadeInput => obj.ToObject<ArcadeInputClientMessage>(Serializer)!,
                NetMessageTypes.ArcadeRematch => obj.ToObject<ArcadeRematchClientMessage>(Serializer)!,
                NetMessageTypes.ArcadeState => obj.ToObject<ArcadeStateMessage>(Serializer)!,
                NetMessageTypes.ArcadeResult => obj.ToObject<ArcadeResultMessage>(Serializer)!,
                NetMessageTypes.DrawingBoardSubmit => obj.ToObject<DrawingBoardSubmitClientMessage>(Serializer)!,
                NetMessageTypes.DrawingBoardState => obj.ToObject<DrawingBoardStateMessage>(Serializer)!,
                NetMessageTypes.DrawingBoardRequest => obj.ToObject<DrawingBoardRequestClientMessage>(Serializer)!,
                NetMessageTypes.Ping => obj.ToObject<PingMessage>(Serializer)!,
                NetMessageTypes.Pong => obj.ToObject<PongMessage>(Serializer)!,
                NetMessageTypes.Error => obj.ToObject<ErrorMessage>(Serializer)!,
                NetMessageTypes.HostClosed => new HostClosedMessage(),
                NetMessageTypes.Reject => obj.ToObject<RejectMessage>(Serializer)!,
                NetMessageTypes.RelayRegister => obj.ToObject<RelayRegisterMessage>(Serializer)!,
                NetMessageTypes.RelayRegistered => obj.ToObject<RelayRegisteredMessage>(Serializer)!,
                NetMessageTypes.RelayJoin => obj.ToObject<RelayJoinMessage>(Serializer)!,
                NetMessageTypes.RelayJoined => obj.ToObject<RelayJoinedMessage>(Serializer)!,
                NetMessageTypes.RelayPeer => obj.ToObject<RelayPeerMessage>(Serializer)!,
                NetMessageTypes.RelayFromClient => obj.ToObject<RelayFromClientMessage>(Serializer)!,
                NetMessageTypes.RelayToClient => obj.ToObject<RelayToClientMessage>(Serializer)!,
                NetMessageTypes.RelayError => obj.ToObject<RelayErrorMessage>(Serializer)!,
                _ => throw new FormatException($"Неизвестный тип сообщения: {type}."),
            };
        }
        catch (JsonException ex)
        {
            throw new FormatException("Некорректное тело сетевого сообщения.", ex);
        }
    }

    /// <summary>Пытается разобрать сообщение без исключения.</summary>
    /// <param name="json">JSON-объект.</param>
    /// <param name="message">Разобранное сообщение или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если сообщение распознано.</returns>
    public static bool TryDecode(string json, out NetMessage? message)
    {
        try
        {
            message = Decode(json);
            return true;
        }
        catch (FormatException)
        {
            message = null;
            return false;
        }
    }

    private static NetMessage DecodeChat(JObject obj)
    {
        // У широковещательного чата есть поля from/fromName; у клиентского — только text.
        if (obj.GetValue("from", StringComparison.OrdinalIgnoreCase) is not null
            || obj.GetValue("fromName", StringComparison.OrdinalIgnoreCase) is not null)
        {
            return obj.ToObject<ChatServerMessage>(Serializer)!;
        }

        return obj.ToObject<ChatClientMessage>(Serializer)!;
    }

    private static NetMessage DecodePingMarker(JObject obj)
    {
        // У широковещательного пинга есть playerId/playerName/slot; у клиентского — только kind/координаты/id.
        if (obj.GetValue("playerId", StringComparison.OrdinalIgnoreCase) is not null
            || obj.GetValue("playerName", StringComparison.OrdinalIgnoreCase) is not null
            || obj.GetValue("slot", StringComparison.OrdinalIgnoreCase) is not null)
        {
            return obj.ToObject<PingMarkerMessage>(Serializer)!;
        }

        return obj.ToObject<PingMarkerClientMessage>(Serializer)!;
    }

    private static NetMessage DecodeHubPresence(JObject obj)
    {
        // У широковещательного присутствия есть playerId/name/slot; у клиентского — только координаты/анимация/id/left.
        if (obj.GetValue("playerId", StringComparison.OrdinalIgnoreCase) is not null
            || obj.GetValue("name", StringComparison.OrdinalIgnoreCase) is not null
            || obj.GetValue("slot", StringComparison.OrdinalIgnoreCase) is not null)
        {
            return obj.ToObject<HubPresenceMessage>(Serializer)!;
        }

        return obj.ToObject<HubPresenceClientMessage>(Serializer)!;
    }

    private static JsonSerializerSettings CreateSettings()
    {
        return new JsonSerializerSettings
        {
            ContractResolver = new CamelCasePropertyNamesContractResolver(),
            NullValueHandling = NullValueHandling.Include,
            MissingMemberHandling = MissingMemberHandling.Ignore,
            TypeNameHandling = TypeNameHandling.None,
            Formatting = Formatting.None,
        };
    }
}
