using System.Text;
using DarkSpace.Core.Chat;
using DarkSpace.Core.Input;
using DarkSpace.Core.Network.Net;
using DarkSpace.Gameplay.Station;
using DarkSpace.UI.Input;
using DarkSpace.UI.Menus;
using DarkSpace.UI.Net;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>
/// Чат-часть <see cref="StationHubController"/>: компактная плашка чата в свободной зоне HUD и
/// модальная панель, которая на время ввода блокирует прогулку по станции.
/// </summary>
/// <remarks>
/// Контроллер остаётся единственным владельцем модального контекста <see cref="InputContext.StationModal"/>:
/// при открытии чата он скрывает плашки хаба и вызывает <see cref="StationHubView.SetInputBlocked"/>(true),
/// при закрытии возвращает управление — так же, как для диалога/доски/верфи. Сам чат живёт на слое
/// UI хаба и не создаёт новых сцен, поэтому станция, лобби и полёт остаются одним миром.
/// </remarks>
public sealed partial class StationHubController
{
    private HubChatOverlay? _chat;

    /// <summary>Открыта ли панель чата станции (для интеграционных проверок).</summary>
    public bool IsChatOpen => _chat is { IsOpen: true };

    /// <summary>Чат станции (для отладки/интеграции; может быть <see langword="null"/> после Dispose).</summary>
    public HubChatOverlay? ChatOverlay => _chat;

    private void SetupHubChat()
    {
        _chat = new HubChatOverlay { Name = "HubChat" };
        _uiLayer.AddChild(_chat);
        _chat.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _chat.ChatStateChanged += OnHubChatStateChanged;
        _chat.Configure(
            ChatSurface.StationHub,
            _worldSeed,
            MultiplayerSettings.PlayerName,
            CanOpenHubChat,
            BuildHubChatRoster);

        string station = string.IsNullOrWhiteSpace(_stationName) ? "станция" : "«" + _stationName + "»";
        _chat.PushSystem(
            "Канал станции " + station + " открыт. " + Controls.Prompt(InputAction.FlightChat)
            + " — чат, /help — команды, /w имя текст — личное сообщение.");
    }

    private bool CanOpenHubChat()
        => !_disposed
            && GodotObject.IsInstanceValid(_hub)
            && _hub.IsPlaying
            && !_hub.IsInputBlocked
            && !_hub.IsLaunching
            && Controls.In(InputContext.StationRoam);

    private void OnHubChatStateChanged(bool open)
    {
        if (_disposed)
        {
            return;
        }

        if (open)
        {
            _hub.SetInputBlocked(true);
            Controls.Push(InputContext.StationModal);
            _lifeOverlay.HideOverlay();
            _info.Visible = false;
            return;
        }

        if (Controls.In(InputContext.StationModal))
        {
            Controls.Pop(InputContext.StationModal);
        }

        if (_hub.IsPlaying && !_hub.IsLaunching)
        {
            _hub.SetInputBlocked(false);
        }

        _info.Visible = true;
        Refresh(force: true);
    }

    /// <summary>Строка состава канала для <c>/who</c>: игроки лобби в сети, иначе только вы.</summary>
    private string BuildHubChatRoster()
    {
        NetSession? session = NetSession.Instance;
        LobbyState? lobby = session?.Lobby;
        if (session is not { IsActive: true } || lobby?.Players is not { Count: > 0 } players)
        {
            return "В канале: только вы (" + MultiplayerSettings.PlayerName + ").";
        }

        var builder = new StringBuilder("В канале: ");
        for (int i = 0; i < players.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(", ");
            }

            builder.Append(players[i].Name);
            if (players[i].PlayerId == session.LocalPlayerId)
            {
                builder.Append(" (вы)");
            }
        }

        builder.Append('.');
        return builder.ToString();
    }

    /// <summary>
    /// Закрывает чат без события для уже закрывающейся сцены: снимает модальный контекст, отписывает
    /// обработчик и освобождает оверлей. Повторный вызов безопасен.
    /// </summary>
    private void CloseHubChatForTeardown()
    {
        HubChatOverlay? chat = _chat;
        _chat = null;
        if (chat is null)
        {
            return;
        }

        bool wasOpen = chat.IsOpen;
        chat.AbandonChat();
        chat.ChatStateChanged -= OnHubChatStateChanged;
        if (wasOpen && Controls.In(InputContext.StationModal))
        {
            Controls.Pop(InputContext.StationModal);
        }

        if (GodotObject.IsInstanceValid(chat))
        {
            chat.QueueFree();
        }
    }
}