using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Network.Net;

/// <summary>Фаза комнаты.</summary>
public enum RoomPhase
{
    /// <summary>Лобби: симуляция ещё не запущена.</summary>
    Lobby = 0,

    /// <summary>Идёт игра: хост тикает симуляцию и рассылает снимки 20 Гц.</summary>
    Playing = 1,
}

/// <summary>Снимок состояния лобби/комнаты для UI и клиентов.</summary>
/// <param name="WorldSeed">Мировой сид.</param>
/// <param name="RunIndex">Стартовый номер смены.</param>
/// <param name="Status">Фаза комнаты.</param>
/// <param name="Players">Игроки (хост первым, затем по слоту).</param>
/// <param name="MaxPlayers">Максимум игроков.</param>
/// <param name="FreeAccess">Включён ли «Свободный доступ» хоста (по умолчанию выключен).</param>
public sealed record LobbyState(
    ulong WorldSeed,
    int RunIndex,
    RoomPhase Status,
    IReadOnlyList<LobbyPlayerDto> Players,
    int MaxPlayers,
    bool FreeAccess = false)
{
    /// <summary>Идёт ли игра.</summary>
    public bool IsPlaying => Status == RoomPhase.Playing;

    /// <summary>Находит игрока по PlayerId или возвращает <see langword="null"/>.</summary>
    /// <param name="playerId">Идентификатор игрока.</param>
    public LobbyPlayerDto? FindPlayer(int playerId)
    {
        for (int i = 0; i < Players.Count; i++)
        {
            if (Players[i].PlayerId == playerId)
            {
                return Players[i];
            }
        }

        return null;
    }

    /// <summary>Преобразует строку статуса wire-контракта в <see cref="RoomPhase"/>.</summary>
    /// <param name="status">Строка <c>lobby</c> или <c>playing</c>.</param>
    public static RoomPhase ParseStatus(string? status)
    {
        return string.Equals(status?.Trim(), "playing", StringComparison.OrdinalIgnoreCase)
            ? RoomPhase.Playing
            : RoomPhase.Lobby;
    }

    /// <summary>Возвращает строку статуса для wire-контракта.</summary>
    /// <param name="status">Фаза комнаты.</param>
    public static string StatusToWire(RoomPhase status) => status == RoomPhase.Playing ? "playing" : "lobby";

    /// <summary>Собирает DTO сообщения <c>lobby</c> из текущего состояния.</summary>
    public LobbyMessage ToMessage()
    {
        var players = new List<LobbyPlayerDto>(Players.Count);
        for (int i = 0; i < Players.Count; i++)
        {
            LobbyPlayerDto? p = Players[i];
            if (p is null)
            {
                continue;
            }

            players.Add(new LobbyPlayerDto
            {
                PlayerId = p.PlayerId,
                Slot = p.Slot,
                Name = p.Name,
                Role = p.Role,
                Ready = p.Ready,
                IsHost = p.IsHost,
                PingMs = p.PingMs,
            });
        }

        return new LobbyMessage(WorldSeed, RunIndex, StatusToWire(Status), players, MaxPlayers, FreeAccess);
    }

    /// <summary>Преобразует входящее сообщение <c>lobby</c> в <see cref="LobbyState"/>.</summary>
    /// <param name="message">Сообщение лобби.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="message"/> равен <see langword="null"/>.</exception>
    /// <remarks>
    /// Чужой/сломанный хост может прислать <c>"players": null</c> или <c>null</c> элементами
    /// списка: раньше это давало <c>NullReferenceException</c> прямо в обработчике кадра, и
    /// обновление лобби терялось целиком. Теперь пустые записи отбрасываются, а отсутствующие
    /// имя/роль заменяются значениями по умолчанию.
    /// </remarks>
    public static LobbyState FromMessage(LobbyMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        List<LobbyPlayerDto>? source = message.Players;
        var players = new List<LobbyPlayerDto>(source?.Count ?? 0);
        if (source is not null)
        {
            for (int i = 0; i < source.Count; i++)
            {
                LobbyPlayerDto? p = source[i];
                if (p is null)
                {
                    continue;
                }

                string? name = p.Name;
                string? role = p.Role;
                players.Add(new LobbyPlayerDto
                {
                    PlayerId = p.PlayerId,
                    Slot = p.Slot,
                    Name = name ?? string.Empty,
                    Role = role ?? NetRoleParserWire.Crew,
                    Ready = p.Ready,
                    IsHost = p.IsHost,
                    PingMs = p.PingMs,
                });
            }
        }

        return new LobbyState(
            message.WorldSeed,
            message.RunIndex,
            ParseStatus(message.Status),
            players,
            message.MaxPlayers,
            message.FreeAccess);
    }
}
