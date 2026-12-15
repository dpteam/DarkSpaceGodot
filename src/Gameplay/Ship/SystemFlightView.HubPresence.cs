using System;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay.Station;
using DarkSpace.UI.Net;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Кооп-присутствие в доковом хабе станции: локальная поза уходит в NetSession.SendHubPresence
// ~10 Гц, входящие hub_presence/hub_presence(left) обновляют удалённых колобков в StationHubView.
public partial class SystemFlightView
{
    private const float HubPresenceSendInterval = 0.1f;

    private bool _hubPresenceSubscribed;
    private float _hubPresenceTimer;

    private void OpenHubPresence()
    {
        _hubPresenceTimer = 0f;
        NetSession? net = _netSession;
        if (net is null || !net.IsActive || _netMode == NetSessionMode.Off)
        {
            return;
        }

        if (!_hubPresenceSubscribed)
        {
            net.HubPresenceReceived += OnHubPresenceReceived;
            net.HubPresenceLeft += OnHubPresenceLeft;
            _hubPresenceSubscribed = true;
        }

        SendLocalHubPresence();
    }

    private void UpdateHubPresence(double delta)
    {
        if (!_hubPresenceSubscribed || _hubPauseOpen || _dockedHub is null || !_dockedHub.IsPlaying)
        {
            return;
        }

        _hubPresenceTimer += (float)delta;
        if (_hubPresenceTimer < HubPresenceSendInterval)
        {
            return;
        }

        _hubPresenceTimer = 0f;
        SendLocalHubPresence();
    }

    private void SendLocalHubPresence()
    {
        NetSession? net = _netSession;
        StationHubView? hub = _dockedHub;
        if (net is null || hub is null || !net.IsActive || !_dockedHubOpen || !hub.IsPlaying)
        {
            return;
        }

        var position = hub.LocalPlayerPosition;
        _ = net.SendHubPresence(position.X, position.Y, position.Z, hub.LocalPlayerYaw, hub.LocalEmoteId);
    }

    private void CloseHubPresence()
    {
        NetSession? net = _netSession;
        if (net is not null && net.IsActive)
        {
            net.SendHubPresenceLeft();
        }

        if (_hubPresenceSubscribed && net is not null)
        {
            net.HubPresenceReceived -= OnHubPresenceReceived;
            net.HubPresenceLeft -= OnHubPresenceLeft;
        }

        _hubPresenceSubscribed = false;
        _hubPresenceTimer = 0f;

        if (_dockedHub != null && GodotObject.IsInstanceValid(_dockedHub))
        {
            _dockedHub.ClearRemotePlayers();
        }
    }

    private void OnHubPresenceReceived(HubPresenceEvent presence)
    {
        if (presence.Left || presence.PlayerId <= 0)
        {
            return;
        }

        if (_netSession is { } net && net.LocalPlayerId == presence.PlayerId)
        {
            return;
        }

        if (_dockedHub is { IsPlaying: true } hub)
        {
            hub.UpsertRemotePlayer(
                presence.PlayerId,
                presence.Name,
                (float)presence.X,
                (float)presence.Y,
                (float)presence.Z,
                (float)presence.Yaw,
                presence.Anim);
        }
    }

    private void OnHubPresenceLeft(HubPresenceEvent presence)
    {
        if (_dockedHub is { IsPlaying: true } hub && presence.PlayerId > 0)
        {
            hub.RemoveRemotePlayer(presence.PlayerId);
        }
    }
}
