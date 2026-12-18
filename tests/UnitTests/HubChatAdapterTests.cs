using System;
using System.Collections.Generic;
using DarkSpace.Core.Chat;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Unit-тесты адаптера чата станционного хаба и сетевого лобби: набор каналов, переключение,
/// прокрутка истории, слэш-команды, валидация адресата/канала, антиспам, локальное эхо и
/// маршрутизация сетевых сообщений. Godot не требуется.
/// </summary>
public sealed class HubChatAdapterTests
{
    [Fact]
    public void LobbyChannels_ExcludeOnboard_AndCycleSkipsIt()
    {
        var lobby = new HubChatAdapter(ChatSurface.Lobby, 2, "Ann", 7UL);
        Assert.True(lobby.IsOnline);
        Assert.Equal(5, lobby.Channels.Count);
        Assert.DoesNotContain(ChatChannel.Onboard, lobby.Channels);
        Assert.Contains(ChatChannel.Crew, lobby.Channels);
        Assert.Contains(ChatChannel.Direct, lobby.Channels);

        lobby.SetChannel(ChatChannel.Direct);
        Assert.Equal(ChatChannel.Direct, lobby.Model.ActiveChannel);
        lobby.CycleChannel(1);
        Assert.Equal(ChatChannel.System, lobby.Model.ActiveChannel);
        lobby.CycleChannel(1);
        Assert.Equal(ChatChannel.General, lobby.Model.ActiveChannel);
        lobby.CycleChannel(-1);
        Assert.Equal(ChatChannel.System, lobby.Model.ActiveChannel);

        lobby.SetChannel(ChatChannel.Onboard);
        Assert.Equal(ChatChannel.General, lobby.Model.ActiveChannel);
    }

    [Fact]
    public void HubChannels_IncludeOnboardOnlyOffline()
    {
        var hub = new HubChatAdapter(ChatSurface.StationHub, 1, "Пилот", 7UL);
        Assert.False(hub.IsOnline);
        Assert.Equal(6, hub.Channels.Count);
        Assert.Contains(ChatChannel.Onboard, hub.Channels);

        hub.SetChannel(ChatChannel.Onboard);
        Assert.Equal(ChatChannel.Onboard, hub.Model.ActiveChannel);

        hub.IsOnline = true;
        Assert.Equal(5, hub.Channels.Count);
        Assert.Equal(ChatChannel.General, hub.Model.ActiveChannel);
    }

    [Fact]
    public void Scroll_ClampsToFormattedHistory_AndResetsOnChannelSwitch()
    {
        var hub = new HubChatAdapter(ChatSurface.StationHub, 1, "Пилот", 11UL)
        {
            VisibleLines = 3,
            CharsPerLine = 24,
        };

        for (int i = 0; i < 30; i++)
        {
            hub.AddSystem("строка истории номер " + i, i, ChatChannel.General);
        }

        int expectedMax = hub.MaxScroll;
        Assert.True(expectedMax > 0);
        hub.ScrollBy(1000);
        Assert.Equal(expectedMax, hub.Model.ScrollOffset);
        hub.ScrollBy(-1000);
        Assert.Equal(0, hub.Model.ScrollOffset);

        hub.ScrollBy(4);
        Assert.True(hub.Model.ScrollOffset > 0);
        hub.SetChannel(ChatChannel.Crew);
        Assert.Equal(0, hub.Model.ScrollOffset);
        Assert.Equal(0, hub.MaxScroll);
    }

    [Fact]
    public void Submit_RejectsEmptySystemAndDirectWithoutCommand()
    {
        var hub = new HubChatAdapter(ChatSurface.StationHub, 1, "Пилот", 3UL);
        Assert.Equal(HubChatSubmitKind.Rejected, hub.Submit("   \r\n ", 1.0).Kind);
        Assert.Contains("Пустое", hub.Notice, StringComparison.Ordinal);

        hub.SetChannel(ChatChannel.System);
        HubChatSubmitResult system = hub.Submit("привет", 2.0);
        Assert.Equal(HubChatSubmitKind.Rejected, system.Kind);
        Assert.Contains("только для чтения", system.Notice, StringComparison.Ordinal);

        // Команда смены канала работает даже с вкладки «Система».
        Assert.True(hub.Submit("/channel общий", 2.5).IsLocalCommand);
        Assert.Equal(ChatChannel.General, hub.Model.ActiveChannel);
        hub.SetChannel(ChatChannel.System);

        hub.SetChannel(ChatChannel.Direct);
        HubChatSubmitResult direct = hub.Submit("привет", 3.0);
        Assert.Equal(HubChatSubmitKind.Rejected, direct.Kind);
        Assert.Contains("/w", direct.Notice, StringComparison.Ordinal);
    }

    [Fact]
    public void Submit_HandlesLocalCommands_AndKeepsChatOpen()
    {
        var hub = new HubChatAdapter(ChatSurface.StationHub, 1, "Пилот", 5UL)
        {
            RosterLine = () => "В канале: тест.",
        };

        HubChatSubmitResult help = hub.Submit("/help", 1.0);
        Assert.True(help.IsLocalCommand);
        Assert.False(help.ShouldClose);
        Assert.True(hub.Model.Channel(ChatChannel.General).Count >= ChatFormatter.HelpLines().Count);

        Assert.True(hub.Submit("/channel экипаж", 2.0).IsLocalCommand);
        Assert.Equal(ChatChannel.Crew, hub.Model.ActiveChannel);

        Assert.True(hub.Submit("/filter off", 3.0).IsLocalCommand);
        Assert.False(hub.Model.FilterEnabled);

        Assert.True(hub.Submit("/who", 4.0).IsLocalCommand);
        Assert.Equal("В канале: тест.", LastText(hub, ChatChannel.Crew));

        Assert.True(hub.Submit("/ping", 5.0).IsLocalCommand);
        Assert.Contains("Понг", LastText(hub, ChatChannel.Crew), StringComparison.Ordinal);

        Assert.True(hub.Submit("/echo тест", 6.0).IsLocalCommand);
        Assert.Contains("ЭХО: тест", LastText(hub, ChatChannel.Crew), StringComparison.Ordinal);

        Assert.True(hub.Submit("/clear", 7.0).IsLocalCommand);
        Assert.Single(hub.Model.Channel(ChatChannel.Crew).Messages);
        Assert.Equal("Канал очищен.", LastText(hub, ChatChannel.Crew));

        Assert.True(hub.Submit("/channel nowhere", 8.0).IsLocalCommand);
        Assert.Equal(ChatChannel.Crew, hub.Model.ActiveChannel);
        Assert.Contains("Каналы", hub.ActiveNotice(8.0), StringComparison.Ordinal);

        Assert.Equal(HubChatSubmitKind.Rejected, hub.Submit("/me", 9.0).Kind);
        Assert.Contains("/me", hub.Notice, StringComparison.Ordinal);
        Assert.Equal(HubChatSubmitKind.Rejected, hub.Submit("/ai", 10.0).Kind);
        Assert.Equal(HubChatSubmitKind.Rejected, hub.Submit("/w Ann", 11.0).Kind);
    }

    [Fact]
    public void Submit_LocalMessage_EchoesAndAddsAiReply()
    {
        var hub = new HubChatAdapter(ChatSurface.StationHub, 1, "Пилот", 13UL);
        HubChatSubmitResult result = hub.Submit("Привет, Вестник!", 1.0);
        Assert.Equal(HubChatSubmitKind.LocalMessage, result.Kind);
        Assert.True(result.ShouldClose);
        Assert.False(result.NeedsNetwork);
        Assert.Equal("Привет, Вестник!", result.Text);
        Assert.Equal(ChatChannel.General, result.Channel);

        ChatMessage echo = hub.Model.Channel(ChatChannel.General).Messages[^1];
        Assert.Equal("Привет, Вестник!", echo.Text);
        Assert.Equal("Пилот", echo.FromName);
        Assert.Contains(hub.Model.Channel(ChatChannel.Onboard).Messages, m => m.Kind == ChatMessageKind.Ai);

        HubChatSubmitResult emote = hub.Submit("/me машет рукой", 10.0);
        Assert.Equal(HubChatSubmitKind.LocalMessage, emote.Kind);
        ChatMessage last = hub.Model.Channel(ChatChannel.General).Messages[^1];
        Assert.True(last.Emote);
        Assert.Equal("машет рукой", last.Text);

        HubChatSubmitResult whisper = hub.Submit("/w Bob привет", 20.0);
        Assert.True(whisper.IsLocalCommand);
        Assert.Contains("некому шептать", LastText(hub, ChatChannel.General), StringComparison.Ordinal);
        Assert.Equal(3, hub.Input.HistoryCount);
    }

    [Fact]
    public void Submit_RespectsCooldownDuplicateAndBurst()
    {
        var hub = new HubChatAdapter(ChatSurface.StationHub, 1, "Пилот", 17UL);
        Assert.True(hub.Submit("первое", 1.0).Accepted);

        HubChatSubmitResult cooldown = hub.Submit("второе", 1.1);
        Assert.Equal(HubChatSubmitKind.Rejected, cooldown.Kind);
        Assert.Contains("Слишком часто", cooldown.Notice, StringComparison.Ordinal);

        HubChatSubmitResult duplicate = hub.Submit("первое", 1.2);
        Assert.Equal(HubChatSubmitKind.Rejected, duplicate.Kind);
        Assert.Contains("повторяйте", duplicate.Notice, StringComparison.Ordinal);

        Assert.True(hub.Submit("третье", 2.0).Accepted);
        Assert.True(hub.Submit("четвёртое", 3.0).Accepted);
        Assert.True(hub.Submit("пятое", 4.0).Accepted);
        Assert.True(hub.Submit("шестое", 5.0).Accepted);
        Assert.True(hub.Submit("седьмое", 6.0).Accepted);
        HubChatSubmitResult burst = hub.Submit("восьмое", 7.0);
        Assert.Equal(HubChatSubmitKind.Rejected, burst.Kind);
        Assert.Contains("Слишком много", burst.Notice, StringComparison.Ordinal);
    }

    [Fact]
    public void Submit_NetworkMessages_AreValidatedAndRouted()
    {
        var lobby = new HubChatAdapter(ChatSurface.Lobby, 2, "Ann", 19UL);
        HubChatSubmitResult general = lobby.Submit("привет", 1.0);
        Assert.Equal(HubChatSubmitKind.NetworkMessage, general.Kind);
        Assert.True(general.NeedsNetwork);
        Assert.True(general.ShouldClose);
        Assert.Equal("привет", general.Text);
        Assert.Equal(ChatChannel.General, general.Channel);
        Assert.Equal(string.Empty, general.ToName);
        Assert.Empty(lobby.Model.Channel(ChatChannel.General).Messages);

        HubChatSubmitResult whisper = lobby.Submit("/w Bob секрет", 2.0);
        Assert.Equal(HubChatSubmitKind.NetworkMessage, whisper.Kind);
        Assert.Equal("секрет", whisper.Text);
        Assert.Equal(ChatChannel.Direct, whisper.Channel);
        Assert.Equal("Bob", whisper.ToName);

        HubChatSubmitResult emote = lobby.Submit("/me машет", 3.0);
        Assert.Equal(HubChatSubmitKind.NetworkMessage, emote.Kind);
        Assert.Equal("/me машет", emote.Text);
        Assert.Equal(ChatChannel.General, emote.Channel);
    }

    [Fact]
    public void Submit_NewsAndAi_AreDeterministicFromSeed()
    {
        var first = new HubChatAdapter(ChatSurface.StationHub, 1, "Пилот", 42UL);
        var second = new HubChatAdapter(ChatSurface.StationHub, 1, "Пилот", 42UL);

        Assert.True(first.Submit("/news", 1.0).IsLocalCommand);
        Assert.True(second.Submit("/news", 1.0).IsLocalCommand);
        Assert.Equal(ChatChannel.Onboard, first.Model.ActiveChannel);
        Assert.Equal(
            LastText(first, ChatChannel.Onboard),
            LastText(second, ChatChannel.Onboard));

        Assert.True(first.Submit("/ai где док?", 2.0).IsLocalCommand);
        Assert.True(second.Submit("/ai где док?", 2.0).IsLocalCommand);
        Assert.Equal(
            LastText(first, ChatChannel.Onboard),
            LastText(second, ChatChannel.Onboard));
        Assert.Contains(first.Model.Channel(ChatChannel.Onboard).Messages, m => m.Kind == ChatMessageKind.Ai);
        Assert.Contains(first.Model.Channel(ChatChannel.Onboard).Messages, m => m.Kind == ChatMessageKind.News);
    }

    [Fact]
    public void Submit_NewsOnline_GoesToActiveChannelWithoutOnboardTab()
    {
        var lobby = new HubChatAdapter(ChatSurface.Lobby, 2, "Ann", 23UL);
        HubChatSubmitResult result = lobby.Submit("/news", 1.0);
        Assert.True(result.IsLocalCommand);
        Assert.Equal(ChatChannel.General, lobby.Model.ActiveChannel);
        Assert.Contains("ВЕСТНИК · НОВОСТИ", LastText(lobby, ChatChannel.General), StringComparison.Ordinal);
        Assert.Empty(lobby.Model.Channel(ChatChannel.Onboard).Messages);
    }

    [Fact]
    public void NetworkMessages_MapSystemEmoteAndOnboard()
    {
        var lobby = new HubChatAdapter(ChatSurface.Lobby, 2, "Ann", 29UL);
        lobby.AddNetworkMessage(false, ChatChannel.Crew, 1, "Host", "/me машет", 1.0);
        ChatMessage emote = lobby.Model.Channel(ChatChannel.Crew).Messages[^1];
        Assert.True(emote.Emote);
        Assert.Equal("машет", emote.Text);
        Assert.Equal(ChatMessageKind.Crew, emote.Kind);

        lobby.AddNetworkMessage(true, ChatChannel.General, 0, string.Empty, "Bob в комнате", 2.0);
        Assert.Equal("Bob в комнате", LastText(lobby, ChatChannel.System));
        Assert.Equal(ChatMessageKind.System, lobby.Model.Channel(ChatChannel.System).Messages[^1].Kind);

        lobby.AddNetworkMessage(false, ChatChannel.Onboard, 1, "Host", "борт", 3.0);
        Assert.Equal("борт", LastText(lobby, ChatChannel.General));

        int before = lobby.Model.Channel(ChatChannel.General).Count;
        lobby.AddNetworkMessage(false, ChatChannel.General, 1, "Host", "   ", 4.0);
        Assert.Equal(before, lobby.Model.Channel(ChatChannel.General).Count);
    }

    [Fact]
    public void Unread_CountsOnlyWhileClosedOrOtherChannel()
    {
        var lobby = new HubChatAdapter(ChatSurface.Lobby, 2, "Ann", 31UL);
        lobby.AddNetworkMessage(false, ChatChannel.General, 1, "Host", "раз", 1.0);
        Assert.Equal(1, lobby.Model.UnreadTotal);

        lobby.Open(2.0);
        Assert.Equal(0, lobby.Model.UnreadTotal);
        lobby.AddNetworkMessage(false, ChatChannel.General, 1, "Host", "два", 3.0);
        Assert.Equal(0, lobby.Model.UnreadTotal);

        lobby.AddNetworkMessage(false, ChatChannel.Crew, 1, "Host", "экипаж", 4.0);
        Assert.Equal(1, lobby.Model.UnreadTotal);
        lobby.CycleChannel(1);
        Assert.Equal(ChatChannel.Crew, lobby.Model.ActiveChannel);
        Assert.Equal(0, lobby.Model.UnreadTotal);
        lobby.Close();
        Assert.False(lobby.IsOpen);
    }

    [Fact]
    public void QuickPhrases_CycleWraps_AndSubmitLocally()
    {
        var hub = new HubChatAdapter(ChatSurface.StationHub, 1, "Пилот", 37UL);
        Assert.Equal(ChatFormatter.QuickPhrases.Count, hub.QuickPhraseCount);
        Assert.Equal(ChatFormatter.QuickPhrases[0], hub.QuickPhrase);
        hub.CycleQuickPhrase(-1);
        Assert.Equal(ChatFormatter.QuickPhrases[^1], hub.QuickPhrase);
        hub.CycleQuickPhrase(1);
        Assert.Equal(ChatFormatter.QuickPhrases[0], hub.QuickPhrase);

        HubChatSubmitResult result = hub.SubmitQuickPhrase(1.0);
        Assert.Equal(HubChatSubmitKind.LocalMessage, result.Kind);
        Assert.Equal(ChatFormatter.QuickPhrases[0], result.Text);
    }

    [Fact]
    public void InputHistory_StepsBackToDraft()
    {
        var hub = new HubChatAdapter(ChatSurface.StationHub, 1, "Пилот", 41UL);
        Assert.True(hub.Submit("первое", 1.0).Accepted);
        Assert.True(hub.Submit("второе", 5.0).Accepted);

        Assert.Equal("второе", hub.Input.HistoryPrevious("черновик"));
        Assert.Equal("первое", hub.Input.HistoryPrevious("второе"));
        Assert.Equal("второе", hub.Input.HistoryNext("первое"));
        Assert.Equal("черновик", hub.Input.HistoryNext("второе"));

        hub.Open(10.0);
        Assert.True(hub.IsOpen);
        hub.ResetInput();
        Assert.Equal(0, hub.Input.HistoryCount);
        Assert.Equal(0, hub.QuickPhraseIndex);
    }

    [Fact]
    public void ViewportSettings_AreClamped()
    {
        var hub = new HubChatAdapter(ChatSurface.StationHub, 1, "Пилот");
        hub.VisibleLines = 0;
        Assert.Equal(1, hub.VisibleLines);
        hub.VisibleLines = 1000;
        Assert.Equal(64, hub.VisibleLines);
        hub.CharsPerLine = 1;
        Assert.Equal(8, hub.CharsPerLine);
        hub.CharsPerLine = 1000;
        Assert.Equal(160, hub.CharsPerLine);
    }

    private static string LastText(HubChatAdapter adapter, ChatChannel channel)
    {
        IReadOnlyList<ChatMessage> messages = adapter.Model.Channel(channel).Messages;
        return messages.Count == 0 ? string.Empty : messages[^1].Text;
    }
}