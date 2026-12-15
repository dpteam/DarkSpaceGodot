using System;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Companion;
using DarkSpace.Core.Utils;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay.Companion;
using DarkSpace.UI.Gameplay.Companion;
using Godot;

namespace DarkSpace.Gameplay.Station;

// Редкий компаньон «Фанат Архитектора» в 3D-хабе станции: детерминированный тайник по
// (worldSeed, systemIndex), редкий спавн 1 из 19, вербовка по E и следование за игроком.
public partial class StationHubView
{
    private FanCompanionEncounter? _fanEncounter;
    private FanCompanionOverlay? _fanOverlay;
    private int _fanSystemIndex;
    private HubInteractable? _fanInteractable;

    private void BuildFanOverlay()
    {
        if (_hudLayer == null || _fanOverlay != null)
        {
            return;
        }

        var overlay = new FanCompanionOverlay
        {
            Name = "FanCompanionOverlay",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Active = false,
            PanelOrigin = new Vector2(FanCompanionOverlay.DefaultPanelX, 344.0f),
        };
        _hudLayer.AddChild(overlay);
        overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _fanOverlay = overlay;
    }

    private void SetupFanCompanion(ulong worldSeed, int systemIndex)
    {
        BuildFanOverlay();
        int safeSystem = Math.Max(0, systemIndex);
        if (_fanOverlay is { } overlay)
        {
            ulong chatSeed = SeedHelper.Combine(worldSeed, SeedHelper.FromString("fan-companion-hub-chat"), unchecked((ulong)(uint)safeSystem));
            overlay.Configure(chatSeed);
            overlay.Active = false;
        }

        TeardownFanCompanion(clearOverlay: false);
        if (_actors == null)
        {
            return;
        }

        var encounter = new FanCompanionEncounter { Name = "FanCompanionEncounter" };
        _actors.AddChild(encounter);
        encounter.Spoke += OnFanSpoke;
        encounter.Recruited += OnFanRecruited;
        encounter.Discovered += OnFanDiscovered;
        encounter.Configure(worldSeed, safeSystem, GameContext.FanCompanion);
        _fanEncounter = encounter;
        if (encounter.IsPresent)
        {
            string where = encounter.Hideout is { } hideout
                ? $"тайник «{hideout.Id}» ({hideout.RoomTitle})"
                : "следует за игроком";
            Log.Info("StationHub", $"Фанат Архитектора на станции: {where}.");
        }
    }

    private void TeardownFanCompanion(bool clearOverlay = true)
    {
        if (_fanEncounter is { } encounter)
        {
            encounter.Spoke -= OnFanSpoke;
            encounter.Recruited -= OnFanRecruited;
            encounter.Discovered -= OnFanDiscovered;
            if (GodotObject.IsInstanceValid(encounter))
            {
                encounter.QueueFree();
            }

            _fanEncounter = null;
        }

        _fanInteractable = null;
        if (clearOverlay && _fanOverlay != null)
        {
            _fanOverlay.Active = false;
        }
    }

    private void OnFanSpoke(string line)
    {
        _fanOverlay?.OnLine(line);
    }

    private void OnFanRecruited()
    {
        SetFanOverlayActive(true);
        AudioDirector.PlayUi(UiCue.Confirm, -2f);
    }

    private void OnFanDiscovered(FanHideout hideout)
    {
        Log.Info("StationHub", $"Обнаружен редкий фанат Архитектора: {hideout.RoomTitle} · {hideout.SpotDescription}.");
    }

    private void SetFanOverlayActive(bool active)
    {
        if (_fanOverlay != null)
        {
            _fanOverlay.Active = active;
        }
    }

    private void UpdateFanCompanion(float dt)
    {
        if (_fanEncounter is not { } fan || _player == null)
        {
            return;
        }

        fan.UpdatePlayer(_player.Position, _playerFacingYaw, Math.Clamp(dt, 0.0f, 0.05f));
        bool active = fan.IsRecruited && !_inputBlocked && !_guideOpen && !EmoteWheelOpen;
        SetFanOverlayActive(active);
    }

    private bool TryGetFanInteractable(out HubInteractable item)
    {
        if (_fanEncounter is { CanInteract: true, View: not null } fan)
        {
            Vector3 pos = fan.View.Position;
            _fanInteractable = new HubInteractable
            {
                Id = "npc:fan",
                Kind = HubInteractableKind.FanCompanion,
                Label = fan.CurrentPrompt,
                Position = pos,
                Radius = FanCompanionEncounter.InteractRadius,
            };
            item = _fanInteractable;
            return true;
        }

        _fanInteractable = null;
        item = null!;
        return false;
    }

    private void InteractWithFan()
    {
        if (_fanEncounter?.Interact() == true)
        {
            AudioDirector.PlayUi(UiCue.Click, -4f);
        }
    }
}
