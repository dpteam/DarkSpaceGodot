using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Net;

namespace DarkSpace.Gameplay.Ship;

public partial class SystemFlightView
{
    private Task _expeditionWrite = Task.CompletedTask;
    private long _checkpointRevision;
    private bool _checkpointFailed;

    // Прогулка меняет показатели каждый тик. Записываем итог при посадке в корабль или эвакуации.
    private void CheckpointExpedition(SimulationSnapshot snapshot)
    {
        if (_netMode == NetSessionMode.Off && !snapshot.Expedition.Outside
            && snapshot.Expedition.Revision != _checkpointRevision)
        {
            QueueExpeditionSave(snapshot);
        }
    }

    private async Task FlushExpeditionAsync()
    {
        if (_netMode != NetSessionMode.Off)
        {
            return;
        }

        await _expeditionWrite;
        // Явный выход посреди вылазки тоже сохраняет добычу и выработку узлов одним файлом.
        if (_client.Latest is { } snapshot && (snapshot.Expedition.Outside || _checkpointFailed
            || snapshot.Expedition.Revision != _checkpointRevision))
        {
            QueueExpeditionSave(snapshot);
            await _expeditionWrite;
        }
    }

    private void QueueExpeditionSave(SimulationSnapshot snapshot)
    {
        // Снимаем независимую копию на потоке симуляции. В фон уходит только запись.
        _checkpointRevision = snapshot.Expedition.Revision;
        _expeditionWrite = WriteExpeditionAsync(_expeditionWrite, GameContext.GetOrCreate(),
            _server.CaptureExpeditionSave(), snapshot.Credits);
    }

    private async Task WriteExpeditionAsync(
        Task previous, GameSession session, ExpeditionSaveState expedition, double credits)
    {
        // Быстрые перемещения стаков не должны писать одновременно в один временный файл.
        await previous;
        try
        {
            await Task.Run(() => session.SaveExpeditionAsync(expedition, credits));
            _checkpointFailed = false;
        }
        catch (Exception ex)
        {
            _checkpointFailed = true;
            Log.Warning("SystemFlightView", $"Ошибка автосохранения вылазки: {ex.Message}");
            if (!_leaving && Godot.GodotObject.IsInstanceValid(this) && IsInsideTree())
            {
                ShowMessage("Не удалось сохранить вылазку. Проверьте место на диске.");
            }
        }
    }
}
