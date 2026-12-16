using DarkSpace.Audio;
using DarkSpace.Core.Audio;

namespace DarkSpace.Gameplay.Station;

// Звук шагов и дверей хаба (H1-минимум): тихие процедурные шаги/приземление локального игрока,
// мягкие звуки перехода между комнатой и коридором и створок шлюза «ШЛЮЗ 3». Всё идёт через
// AudioDirector.PlayHubCue (в headless — no-op); решение о необходимости звука принимает чистая
// логика DarkSpace.Core.Audio (HubFootstepTracker, HubRoomAudio, HubDoorAudioGate).
public partial class StationHubView
{
    private readonly HubFootstepTracker _footsteps = new();
    private readonly HubDoorAudioGate _hubDoorGate = new();

    /// <summary>Сбрасывает накопленную дистанцию шагов и кулдаун дверных звуков (спавн/старт/отмена).</summary>
    private void ResetHubAudioState()
    {
        _footsteps.Reset();
        _hubDoorGate.Reset();
    }

    private void UpdateHubFootsteps(float dt, float planarSpeed, bool grounded, float verticalSpeedBeforeMove, bool allowFootsteps)
    {
        if (!allowFootsteps)
        {
            _footsteps.Reset();
            return;
        }

        if (!_footsteps.Update(dt, planarSpeed, grounded, verticalSpeedBeforeMove, out HubFootstepEvent step))
        {
            return;
        }

        if (step.IsLanding)
        {
            AudioDirector.PlayHubCue(HubCue.StepLand, step.VolumeOffsetDb, step.PitchScale);
        }
        else
        {
            AudioDirector.PlayHubCue(HubCue.StepTile, step.VolumeOffsetDb, step.PitchScale, step.Variant);
        }
    }

    /// <summary>Продвигает кулдаун дверных звуков (вызывается каждый кадр прогулки).</summary>
    private void AdvanceHubDoorAudio(float dt)
    {
        _hubDoorGate.Advance(dt);
    }

    /// <summary>Звук перехода между комнатой и коридором (вход — мягкое открытие, выход — мягкое закрытие).</summary>
    private void PlayRoomTransitionCue(string previousRoomId, string nextRoomId)
    {
        HubDoorSoundKind cue = _hubDoorGate.TryTransition(previousRoomId, nextRoomId);
        if (cue != HubDoorSoundKind.None)
        {
            PlayHubDoorCue(cue);
        }
    }

    /// <summary>Звук створок шлюза «ШЛЮЗ 3» при смене цели (открыть/закрыть) с антиспамом.</summary>
    private void PlayGateMotionCue(bool wasOpenTarget, bool isOpenTarget)
    {
        HubDoorSoundKind cue = _hubDoorGate.TryGateMotion(wasOpenTarget, isOpenTarget);
        if (cue != HubDoorSoundKind.None)
        {
            PlayHubDoorCue(cue);
        }
    }

    /// <summary>Звук гермозатвора при посадке на корабль (шлюз принял посадку).</summary>
    private void PlayBoardingGateCue()
    {
        HubDoorSoundKind cue = _hubDoorGate.TryCue(HubDoorSoundKind.GateClose);
        if (cue != HubDoorSoundKind.None)
        {
            PlayHubDoorCue(cue);
        }
    }

    private static void PlayHubDoorCue(HubDoorSoundKind cue)
    {
        switch (cue)
        {
            case HubDoorSoundKind.DoorOpen:
                AudioDirector.PlayHubCue(HubCue.DoorOpen, -3f);
                break;
            case HubDoorSoundKind.DoorClose:
                AudioDirector.PlayHubCue(HubCue.DoorClose, -4f);
                break;
            case HubDoorSoundKind.GateOpen:
                AudioDirector.PlayHubCue(HubCue.GateOpen, -1f);
                break;
            case HubDoorSoundKind.GateClose:
                AudioDirector.PlayHubCue(HubCue.GateClose, -2f);
                break;
        }
    }
}
