using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Surface;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Net;
using Godot;

namespace DarkSpace.Gameplay.Ship;

public partial class SystemFlightView
{
    private readonly InventoryPanel _inventoryPanel = new() { Name = "Inventory", Visible = false };
    private SurfaceWalkInput _lastWalkInput;
    private long _lastExpeditionNotice;
    private ulong _visibleCollectedMask;

    private void SetupInventory()
    {
        _hudLayer.AddChild(_inventoryPanel);
        _inventoryPanel.Requested += SendExpeditionAction;
        _inventoryPanel.Closed += () =>
        {
            Controls.Pop(InputContext.FlightModal);
            SyncHudOverlayPolicy();
        };
    }

    private void OpenInventory()
    {
        if (AnyModalOpen() || LatestSnapshot is not { Destroyed: false } snapshot)
        {
            return;
        }

        ReleaseFlightControls();
        _hudLayer.MoveChild(_inventoryPanel, -1);
        Controls.Push(InputContext.FlightModal);
        _inventoryPanel.Open(snapshot);
        SyncHudOverlayPolicy();
    }

    private void SendExpeditionAction(ExpeditionAction action, int index = 0, int amount = 0)
        => SendCommand(new ExpeditionCommand(1, _commandSequence++, action, index, amount));

    private void SyncExpedition(SimulationSnapshot snapshot)
    {
        ExpeditionSnapshot expedition = snapshot.Expedition;
        if (_inventoryPanel.IsOpen)
        {
            _inventoryPanel.ReadOnly = _netMode == NetSessionMode.Client
                && _netSession?.CanLocalPlayerUse(CommandType.Expedition) != true;
            _inventoryPanel.UpdateState(snapshot);
        }

        if (!expedition.Outside && _surfaceWalking)
        {
            _inventoryPanel.Close();
            ExitSurfaceWalk();
        }
        else if (expedition.Outside && !_surfaceWalking)
        {
            EnterSurfaceWalk();
        }

        if (_surfaceLayout is not null && _surfaceWorld is not null
            && _visibleCollectedMask != expedition.CollectedMask && snapshot.Landing.Phase == LandingPhase.Landed)
        {
            _visibleCollectedMask = expedition.CollectedMask;
            _surfacePresence.ResetExploration();
            for (int i = 0; i < _surfaceLayout.Points.Count; i++)
            {
                string id = _surfaceLayout.Points[i].Id;
                bool collected = (_visibleCollectedMask & (1UL << i)) != 0;
                if (collected)
                {
                    _surfacePresence.Exploration.MarkCollected(id);
                }

                _surfaceWorld.SetPoiCollected(id, collected);
            }
        }

        foreach (SimulationNotice notice in snapshot.Notices)
        {
            if (notice.Id <= _lastExpeditionNotice)
            {
                continue;
            }

            _lastExpeditionNotice = notice.Id;
            if (_surfaceWalking && notice.Code.StartsWith("expedition-", StringComparison.Ordinal))
            {
                _surfaceToast = notice.Text;
                _surfaceToastTimer = SurfaceToastSeconds;
                AudioDirector.PlayUi(notice.Kind == NoticeKind.Success ? UiCue.Confirm : UiCue.Denied, -4f);
            }
        }
    }

    private void SendWalkInput(SurfaceWalkInput input)
    {
        // В покое не перехватываем управление у второго участника и не шлём поворот одной камеры.
        if (input.MoveX == 0 && input.MoveForward == 0 && !input.JumpPressed)
        {
            input = default;
        }

        if (input == _lastWalkInput && !input.JumpPressed)
        {
            return;
        }

        _lastWalkInput = input with { JumpPressed = false };
        if (_netMode != NetSessionMode.Client || _netSession?.CanLocalPlayerUse(CommandType.SurfaceMove) == true)
        {
            SendCommand(new SurfaceMoveCommand(1, _commandSequence++, input));
        }
    }

    private SurfaceInteractTarget? FindSurfaceTarget(ExpeditionSnapshot expedition)
        => _surfaceLayout is null ? null : SurfaceInteraction.FindCandidate(_surfaceLayout,
            _surfacePresence.Exploration, expedition.Walker.X, expedition.Walker.Z);

    private string DescribeTarget(SurfaceInteractTarget target)
    {
        if (!target.Collectible || _surfaceLayout is null)
        {
            return target.Prompt;
        }

        SurfaceYield loot = SurfaceYield.Resolve(_surfaceLayout, SurfacePointIndex(target.Id));
        string name = $"{ItemDefs.GetById(loot.ItemId).Name} ×{loot.Count}";
        return loot.Tier == ToolTier.None
            ? $"Забрать · {name}"
            : $"{name} · {loot.Tier} · −{loot.EnergyCost} энергии";
    }

    private int SurfacePointIndex(string id)
    {
        if (_surfaceLayout is not null)
        {
            for (int i = 0; i < _surfaceLayout.Points.Count; i++)
            {
                if (_surfaceLayout.Points[i].Id == id)
                {
                    return i;
                }
            }
        }

        return -1;
    }
}
