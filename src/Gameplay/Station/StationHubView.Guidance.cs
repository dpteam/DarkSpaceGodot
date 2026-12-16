using System;
using DarkSpace.Core.UI;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Menus;
using Godot;

namespace DarkSpace.Gameplay.Station;

// «Режим СДВГ» в хабе станции: маркер/стрелка к следующей интерактивной точке (терминал/клерк или
// шлюз/корабль) и нижняя строка «Следующий шаг: … [E]». Логика выбора — в чистом ядре HubGuidance.
public partial class StationHubView
{
    private const float GuidanceMarkerHeight = 1.35f;
    private const float GuidanceBarY = 447.0f;
    private const float GuidanceBarMaxWidth = 460.0f;

    // Безопасная зона маркера: ниже шапки/подсказки/плашки, выше промпта [E] и строки шага.
    private static readonly GuidanceRect HubGuidanceRect = new(28.0, 104.0, 584.0, 268.0);

    private GuidanceOverlay? _guidanceOverlay;
    private bool _guidanceDockedMode;
    private bool _guidanceHasActiveMission;
    private bool _guidanceHasPendingOffer;
    private bool _guidanceHasOffers = true;

    /// <summary>
    /// Задаёт контекст ведения из контроллера UI: доковый ли это хаб, есть ли активный контракт,
    /// принятая заявка и предложения на доске. Не вызывается — хаб ведёт к терминалу контрактов.
    /// </summary>
    /// <param name="dockedMode">Хаб открыт поверх пристыкованного полёта.</param>
    /// <param name="hasActiveMission">У игрока есть активный контракт.</param>
    /// <param name="hasPendingOffer">В предрейсовом хабе контракт уже выбран.</param>
    /// <param name="hasOffers">На доске есть предложения контрактов.</param>
    public void SetGuidanceContext(bool dockedMode, bool hasActiveMission, bool hasPendingOffer, bool hasOffers)
    {
        _guidanceDockedMode = dockedMode;
        _guidanceHasActiveMission = hasActiveMission;
        _guidanceHasPendingOffer = hasPendingOffer;
        _guidanceHasOffers = hasOffers;
    }

    /// <summary>Создаёт оверлей ведения в слое HUD первым ребёнком (под штатным HUD хаба).</summary>
    private void SetupGuidanceUi()
    {
        if (_guidanceOverlay != null || _hudLayer == null)
        {
            return;
        }

        SettingsStore.EnsureLoaded();
        _guidanceOverlay = new GuidanceOverlay
        {
            Name = "HubGuidance",
            BarY = GuidanceBarY,
            BarMaxWidth = GuidanceBarMaxWidth,
            AccentColor = new Color(1.0f, 0.74f, 0.30f),
            MarkerColor = new Color(1.0f, 0.74f, 0.30f),
            Visible = false,
        };
        _hudLayer.AddChild(_guidanceOverlay);
        _guidanceOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _hudLayer.MoveChild(_guidanceOverlay, 0);
    }

    /// <summary>Прячет ведение, когда хаб не в режиме прогулки или открыт модальный оверлей/пауза.</summary>
    private void SyncGuidanceVisibility()
    {
        if (_guidanceOverlay is null)
        {
            return;
        }

        if (_phase != HubPhase.Roam || _inputBlocked || _guideOpen || EmoteWheelOpen || IsLaunching)
        {
            _guidanceOverlay.Clear();
        }
    }

    /// <summary>Пересчитывает шаг ведения и маркер цели в хабе по состоянию игрока и контракта.</summary>
    private void UpdateGuidance()
    {
        if (_guidanceOverlay is null)
        {
            return;
        }

        if (_phase != HubPhase.Roam || _inputBlocked || _guideOpen || EmoteWheelOpen || IsLaunching || _camera == null || _player == null)
        {
            _guidanceOverlay.Clear();
            return;
        }

        SettingsStore.EnsureLoaded();
        bool enabled = SettingsStore.Current.AdhdMode;
        bool goToShip = _guidanceHasActiveMission || _guidanceHasPendingOffer;
        string targetId = HubGuidance.ResolveDestinationId(goToShip, _guidanceHasOffers);
        HubInteractable? target = FindGuidanceInteractable(targetId);
        if (target is null)
        {
            _guidanceOverlay.Clear();
            return;
        }

        Vector3 playerPos = _player.Position;
        bool inRange = _currentInteractable != null
            && string.Equals(_currentInteractable.Id, target.Id, StringComparison.Ordinal);
        var input = new HubGuidanceInput
        {
            Enabled = enabled,
            DockedMode = _guidanceDockedMode,
            HasActiveMission = _guidanceHasActiveMission,
            HasPendingOffer = _guidanceHasPendingOffer,
            HasOffers = _guidanceHasOffers,
            ModalOpen = _inputBlocked,
            Launching = IsLaunching,
            PlayerX = playerPos.X,
            PlayerZ = playerPos.Z,
            HasTarget = true,
            TargetX = target.Position.X,
            TargetZ = target.Position.Z,
            TargetLabel = target.Label,
            InRange = inRange,
            Device = Controls.HintDevice,
            AsciiOnly = Controls.AsciiFallback,
        };
        GuidanceState state = HubGuidance.Evaluate(input);
        GuidanceMarker? marker = null;
        if (state.Visible)
        {
            Vector3 worldPoint = _hubRoot.ToGlobal(target.Position + new Vector3(0.0f, GuidanceMarkerHeight, 0.0f));
            Vector3 local = _camera.GlobalTransform.AffineInverse() * worldPoint;
            var cameraLocal = new GuidanceVec3(local.X, local.Y, -local.Z);
            marker = GuidanceProjection.Project(cameraLocal, _camera.Fov, 640.0, 480.0, HubGuidanceRect);
        }

        _guidanceOverlay.Present(state, marker, _elapsed);
    }

    private HubInteractable? FindGuidanceInteractable(string id)
    {
        for (int i = 0; i < _interactables.Count; i++)
        {
            if (string.Equals(_interactables[i].Id, id, StringComparison.Ordinal))
            {
                return _interactables[i];
            }
        }

        return null;
    }
}
