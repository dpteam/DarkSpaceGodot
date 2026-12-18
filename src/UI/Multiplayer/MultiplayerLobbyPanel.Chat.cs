using System.Text;
using DarkSpace.Core.Chat;
using DarkSpace.Core.Network.Net;
using DarkSpace.UI.Gameplay.Hub;
using DarkSpace.UI.Menus;
using DarkSpace.UI.Net;
using Godot;

namespace DarkSpace.UI.Multiplayer;

/// <summary>
/// Чат-часть <see cref="MultiplayerLobbyPanel"/>: общий/экипаж/рядом/личка комнаты прямо в лобби,
/// до старта игры.
/// </summary>
/// <remarks>
/// Лобби остаётся одним экраном: чат — самодрисованный <see cref="DarkSpace.UI.Gameplay.Hub.HubChatOverlay"/>
/// поверх тех же панелей, без новых сцен. Сообщения идут через <see cref="NetSession.SendChat(string, ChatChannel, string?)"/> и
/// приходят обратно тем же <see cref="NetSession.ChatReceived"/>, историей комнаты; локальный
/// <see cref="HubChatAdapter"/> отвечает за каналы, кулдауны, команды и непрочитанное. Пока чат открыт,
/// клавиши лобби (роли, готовность, выход) не обрабатываются; Esc/B закрывают только чат.
/// </remarks>
public partial class MultiplayerLobbyPanel
{
    private HubChatOverlay? _chat;
    private bool _chatWelcomeShown;

    private void SetupLobbyChat()
    {
        _chat = new HubChatOverlay { Name = "LobbyChat" };
        AddChild(_chat);
        _chat.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _chat.Configure(
            ChatSurface.Lobby,
            NetSession.Instance?.WorldSeed ?? 0UL,
            MultiplayerSettings.PlayerName,
            CanOpenLobbyChat,
            BuildLobbyRosterLine);
    }

    private bool CanOpenLobbyChat()
    {
        NetSession? session = NetSession.Instance;
        return _open && Visible && !_leaving && session is { IsActive: true };
    }

    private string BuildLobbyRosterLine()
    {
        NetSession? session = NetSession.Instance;
        LobbyState? lobby = session?.Lobby;
        if (session is not { IsActive: true } || lobby?.Players is not { Count: > 0 } players)
        {
            return "В канале: только вы.";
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

    /// <summary>Приветствие чата при первом показе лобби (один раз за жизнь панели).</summary>
    private void NotifyLobbyChatOpened()
    {
        if (_chatWelcomeShown || _chat is null)
        {
            return;
        }

        _chatWelcomeShown = true;
        _chat.PushSystem("Лобби: общий канал комнаты. Y — чат, /help — команды, /w имя текст — личное сообщение.");
    }
}