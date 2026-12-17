using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Diagnostics;
using DarkSpace.Core.Simulation;
using DarkSpace.Gameplay.Diagnostics;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Net;
using Godot;

namespace DarkSpace.Gameplay.Ship;

/// <summary>
/// Диагностический журнал полёта: установка оверлея, координаты мира и системная информация.
/// </summary>
/// <remarks>
/// Частичный класс не меняет полётную логику: он лишь передаёт снимок в
/// <see cref="DiagnosticsRuntime"/> (не чаще двух раз в секунду), добавляет запись о входе
/// в игру и предоставляет по кнопке seed мира и digest v9. Открытие/закрытие панели и весь
/// ввод живут в <see cref="DiagnosticsOverlay"/>.
/// </remarks>
public partial class SystemFlightView
{
    /// <summary>
    /// Подключает диагностику к полёту: журнал, глобальный оверлей, координаты и системные поля.
    /// </summary>
    private void SetupDiagnostics()
    {
        DiagnosticsRuntime.Initialize();
        DiagnosticsOverlay.EnsureInstalled(this);
        // В сети мир не замирает: пауза дерева остановила бы приём снимков.
        DiagnosticsOverlay.PauseWorld = _netMode == NetSessionMode.Off;
        DiagnosticsRuntime.CoordinatesProvider = BuildDiagnosticsCoordinates;
        DiagnosticsRuntime.SystemInfoProvider = BuildDiagnosticsSystemInfo;
        DiagnosticsRuntime.ResetWorldTracking();

        SimulationSnapshot? snapshot = _client is null ? null : LatestSnapshot ?? _currSnapshot;
        DiagnosticCoordinates coordinates = snapshot is null
            ? new DiagnosticCoordinates(
                _galaxyIndex.ToString(CultureInfo.InvariantCulture),
                null,
                _model?.System.Name,
                null)
            : BuildDiagnosticsCoordinates(snapshot);

        var context = new List<KeyValuePair<string, string>>
        {
            new("режим", _netMode.ToString()),
            new("галактика", _galaxyIndex.ToString(CultureInfo.InvariantCulture)),
            new("система", _systemIndex.ToString(CultureInfo.InvariantCulture)),
        };

        if (snapshot is not null)
        {
            context.Add(new KeyValuePair<string, string>(
                "сид",
                snapshot.WorldSeed.ToString(CultureInfo.InvariantCulture)));
            context.Add(new KeyValuePair<string, string>(
                "тик",
                snapshot.Tick.ToString(CultureInfo.InvariantCulture)));
        }

        DiagnosticsRuntime.Journal.Append(
            DiagnosticCategory.Game,
            DiagnosticLevel.Info,
            "Вход в полёт.",
            coordinates,
            context);
    }

    /// <summary>
    /// Строит координаты события по снимку и модели системы: галактика, система, планета/станция.
    /// </summary>
    /// <param name="snapshot">Снимок мира.</param>
    private DiagnosticCoordinates BuildDiagnosticsCoordinates(SimulationSnapshot snapshot)
    {
        if (!GodotObject.IsInstanceValid(this))
        {
            return DiagnosticCoordinates.Empty;
        }

        string systemName = _model is not null && _model.BodyCount > 0
            ? _model.System.Name
            : snapshot.SystemName;

        string? planet = null;
        if (snapshot.Landing.BodyIndex >= 0 && _model is not null
            && snapshot.Landing.BodyIndex < _model.BodyCount)
        {
            planet = _model.Body(snapshot.Landing.BodyIndex).Planet.Name;
        }
        else if (snapshot.DockedStation && !string.IsNullOrWhiteSpace(snapshot.StationName))
        {
            planet = "станция " + snapshot.StationName;
        }
        else if (snapshot.TargetBodyIndex >= 0 && _model is not null
            && snapshot.TargetBodyIndex < _model.BodyCount)
        {
            planet = _model.Body(snapshot.TargetBodyIndex).Planet.Name;
        }

        return new DiagnosticCoordinates(
            snapshot.GalaxyIndex.ToString(CultureInfo.InvariantCulture),
            null,
            systemName,
            planet);
    }

    /// <summary>
    /// Дополнительные поля системной информации: seed, тик, digest v9 и состояние мира.
    /// </summary>
    private IReadOnlyList<KeyValuePair<string, string>> BuildDiagnosticsSystemInfo()
    {
        if (!GodotObject.IsInstanceValid(this))
        {
            return Array.Empty<KeyValuePair<string, string>>();
        }

        SimulationSnapshot? snapshot = _client is null ? null : LatestSnapshot ?? _currSnapshot;
        var fields = new List<KeyValuePair<string, string>>(10)
        {
            new("режим_сети", _netMode.ToString()),
            new("галактика", _galaxyIndex.ToString(CultureInfo.InvariantCulture)),
            new("система", _systemIndex.ToString(CultureInfo.InvariantCulture)),
        };

        if (snapshot is null)
        {
            return fields;
        }

        fields.Add(new KeyValuePair<string, string>(
            "сид_мира", snapshot.WorldSeed.ToString(CultureInfo.InvariantCulture)));
        fields.Add(new KeyValuePair<string, string>(
            "тик", snapshot.Tick.ToString(CultureInfo.InvariantCulture)));
        fields.Add(new KeyValuePair<string, string>(
            "время_с", snapshot.SimTime.ToString("0.0", CultureInfo.InvariantCulture)));
        fields.Add(new KeyValuePair<string, string>(
            "состояние", snapshot.Destroyed ? "корабль уничтожен" : "полёт"));
        fields.Add(new KeyValuePair<string, string>(
            "посадка", snapshot.Landing.Phase.ToString()));
        fields.Add(new KeyValuePair<string, string>(
            "вылазка", snapshot.Expedition.Outside ? "на поверхности" : "на корабле"));

        try
        {
            fields.Add(new KeyValuePair<string, string>(
                "digest_v9", SnapshotDigest.Compute(snapshot)));
        }
        catch (Exception ex)
        {
            fields.Add(new KeyValuePair<string, string>("digest_v9", "ошибка: " + ex.Message));
        }

        return fields;
    }
}