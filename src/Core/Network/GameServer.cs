using System;
using System.Collections.Generic;
using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Utils.Logging;

namespace DarkSpace.Core.Network;

/// <summary>
/// Авторитарный игровой сервер: единственный источник истины по состоянию мира.
/// </summary>
/// <remarks>
/// <para>
/// Сервер принимает <see cref="NetMessageType.Command"/> от игроков, декодирует их, проверяет
/// принадлежность отправителю и передаёт в <see cref="WorldSimulation"/>. По завершении тика
/// (<see cref="Step"/>) он рассылает всем игрокам снимок состояния.
/// </para>
/// <para>
/// Транспорт абстрагирован (<see cref="IMessageTransport"/>), поэтому сервер одинаково работает
/// и поверх loopback (тесты, локальный хост), и поверх реальных сокетов.
/// </para>
/// </remarks>
public sealed class GameServer
{
    private readonly WorldSimulation _simulation;
    private readonly Dictionary<int, IMessageTransport> _connections = new();
    private long _outSequence;

    /// <summary>
    /// Создаёт сервер с заданным мировым сидом и номером смены; опционально сразу активирует
    /// контракт, принятый в 3D-хабе станции до старта полётной сцены.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="runIndex">Номер смены (0 — первая).</param>
    /// <param name="initialMissionOfferIndex">
    /// Абсолютный индекс предложения с начальной доски системы 0 (см. <c>MissionGenerator.GenerateOffers</c>);
    /// <see langword="null"/> — обычное поведение (доска без активного контракта). Неверный индекс
    /// отклоняется безопасно: контракт не активируется, в ленту добавляется <c>mission-accept-denied</c>.
    /// </param>
    /// <param name="startingCredits">
    /// Необязательный стартовый баланс кредитов (предрейсовые покупки в хабе станции; <see langword="null"/> — 1000).
    /// </param>
    /// <param name="initialBuffet">
    /// Необязательное стартовое состояние буфета (счётчики и запас «с собой» из предрейсового хаба; <see langword="null"/> — пусто).
    /// </param>
    /// <param name="initialExpedition">Снаряжение и выработка узлов из одиночного сохранения.</param>
    public GameServer(
        ulong worldSeed,
        int runIndex = 0,
        int? initialMissionOfferIndex = null,
        double? startingCredits = null,
        DarkSpace.Core.Simulation.Buffet.BuffetSnapshot? initialBuffet = null,
        ExpeditionSaveState? initialExpedition = null)
    {
        _simulation = new WorldSimulation(
            worldSeed,
            runIndex: runIndex,
            initialMissionOfferIndex: initialMissionOfferIndex,
            startingCredits: startingCredits,
            initialBuffet: initialBuffet,
            initialExpedition: initialExpedition);
    }

    /// <summary>Отделённая от мира копия данных вылазки для записи в локальное сохранение.</summary>
    public ExpeditionSaveState CaptureExpeditionSave() => _simulation.CaptureExpeditionSave();

    /// <summary>
    /// Перемещает авторитарную симуляцию сервера в заданную систему галактики и сразу рассылает
    /// подключённым игрокам новый снимок (без дополнительного шага симуляции).
    /// </summary>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    public void SetCurrentSystem(int galaxyIndex, int systemIndex)
    {
        _simulation.SetCurrentSystem(galaxyIndex, systemIndex);
        BroadcastSnapshot();
    }

    /// <summary>Текущий снимок состояния мира.</summary>
    public SimulationSnapshot CurrentSnapshot => _simulation.CaptureSnapshot();

    /// <summary>
    /// Ставит корабль в док текущей станции для бесшовного старта смены (3D-хаб станции
    /// открывается поверх того же полёта) и рассылает подключённым игрокам доковый снимок.
    /// </summary>
    /// <returns>
    /// <see langword="true"/>, если в системе есть станция и корабль стоит в доке;
    /// <see langword="false"/>, если станции нет (старт остаётся обычным, в открытом космосе).
    /// </returns>
    public bool StartDockedAtStation()
    {
        if (!_simulation.StartDockedAtStation())
        {
            return false;
        }

        BroadcastSnapshot();
        return true;
    }

    /// <summary>Счётчик попыток тарана чёрной дыры на полной скорости (для достижения «Бонус за безумный трюк»).</summary>
    public int BlackHoleRamAttempts => _simulation.BlackHoleRamAttempts;

    /// <summary>Кредиты текущей смены (лёгкое чтение без сборки снимка).</summary>
    public double Credits => _simulation.Credits;

    /// <summary>
    /// Изменяет кредиты смены для транзакций верфи в доковом хабе (покупка/ремонт/сбор/витрина —
    /// отрицательная дельта, продажа — положительная). Формат снимка и сетевые команды не меняются.
    /// </summary>
    /// <param name="deltaCredits">Дельта в кредитах.</param>
    /// <returns><see langword="true"/>, если изменение применено.</returns>
    public bool TryAdjustShipyardCredits(double deltaCredits) => _simulation.TryAdjustShipyardCredits(deltaCredits);

    /// <summary>
    /// Административно переставляет корабль игрока (точка спавна/загрузка/тесты):
    /// делегирует <see cref="WorldSimulation.InitializeShip(DarkSpace.Core.Data.Vector3D, DarkSpace.Core.Data.Vector3D)"/>.
    /// </summary>
    /// <param name="position">Позиция корабля в системе, AU.</param>
    /// <param name="velocity">Скорость корабля, AU/с.</param>
    public void InitializeShip(DarkSpace.Core.Data.Vector3D position, DarkSpace.Core.Data.Vector3D velocity)
        => _simulation.InitializeShip(position, velocity);

    /// <summary>
    /// Гравитационный параметр μ текущей системы — клиенты используют его для отрисовки орбит
    /// и предсказания движения (единая физика клиента и сервера).
    /// </summary>
    public double GravitationalParameter => _simulation.SystemModel.Mu;

    /// <summary>Модель полёта, применяемая сервером (по умолчанию — элитовская).</summary>
    public FlightMode FlightMode
    {
        get => _simulation.FlightMode;
        set => _simulation.FlightMode = value;
    }

    /// <summary>Количество подключённых игроков.</summary>
    public int ConnectionCount => _connections.Count;

    /// <summary>
    /// Регистрирует соединение игрока и немедленно отправляет ему текущий снимок.
    /// </summary>
    /// <param name="playerId">Идентификатор игрока.</param>
    /// <param name="transport">Транспорт со стороны сервера.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="transport"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">Если игрок с таким идентификатором уже подключён.</exception>
    public void AddConnection(int playerId, IMessageTransport transport)
    {
        ArgumentNullException.ThrowIfNull(transport);

        if (_connections.ContainsKey(playerId))
        {
            throw new InvalidOperationException($"Игрок {playerId} уже подключён.");
        }

        _connections[playerId] = transport;
        transport.MessageReceived += message => HandleMessage(playerId, message);
        Log.Info("GameServer", $"Игрок {playerId} подключён. Всего игроков: {_connections.Count}.");

        SendSnapshotTo(playerId, transport);
    }

    /// <summary>Отключает игрока.</summary>
    /// <param name="playerId">Идентификатор игрока.</param>
    public void RemoveConnection(int playerId)
    {
        if (_connections.Remove(playerId, out IMessageTransport? transport))
        {
            transport.Disconnect();
            Log.Info("GameServer", $"Игрок {playerId} отключён.");
        }
    }

    /// <summary>
    /// Выполняет один серверный тик и рассылает снимок всем игрокам.
    /// </summary>
    /// <param name="deltaSeconds">Длительность тика в секундах.</param>
    public void Step(double deltaSeconds)
    {
        _simulation.Advance(deltaSeconds);
        BroadcastSnapshot();
    }

    private void HandleMessage(int playerId, NetworkMessage message)
    {
        if (message.Type != NetMessageType.Command)
        {
            return;
        }

        IGameCommand command;
        try
        {
            command = CommandCodec.Decode(message.Payload);
        }
        catch (FormatException ex)
        {
            Log.Warning("GameServer", $"Игрок {playerId}: некорректная команда — {ex.Message}");
            return;
        }

        // Авторитарная проверка: игрок может управлять только своей сущностью.
        if (command.PlayerId != playerId)
        {
            Log.Warning("GameServer", $"Игрок {playerId} попытался отправить команду от лица {command.PlayerId}. Отклонено.");
            return;
        }

        _simulation.Enqueue(command);
    }

    private void BroadcastSnapshot()
    {
        foreach (KeyValuePair<int, IMessageTransport> connection in _connections)
        {
            SendSnapshotTo(connection.Key, connection.Value);
        }
    }

    private void SendSnapshotTo(int playerId, IMessageTransport transport)
    {
        string payload = MessageCodec.EncodePayload(_simulation.CaptureSnapshot());
        transport.Send(new NetworkMessage(NetMessageType.Snapshot, 0, _outSequence++, payload));
    }
}
