using System;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Emotes;
using DarkSpace.Core.Input;
using DarkSpace.UI.Gameplay.Emotes;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.Gameplay.Station;

// Колесо эмоций в 3D-хабе станции: удержание V открывает радиальное меню,
// выбор запускает процедурную анимацию колобка-игрока (PoseRig + оверрайды ниже).
public partial class StationHubView
{
    private EmoteWheelPanel? _emoteWheel;
    private bool _emoteWheelWasOpen;
    private float _emoteWheelGuard;
    private string _activeEmoteId = string.Empty;
    private float _emoteElapsed;
    private float _emoteDuration;

    /// <summary>Открыто ли сейчас колесо эмоций.</summary>
    public bool EmoteWheelOpen => _emoteWheel is { IsOpen: true };

    /// <summary>Идёт ли сейчас проигрывание выбранной эмоции.</summary>
    public bool EmotePlaying => _activeEmoteId.Length > 0;

    /// <summary>Id проигрываемой эмоции (пусто, если нет).</summary>
    public string ActiveEmoteId => _activeEmoteId;

    private void BuildEmoteWheel()
    {
        if (_hudLayer == null || _emoteWheel != null)
        {
            return;
        }

        var wheel = new EmoteWheelPanel { Name = "EmoteWheel" };
        _hudLayer.AddChild(wheel);
        wheel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        wheel.EmoteChosen += OnHubEmoteChosen;
        _emoteWheel = wheel;
    }

    private void OnHubEmoteChosen(EmoteDefinition emote)
    {
        StartEmote(emote);
    }

    /// <summary>Запускает процедурную анимацию эмоции у игрока (видна в 3D-хабе).</summary>
    public void StartEmote(EmoteDefinition emote)
    {
        _activeEmoteId = emote.Id;
        _emoteElapsed = 0f;
        _emoteDuration = (float)Math.Max(0.5, emote.DurationSeconds);
    }

    /// <summary>Сбрасывает проигрывание эмоции и закрывает колесо (при старте/отмене/паузе).</summary>
    public void ResetEmoteState()
    {
        _activeEmoteId = string.Empty;
        _emoteElapsed = 0f;
        _emoteDuration = 0f;
        if (_emoteWheel is { IsOpen: true } wheel)
        {
            wheel.Cancel();
        }

        _emoteWheelWasOpen = false;
        _emoteWheelGuard = 0f;
    }

    private void UpdateEmoteWheelInput(float dt)
    {
        if (_emoteWheelGuard > 0f)
        {
            _emoteWheelGuard = MathF.Max(0f, _emoteWheelGuard - dt);
        }

        if (_emoteWheel is not { } wheel)
        {
            return;
        }

        bool open = wheel.IsOpen;
        if (_emoteWheelWasOpen && !open)
        {
            // Колесо только что закрылось (выбор/Esc): не даём этому же нажатию открыть паузу/диалог.
            _emoteWheelGuard = 0.18f;
        }

        if (open)
        {
            if (!Controls.IsPressed(InputAction.EmoteWheel))
            {
                wheel.Confirm();
            }
        }
        else if (_phase == HubPhase.Roam && !_inputBlocked && !_guideOpen && _emoteWheelGuard <= 0f
            && Controls.AppFocused && Controls.In(InputContext.StationRoam)
            && Controls.PressedOnce(InputAction.EmoteWheel))
        {
            wheel.Open();
            AudioDirector.PlayUi(UiCue.PanelOpen, -6f);
        }

        _emoteWheelWasOpen = wheel.IsOpen;
    }

    private void UpdateEmotePlayback(float dt, bool moving)
    {
        if (_activeEmoteId.Length == 0)
        {
            return;
        }

        if (moving || _inputBlocked || _guideOpen || EmoteWheelOpen)
        {
            _activeEmoteId = string.Empty;
            _emoteElapsed = 0f;
            return;
        }

        _emoteElapsed += MathF.Min(dt, 0.05f);
        if (_emoteElapsed >= _emoteDuration)
        {
            _activeEmoteId = string.Empty;
            _emoteElapsed = 0f;
        }
    }

    // Накладывает позу эмоции поверх базовой анимации PoseRig (после её вызова для игрока).
    private void ApplyEmotePose(CrewRig rig)
    {
        if (_activeEmoteId.Length == 0)
        {
            return;
        }

        EmoteDefinition? emote = EmoteCatalog.FindById(_activeEmoteId);
        if (emote == null || _emoteDuration <= 0f)
        {
            return;
        }

        float u = Mathf.Clamp(_emoteElapsed / _emoteDuration, 0f, 1f);
        float w = Mathf.Min(1f, u * 6f) * Mathf.Min(1f, (1f - u) * 4f);
        ApplyEmotePoseCore(rig, emote, _emoteElapsed, w);
    }

    // Общая процедурная поза эмоции: используется локальным игроком и удалёнными игроками (кооп-присутствие).
    private void ApplyEmotePoseCore(CrewRig rig, EmoteDefinition emote, float t, float w)
    {
        void SetArmL(Vector3 rot) => rig.ArmL.Rotation = rig.ArmL.Rotation.Lerp(rot, w);
        void SetArmR(Vector3 rot) => rig.ArmR.Rotation = rig.ArmR.Rotation.Lerp(rot, w);
        void SetLegL(Vector3 rot) => rig.LegL.Rotation = rig.LegL.Rotation.Lerp(rot, w);
        void SetLegR(Vector3 rot) => rig.LegR.Rotation = rig.LegR.Rotation.Lerp(rot, w);
        void SetTorso(Vector3 pos, Vector3 rot)
        {
            rig.Torso.Position = rig.Torso.Position.Lerp(pos, w);
            rig.Torso.Rotation = rig.Torso.Rotation.Lerp(rot, w);
        }

        switch (emote.Kind)
        {
            case EmoteAnimationKind.Wave:
            {
                float swing = Mathf.Sin(t * 11f);
                SetArmR(new Vector3(-2.45f + (0.16f * swing), 0f, 0.55f + (0.30f * swing)));
                SetArmL(new Vector3(0.02f, 0f, -0.22f));
                SetTorso(new Vector3(0f, 0.035f * Mathf.Abs(Mathf.Sin(t * 4.5f)), 0f), new Vector3(0.02f, 0.07f, 0.05f * Mathf.Sin(t * 5.5f)));
                break;
            }

            case EmoteAnimationKind.Bow:
                SetTorso(new Vector3(0f, -0.09f, 0f), new Vector3(0.78f, 0f, 0f));
                SetArmL(new Vector3(0.32f, 0f, -0.16f));
                SetArmR(new Vector3(0.32f, 0f, 0.16f));
                SetLegL(Vector3.Zero);
                SetLegR(Vector3.Zero);
                break;

            case EmoteAnimationKind.Dance:
            {
                float ph = t * 7.5f;
                float s = Mathf.Sin(ph);
                SetArmL(new Vector3(-2.30f + (0.45f * s), 0f, -0.65f - (0.22f * s)));
                SetArmR(new Vector3(-2.30f - (0.45f * s), 0f, 0.65f + (0.22f * s)));
                SetLegL(new Vector3(0.38f * s, 0f, 0f));
                SetLegR(new Vector3(-0.38f * s, 0f, 0f));
                SetTorso(
                    new Vector3(0f, 0.06f * Mathf.Abs(s), 0f),
                    new Vector3(0.05f, 0.50f * Mathf.Sin(ph * 0.5f), 0.26f * s));
                rig.Root.Position += Vector3.Up * (0.10f * Mathf.Abs(s) * w);
                break;
            }

            case EmoteAnimationKind.Salute:
                SetArmR(new Vector3(-2.72f, 0.22f, 0.34f));
                SetArmL(new Vector3(0.03f, 0f, -0.16f));
                SetTorso(new Vector3(0f, -0.015f, 0f), new Vector3(-0.04f, 0f, 0f));
                SetLegL(Vector3.Zero);
                SetLegR(Vector3.Zero);
                break;

            case EmoteAnimationKind.Pray:
            {
                float sway = Mathf.Sin(t * 2.4f);
                SetArmL(new Vector3(-1.55f + (0.06f * sway), -0.24f, -0.26f));
                SetArmR(new Vector3(-1.55f + (0.06f * sway), 0.24f, 0.26f));
                SetTorso(new Vector3(0f, -0.025f, 0f), new Vector3(0.14f + (0.04f * sway), 0f, 0.03f * sway));
                break;
            }

            case EmoteAnimationKind.Laugh:
            {
                float shake = Mathf.Sin(t * 12f);
                SetArmL(new Vector3(-1.02f, 0f, -0.5f));
                SetArmR(new Vector3(-1.02f, 0f, 0.5f));
                SetTorso(
                    new Vector3(0f, 0.035f * Mathf.Abs(shake), 0f),
                    new Vector3(-0.12f + (0.12f * shake), 0.06f * Mathf.Sin(t * 6f), 0.05f * Mathf.Sin(t * 6f)));
                SetLegL(new Vector3(0.10f * shake, 0f, 0f));
                SetLegR(new Vector3(-0.10f * shake, 0f, 0f));
                break;
            }

            case EmoteAnimationKind.Point:
            {
                float stab = Mathf.Sin(t * 7f);
                SetArmR(new Vector3(-1.58f + (0.05f * stab), 0f, 0.08f));
                SetArmL(new Vector3(0.05f, 0f, -0.20f));
                SetTorso(new Vector3(0f, 0f, 0f), new Vector3(0.04f, 0.22f, 0f));
                break;
            }

            case EmoteAnimationKind.Facepalm:
            {
                float shake = Mathf.Sin(t * 3.4f);
                SetArmR(new Vector3(-2.62f, -0.20f, 0.42f));
                SetArmL(new Vector3(0.05f, 0f, -0.20f));
                SetTorso(new Vector3(0f, -0.03f, 0f), new Vector3(0.22f, 0.14f * shake, 0.03f * shake));
                SetLegL(Vector3.Zero);
                SetLegR(Vector3.Zero);
                break;
            }
        }

        rig.AntennaLight.Scale = Vector3.One * (1.0f + (0.35f * w * Mathf.Abs(Mathf.Sin(t * 9f))));
    }
}
