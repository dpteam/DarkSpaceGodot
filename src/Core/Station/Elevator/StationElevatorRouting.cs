using System;
using System.Collections.Generic;
using DarkSpace.Core.Station.Mega;

namespace DarkSpace.Core.Station.Elevator;

/// <summary>
/// Пеший маршрут до палубы через лифт: путь по комнатам текущей палубы, поездка и путь до цели.
/// </summary>
/// <param name="Success">Истина, если маршрут найден целиком.</param>
/// <param name="Reason">Причина отказа (пусто при успехе).</param>
/// <param name="WalkRoomIds">Комнаты пешего пути от старта до лифтового холла текущей палубы.</param>
/// <param name="BoardDeckIndex">Палуба посадки в лифт.</param>
/// <param name="ExitDeckIndex">Палуба выхода.</param>
/// <param name="TargetRoomId">Целевая комната на палубе назначения или -1.</param>
/// <param name="ExitRoomIds">Комнаты пешего пути от лифтового холла до целевой комнаты.</param>
/// <param name="RideDeckCount">Сколько остановок проедет кабина (0, если палуба та же).</param>
public sealed record ElevatorJourney(
    bool Success,
    string Reason,
    IReadOnlyList<int> WalkRoomIds,
    int BoardDeckIndex,
    int ExitDeckIndex,
    int TargetRoomId,
    IReadOnlyList<int> ExitRoomIds,
    int RideDeckCount);

/// <summary>
/// Планировщик маршрута «дойти до лифта → приехать на любую палубу → дойти до цели»
/// по графу комнат <see cref="MegaStationPlan"/>.
/// </summary>
/// <remarks>
/// Маршрут чисто логический (без движка): он доказывает, что каждая палуба достижима из
/// комнаты игрока через существующие связи и лифт, а не телепорт. Используется тестами
/// «маршрут до любой палубы» и картой/подсказками.
/// </remarks>
public static class StationElevatorRouting
{
    /// <summary>
    /// Строит маршрут до палубы <paramref name="targetDeckIndex"/> из комнаты
    /// <paramref name="fromRoomId"/> через лифт.
    /// </summary>
    /// <param name="plan">Мега-план станции.</param>
    /// <param name="elevator">План лифта той же станции.</param>
    /// <param name="fromRoomId">Стартовая комната.</param>
    /// <param name="targetDeckIndex">Палуба назначения.</param>
    /// <param name="targetRoomId">Комната назначения или -1 — первая обычная комната палубы.</param>
    /// <param name="allowSecrets">Учитывать тайные комнаты и проходы.</param>
    /// <returns>Маршрут с пешими участками и поездкой; <see cref="ElevatorJourney.Success"/> = false, если пути нет.</returns>
    /// <exception cref="ArgumentNullException">Если план станции или лифта равен <see langword="null"/>.</exception>
    public static ElevatorJourney Plan(
        MegaStationPlan plan,
        StationElevatorPlan elevator,
        int fromRoomId,
        int targetDeckIndex,
        int targetRoomId = -1,
        bool allowSecrets = false)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(elevator);
        ElevatorDeckStop? targetStop = elevator.FindDeck(targetDeckIndex);
        if (targetStop is null)
        {
            return Failed($"палуба {targetDeckIndex} отсутствует в плане лифта");
        }

        StationRoom? fromRoom = plan.FindRoom(fromRoomId);
        if (fromRoom is null)
        {
            return Failed($"стартовая комната {fromRoomId} не найдена");
        }

        if (targetRoomId >= 0)
        {
            StationRoom? requested = plan.FindRoom(targetRoomId);
            if (requested is null || requested.DeckIndex != targetDeckIndex)
            {
                return Failed($"комната {targetRoomId} не на палубе {targetDeckIndex}");
            }

            if (requested.IsSecret && !allowSecrets)
            {
                return Failed($"комната {targetRoomId} тайная");
            }
        }

        int targetRoom = targetRoomId >= 0 ? targetRoomId : ResolveDefaultRoom(plan, targetStop, allowSecrets);
        int boardDeck = fromRoom.DeckIndex;
        ElevatorDeckStop? boardStop = elevator.FindDeck(boardDeck);
        if (boardStop is null)
        {
            return Failed($"на палубе {boardDeck} нет остановки лифта");
        }

        int boardRoom = ResolveElevatorRoom(plan, boardStop, allowSecrets);
        if (boardRoom < 0)
        {
            return Failed($"на палубе {boardDeck} нет комнаты-лифтового холла");
        }

        if (boardDeck == targetDeckIndex)
        {
            if (targetRoom < 0)
            {
                // Палуба без публичных комнат (служебная/скрытая): цель — сама площадка лифта.
                return new ElevatorJourney(
                    true,
                    string.Empty,
                    new[] { boardRoom },
                    boardDeck,
                    targetDeckIndex,
                    -1,
                    new[] { boardRoom },
                    0);
            }

            List<int> direct = plan.ComputeRoute(fromRoomId, targetRoom, allowSecrets);
            if (direct.Count == 0)
            {
                return Failed("нет пешего маршрута до цели на той же палубе");
            }

            return new ElevatorJourney(true, string.Empty, direct, boardDeck, targetDeckIndex, targetRoom, direct, 0);
        }

        List<int> walk = plan.ComputeRoute(fromRoomId, boardRoom, allowSecrets);
        if (walk.Count == 0)
        {
            return Failed($"нет пешего маршрута до лифта на палубе {boardDeck}");
        }

        int exitRoom = ResolveElevatorRoom(plan, targetStop, allowSecrets);
        if (targetRoom < 0)
        {
            // Сама палуба достижима лифтом, но публичных комнат для выхода нет (служебная/скрытая):
            // маршрут заканчивается площадкой палубы.
            return new ElevatorJourney(
                true,
                string.Empty,
                walk,
                boardDeck,
                targetDeckIndex,
                -1,
                exitRoom >= 0 ? new[] { exitRoom } : Array.Empty<int>(),
                Math.Abs(targetDeckIndex - boardDeck));
        }

        if (exitRoom < 0)
        {
            return Failed($"на палубе {targetDeckIndex} нет комнаты-лифтового холла");
        }

        List<int> exit = plan.ComputeRoute(exitRoom, targetRoom, allowSecrets);
        if (exit.Count == 0)
        {
            return Failed($"нет пешего маршрута от лифта до цели на палубе {targetDeckIndex}");
        }

        return new ElevatorJourney(
            true,
            string.Empty,
            walk,
            boardDeck,
            targetDeckIndex,
            targetRoom,
            exit,
            Math.Abs(targetDeckIndex - boardDeck));
    }

    /// <summary>Проверяет, что каждая палуба имеет остановку лифта.</summary>
    /// <param name="plan">Мега-план.</param>
    /// <param name="elevator">План лифта.</param>
    /// <param name="allowSecrets">Учитывать тайные комнаты (на наличие остановки не влияет).</param>
    /// <returns>Список палуб без остановки; пустой — лифт покрывает все палубы.</returns>
    /// <exception cref="ArgumentNullException">Если план станции или лифта равен <see langword="null"/>.</exception>
    public static List<int> FindUnreachableDecks(
        MegaStationPlan plan,
        StationElevatorPlan elevator,
        bool allowSecrets = false)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(elevator);
        var result = new List<int>();
        for (int i = 0; i < plan.Decks.Count; i++)
        {
            if (elevator.FindDeck(i) is null)
            {
                result.Add(i);
            }
        }

        return result;
    }

    private static int ResolveDefaultRoom(MegaStationPlan plan, ElevatorDeckStop stop, bool allowSecrets)
    {
        // Предпочитаем лифтовой холл палубы, иначе первую доступную комнату.
        if (stop.ElevatorRoomId >= 0)
        {
            StationRoom? hub = plan.FindRoom(stop.ElevatorRoomId);
            if (hub is not null && (allowSecrets || !hub.IsSecret))
            {
                return hub.Id;
            }
        }

        for (int i = 0; i < stop.RoomIds.Count; i++)
        {
            int roomId = stop.RoomIds[i];
            StationRoom? room = plan.FindRoom(roomId);
            if (room is not null && (allowSecrets || !room.IsSecret))
            {
                return room.Id;
            }
        }

        return -1;
    }

    private static int ResolveElevatorRoom(MegaStationPlan plan, ElevatorDeckStop stop, bool allowSecrets)
    {
        if (stop.ElevatorRoomId >= 0)
        {
            StationRoom? room = plan.FindRoom(stop.ElevatorRoomId);
            if (room is not null && (allowSecrets || !room.IsSecret))
            {
                return room.Id;
            }
        }

        for (int i = 0; i < stop.RoomIds.Count; i++)
        {
            StationRoom? room = plan.FindRoom(stop.RoomIds[i]);
            if (room is not null && (allowSecrets || !room.IsSecret))
            {
                return room.Id;
            }
        }

        // Скрытая/служебная палуба без публичных комнат: выйти можно только лифтом,
        // поэтому площадкой служит первая комната палубы (даже тайная).
        for (int i = 0; i < stop.RoomIds.Count; i++)
        {
            StationRoom? room = plan.FindRoom(stop.RoomIds[i]);
            if (room is not null)
            {
                return room.Id;
            }
        }

        return -1;
    }

    private static ElevatorJourney Failed(string reason)
        => new(
            false,
            reason,
            Array.Empty<int>(),
            -1,
            -1,
            -1,
            Array.Empty<int>(),
            0);
}