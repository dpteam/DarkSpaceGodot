using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using DarkSpace.Core.Chat;
using DarkSpace.Core.Input;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.Simulation;
using Newtonsoft.Json.Linq;
using Xunit;
using ChatCommand = DarkSpace.Core.Chat.ChatCommand;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Unit-тесты текстового чата: чистая модель каналов/истории/непрочитанного, санитизация и
/// фильтр, ввод/антиспам/история, команды, форматирование, одиночный «Вестник» и аддитивный
/// сетевой протокол (JSON + маршрутизация RoomHost).
/// </summary>
public sealed class TextChatTests
{
    [Fact]
    public void Sanitizer_CleansControlsWhitespaceAndLength()
    {
        Assert.Equal(string.Empty, ChatTextSanitizer.Sanitize(null));
        Assert.Equal(string.Empty, ChatTextSanitizer.Sanitize(" \t\r\n "));
        Assert.Equal("привет мир", ChatTextSanitizer.Sanitize("  привет\r\n\t мир  "));
        Assert.Equal("a b", ChatTextSanitizer.Sanitize("a\u200B\u202Eb\u0001"));
        Assert.Equal(ChatTextSanitizer.MaxLength, ChatTextSanitizer.Sanitize(new string('x', 500)).Length);
        Assert.True(ChatTextSanitizer.Sanitize(new string('я', 500)).Length <= ChatTextSanitizer.MaxLength);
        Assert.Equal("~A~Q|1|2", ChatTextSanitizer.Sanitize("~A~Q|1|2"));
    }

    [Fact]
    public void Sanitizer_CensorsProfanity_PreservesLengthAndPunctuation()
    {
        string bad = "бля" + "дь!";
        string censored = ChatTextSanitizer.Censor("это " + bad + " слово", out bool filtered);
        Assert.True(filtered);
        Assert.Equal("это *****! слово", censored);
        Assert.True(ChatTextSanitizer.ContainsProfanity(bad));
        Assert.True(ChatTextSanitizer.ContainsProfanity("FUCK this"));
        Assert.False(ChatTextSanitizer.ContainsProfanity("корабля и рубля"));
        Assert.False(ChatTextSanitizer.ContainsProfanity("сукно и сухари"));
        Assert.False(ChatTextSanitizer.ContainsProfanity(null));
        Assert.Equal("чистый текст", ChatTextSanitizer.Censor("чистый текст", out bool clean));
        Assert.False(clean);
    }

    [Fact]
    public void ChannelModel_TrimsCapacity_AndTracksUnread()
    {
        var channel = new ChatChannelModel(ChatChannel.General, capacity: 2);
        channel.Add(Message(1, "раз"));
        channel.Add(Message(2, "два"));
        channel.Add(Message(3, "три"));
        Assert.Equal(2, channel.Count);
        Assert.Equal(new[] { 2L, 3L }, channel.Messages.Select(m => m.Id));
        Assert.Equal(new[] { 2L, 3L }, channel.Tail(5).Select(m => m.Id));
        Assert.Equal(new[] { 3L }, channel.Tail(1).Select(m => m.Id));
        Assert.Empty(channel.Tail(0));

        channel.IncrementUnread(3);
        Assert.Equal(3, channel.Unread);
        channel.MarkRead();
        Assert.Equal(0, channel.Unread);
        channel.IncrementUnread();
        channel.Clear();
        Assert.Equal(0, channel.Count);
        Assert.Equal(0, channel.Unread);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ChatChannelModel(ChatChannel.General, 0));
        Assert.Throws<ArgumentNullException>(() => channel.Add(null!));
    }

    [Fact]
    public void Model_CyclesChannels_AndCountsUnreadOnlyWhenNotViewed()
    {
        var model = new ChatModel(localPlayerId: 2);
        model.AddLocalPlayer("привет", "Bob", 1.0);
        Assert.NotNull(model.LastMessage);
        Assert.Equal(1, model.Unread(ChatChannel.General));
        Assert.Equal(1, model.UnreadTotal);

        model.SetActiveChannel(ChatChannel.General);
        Assert.Equal(0, model.Unread(ChatChannel.General));
        model.SetOpen(true);
        model.AddIncomingPlayer(ChatChannel.General, 1, "Host", "на связи", 2.0);
        Assert.Equal(0, model.Unread(ChatChannel.General));

        model.AddIncomingPlayer(ChatChannel.Crew, 1, "Host", "экипаж, стройся", 3.0);
        Assert.Equal(1, model.Unread(ChatChannel.Crew));
        Assert.Equal(1, model.UnreadTotal);
        Assert.Equal(ChatMessageKind.Crew, model.Channel(ChatChannel.Crew).Messages[^1].Kind);

        model.CycleChannel(1);
        Assert.Equal(ChatChannel.Crew, model.ActiveChannel);
        Assert.Equal(0, model.Unread(ChatChannel.Crew));

        model.CycleChannel(-1);
        Assert.Equal(ChatChannel.General, model.ActiveChannel);
        model.CycleChannel(-1);
        Assert.Equal(ChatChannel.System, model.ActiveChannel);
        Assert.Equal(ChatChannel.General, ChatChannels.Cycle(ChatChannel.System, 1));
        Assert.Equal(ChatChannel.System, ChatChannels.Cycle(ChatChannel.General, -1));

        model.SetOpen(false);
        model.AddLocalPlayer("в закрытый активный", "Bob", 4.0);
        Assert.Equal(1, model.Unread(ChatChannel.General));
    }

    [Fact]
    public void Model_ScrollClamps_AndFilterCanBeDisabled()
    {
        var model = new ChatModel();
        model.ScrollBy(5, 10);
        Assert.Equal(5, model.ScrollOffset);
        model.ScrollBy(100, 10);
        Assert.Equal(10, model.ScrollOffset);
        model.ScrollBy(-100, 10);
        Assert.Equal(0, model.ScrollOffset);

        string bad = "су" + "ка";
        model.AddLocalPlayer(bad, "Bob", 1.0);
        Assert.True(model.Channel(ChatChannel.General).Messages[^1].Filtered);
        Assert.DoesNotContain("су", model.Channel(ChatChannel.General).Messages[^1].Text);

        model.FilterEnabled = false;
        model.AddLocalPlayer(bad, "Bob", 2.0);
        ChatMessage unfiltered = model.Channel(ChatChannel.General).Messages[^1];
        Assert.False(unfiltered.Filtered);
        Assert.Equal(bad, unfiltered.Text);
    }

    [Fact]
    public void Model_IgnoresEmpty_LogsLastMessages_AndIsDeterministic()
    {
        var first = new ChatModel(1, channelCapacity: 3);
        var second = new ChatModel(1, channelCapacity: 3);
        for (int i = 1; i <= 620; i++)
        {
            first.AddSystem("запись " + i, i);
            second.AddSystem("запись " + i, i);
        }

        Assert.Equal(ChatModel.MaxLogMessages, first.GetAllMessages().Count);
        Assert.Equal(3, first.Channel(ChatChannel.System).Count);
        Assert.Equal(first.Channel(ChatChannel.System).Messages.Select(m => m.Id), second.Channel(ChatChannel.System).Messages.Select(m => m.Id));
        Assert.Equal(first.GetAllMessages().Select(m => m.Text), second.GetAllMessages().Select(m => m.Text));

        first.AddSystem("   \r\n ", 999);
        Assert.Equal(ChatModel.MaxLogMessages, first.GetAllMessages().Count);

        first.AddLocalPlayer("эмоция", "Bob", 1000, ChatChannel.General, emote: true);
        Assert.True(first.Channel(ChatChannel.General).Messages[^1].Emote);
        first.AddAi("ответ ИИ", 1001);
        first.AddNews("новость", 1002);
        first.AddActivity("вопрос викторины", 1003, "Question");
        first.AddIncomingPlayer(ChatChannel.Direct, 2, "Bob", "секрет", 1004, 1, "Host");
        Assert.Equal(ChatMessageKind.Ai, first.Channel(ChatChannel.Onboard).Messages[^2].Kind);
        Assert.Equal(ChatMessageKind.News, first.Channel(ChatChannel.Onboard).Messages[^1].Kind);
        Assert.Equal(ChatMessageKind.Private, first.Channel(ChatChannel.Direct).Messages[^1].Kind);
        Assert.Equal(ChatMessageKind.Activity, first.Channel(ChatChannel.General).Messages[^1].Kind);
        Assert.Equal(ChatChannel.System, first.Channel(ChatChannel.System).Channel);
        Assert.Equal("general", ChatChannels.ToWire(ChatChannel.General));
        Assert.Equal(ChatChannel.Direct, ChatChannels.FromWire("DIRECT"));
        Assert.Equal(ChatChannel.General, ChatChannels.FromWire("unknown"));
        Assert.False(ChatChannels.IsWritable(ChatChannel.System));
        Assert.True(ChatChannels.IsWritable(ChatChannel.Local));
    }

    [Fact]
    public void Input_CooldownDuplicateBurstAndHistory_AreDeterministic()
    {
        var input = new ChatInputModel();
        Assert.Equal(ChatSubmitStatus.Empty, input.Submit("   \r\n", 0.0).Status);

        ChatSubmitResult first = input.Submit("  привет   мир ", 1.0);
        Assert.True(first.Accepted);
        Assert.Equal("привет мир", first.Text);

        ChatSubmitResult cooldown = input.Submit("другое", 1.1);
        Assert.Equal(ChatSubmitStatus.Cooldown, cooldown.Status);
        Assert.Contains("0,3", cooldown.Error, StringComparison.Ordinal);

        ChatSubmitResult duplicate = input.Submit("привет мир", 1.5);
        Assert.Equal(ChatSubmitStatus.Duplicate, duplicate.Status);

        Assert.True(input.Submit("второе", 2.0).Accepted);
        Assert.True(input.Submit("третье", 3.0).Accepted);
        Assert.True(input.Submit("четвёртое", 4.0).Accepted);
        Assert.True(input.Submit("пятое", 5.0).Accepted);
        Assert.True(input.Submit("шестое", 6.0).Accepted);
        ChatSubmitResult limited = input.Submit("седьмое", 7.0);
        Assert.Equal(ChatSubmitStatus.RateLimited, limited.Status);
        Assert.True(input.Submit("седьмое", 11.5).Accepted);

        Assert.Equal(7, input.HistoryCount);
        Assert.Equal("седьмое", input.HistoryPrevious("черновик"));
        Assert.Equal("шестое", input.HistoryPrevious("седьмое"));
        Assert.Equal("седьмое", input.HistoryNext("шестое"));
        Assert.Equal("черновик", input.HistoryNext("седьмое"));
        input.ResetHistoryCursor();
        Assert.True(input.Submit("  седьмое  ", 20.0).Accepted); // дубль-окно истекло, запись без соседнего дубля
        Assert.Equal(7, input.HistoryCount);
        input.Reset();
        Assert.Equal(0, input.HistoryCount);
    }

    [Fact]
    public void Commands_ParseAllAndAreCultureIndependent()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            Assert.Equal(ChatCommandKind.Message, ChatCommands.Parse("привет").Kind);
            Assert.Equal(ChatCommandKind.Message, ChatCommands.Parse("/unknown").Kind);
            ChatCommand me = ChatCommands.Parse("/ME машет рукой");
            Assert.Equal(ChatCommandKind.Me, me.Kind);
            Assert.Equal("машет рукой", me.Text);
            Assert.True(me.IsValid);
            Assert.False(ChatCommands.Parse("/me").IsValid);

            ChatCommand whisper = ChatCommands.Parse("/w \"Bob Smith\" привет");
            Assert.Equal(ChatCommandKind.Whisper, whisper.Kind);
            Assert.Equal("Bob Smith", whisper.TargetName);
            Assert.Equal("привет", whisper.Text);
            Assert.True(whisper.IsValid);
            ChatCommand simpleWhisper = ChatCommands.Parse("/W Ann секрет");
            Assert.Equal("Ann", simpleWhisper.TargetName);
            Assert.False(ChatCommands.Parse("/w Ann").IsValid);

            Assert.Equal(ChatCommandKind.Help, ChatCommands.Parse("/HELP").Kind);
            Assert.Equal(ChatCommandKind.News, ChatCommands.Parse("/news").Kind);
            ChatCommand ai = ChatCommands.Parse("/AI где док?");
            Assert.Equal(ChatCommandKind.Ai, ai.Kind);
            Assert.Equal("где док?", ai.Text);
            Assert.False(ChatCommands.Parse("/ai").IsValid);
            Assert.Equal(ChatCommandKind.Echo, ChatCommands.Parse("/echo тест").Kind);
            Assert.Equal(ChatCommandKind.Clear, ChatCommands.Parse("/clear").Kind);
            Assert.Equal(ChatCommandKind.Who, ChatCommands.Parse("/who").Kind);
            Assert.Equal(ChatCommandKind.Ping, ChatCommands.Parse("/ping").Kind);

            ChatCommand filter = ChatCommands.Parse("/filter OFF");
            Assert.Equal(ChatCommandKind.Filter, filter.Kind);
            Assert.False(filter.ToggleOn);
            Assert.True(filter.IsValid);
            Assert.True(ChatCommands.Parse("/filter вкл").ToggleOn);
            Assert.False(ChatCommands.Parse("/filter maybe").IsValid);

            ChatCommand channel = ChatCommands.Parse("/channel ЭКИПАЖ");
            Assert.Equal(ChatCommandKind.Channel, channel.Kind);
            Assert.Equal(ChatChannel.Crew, channel.Channel);
            Assert.True(channel.IsValid);
            Assert.False(ChatCommands.Parse("/channel system").IsValid);
            Assert.False(ChatCommands.Parse("/channel nowhere").IsValid);
            Assert.True(ChatCommands.TryParseChannel("Вестник", out ChatChannel onboard));
            Assert.Equal(ChatChannel.Onboard, onboard);
            Assert.True(ChatCommands.TryParseChannel("лс", out ChatChannel direct));
            Assert.Equal(ChatChannel.Direct, direct);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Formatter_FormatsKinds_WrapsAndLabels()
    {
        ChatMessage player = Message(1, "привет") with { Kind = ChatMessageKind.Player, FromPlayerId = 2, FromName = "Bob" };
        Assert.Equal("Bob: привет", ChatFormatter.FormatMessage(player));
        Assert.Equal("* Bob машет", ChatFormatter.FormatMessage(player with { Text = "машет", Emote = true }));
        Assert.Equal("• система", ChatFormatter.FormatMessage(player with { Kind = ChatMessageKind.System, FromName = string.Empty, Text = "система" }));
        Assert.Equal("ВЕСТНИК: совет", ChatFormatter.FormatMessage(player with { Kind = ChatMessageKind.Ai, Text = "совет" }));
        Assert.Equal("ВЕСТНИК · НОВОСТИ: сводка", ChatFormatter.FormatMessage(player with { Kind = ChatMessageKind.News, Text = "сводка" }));
        Assert.Equal("Bob → Ann [ЛС]: секрет", ChatFormatter.FormatMessage(player with { Kind = ChatMessageKind.Private, ToName = "Ann", Text = "секрет" }));
        Assert.Equal("строка", ChatFormatter.FormatMessage(player with { Kind = ChatMessageKind.Activity, Text = "строка" }));
        Assert.Equal("Игрок #3: эй", ChatFormatter.FormatMessage(player with { FromName = string.Empty, FromPlayerId = 3, Text = "эй" }));

        Assert.Equal("01:05", ChatFormatter.FormatTime(65.9));
        Assert.Equal("00:00", ChatFormatter.FormatTime(-3.0));
        Assert.Equal("00:00", ChatFormatter.FormatTime(double.NaN));
        Assert.Equal("аб…", ChatFormatter.FitText("абвгд", 3));
        Assert.Equal("…", ChatFormatter.FitText("абвгд", 1));
        Assert.Equal("ОБЩИЙ", ChatFormatter.ChannelLabel(ChatChannel.General));
        Assert.Equal("ЭКИП", ChatFormatter.ChannelShort(ChatChannel.Crew));
        Assert.Equal("новости", ChatFormatter.KindLabel(ChatMessageKind.News));
        Assert.Equal(4, ChatFormatter.QuickPhrases.Count);
        Assert.NotEmpty(ChatFormatter.HelpLines());

        const int width = 18;
        ChatMessage longMessage = player with { Text = "очень длинное сообщение для проверки переноса слов и обрезки длинных слов supercalifragilistic" };
        IReadOnlyList<ChatDisplayLine> lines = ChatFormatter.WrapMessage(longMessage, width);
        Assert.True(lines.Count >= 3);
        Assert.All(lines, line => Assert.True(line.Text.Length <= width, $"Строка шире {width}: {line.Text}"));
        Assert.False(lines[0].Continuation);
        Assert.All(lines.Skip(1), line => Assert.True(line.Continuation));
        Assert.All(lines, line => Assert.Equal(player.Id, line.MessageId));

        IReadOnlyList<string> wrapped = ChatFormatter.Wrap("один два три четыре пять", 10, "  ");
        Assert.NotEmpty(wrapped);
        Assert.All(wrapped, line => Assert.True(line.Length <= 10, line));
        Assert.Empty(ChatFormatter.Wrap("", 10));
    }

    [Fact]
    public void SinglePlayerService_IsDeterministic_AndRespondsToCommands()
    {
        var first = new ChatSinglePlayerService(42UL);
        var second = new ChatSinglePlayerService(42UL);
        Assert.Equal(first.Welcome(), second.Welcome());
        Assert.Equal(2, first.Welcome().Count);
        Assert.Contains(first.Welcome(), s => s.Kind == ChatMessageKind.Ai);
        Assert.Empty(first.Tick(ChatSinglePlayerService.FirstFeedSeconds - 0.01));
        IReadOnlyList<ChatSpawn> feed1 = first.Tick(ChatSinglePlayerService.FirstFeedSeconds);
        IReadOnlyList<ChatSpawn> feed2 = second.Tick(ChatSinglePlayerService.FirstFeedSeconds);
        Assert.Single(feed1);
        Assert.Equal(feed1, feed2);
        Assert.Equal(ChatChannel.Onboard, feed1[0].Channel);
        Assert.Empty(first.Tick(ChatSinglePlayerService.FirstFeedSeconds + 1.0));
        Assert.Empty(second.Tick(ChatSinglePlayerService.FirstFeedSeconds + 1.0));
        IReadOnlyList<ChatSpawn> next1 = first.Tick(ChatSinglePlayerService.FirstFeedSeconds + ChatSinglePlayerService.FeedIntervalSeconds);
        IReadOnlyList<ChatSpawn> next2 = second.Tick(ChatSinglePlayerService.FirstFeedSeconds + ChatSinglePlayerService.FeedIntervalSeconds);
        Assert.Single(next1);
        Assert.Equal(next1, next2);

        Assert.Equal(first.NextNews(), second.NextNews());
        Assert.Equal(first.AnswerAi("курс?"), second.AnswerAi("курс?"));
        Assert.Equal(ChatMessageKind.News, first.NextNews().Kind);
        Assert.Equal(ChatMessageKind.Ai, first.AnswerAi("вопрос").Kind);

        Assert.Contains(first.OnPlayerMessage("Привет, Вестник!", ChatChannel.General), s => s.Kind == ChatMessageKind.Ai);
        Assert.Contains(first.OnPlayerMessage("помогите", ChatChannel.Local), s => s.Kind == ChatMessageKind.Ai);
        Assert.Contains(first.OnPlayerMessage("что там?", ChatChannel.General), s => s.Kind == ChatMessageKind.Ai);
        Assert.Empty(first.OnPlayerMessage("ок", ChatChannel.General));
        Assert.Empty(first.OnPlayerMessage("   ", ChatChannel.General));

        // Другой сид даёт другую последовательность хотя бы на длинном прогоне.
        var other = new ChatSinglePlayerService(777UL);
        var a = new List<string>();
        var b = new List<string>();
        for (int i = 0; i < 5; i++)
        {
            a.Add(first.NextNews().Text);
            b.Add(other.NextNews().Text);
        }

        Assert.NotEqual(a, b);
    }

    [Fact]
    public void NetworkCodec_ExtendedChatFields_AreAdditiveAndRoundTrip()
    {
        string legacyClientJson = NetMessageCodec.Encode(new ChatClientMessage("Привет"));
        JObject legacyClient = JObject.Parse(legacyClientJson);
        Assert.Equal("chat", (string?)legacyClient["type"]);
        Assert.Null(legacyClient["channel"]);
        Assert.Null(legacyClient["toName"]);

        string extendedClientJson = NetMessageCodec.Encode(new ChatClientMessage("секрет", "direct", "Bob"));
        var decodedClient = Assert.IsType<ChatClientMessage>(NetMessageCodec.Decode(extendedClientJson));
        Assert.Equal("секрет", decodedClient.Text);
        Assert.Equal("direct", decodedClient.Channel);
        Assert.Equal("Bob", decodedClient.ToName);

        // Старый JSON без addитивных полей читается.
        var legacyDecoded = Assert.IsType<ChatClientMessage>(NetMessageCodec.Decode("{\"type\":\"chat\",\"text\":\"hi\"}"));
        Assert.Equal("hi", legacyDecoded.Text);
        Assert.Null(legacyDecoded.Channel);

        string legacyServerJson = NetMessageCodec.Encode(new ChatServerMessage(2, "Bob", "Привет"));
        JObject legacyServer = JObject.Parse(legacyServerJson);
        Assert.Null(legacyServer["channel"]);
        Assert.Null(legacyServer["to"]);
        Assert.Null(legacyServer["toName"]);

        string extendedServerJson = NetMessageCodec.Encode(new ChatServerMessage(2, "Bob", "секрет", "direct", 3, "Ann"));
        var decodedServer = Assert.IsType<ChatServerMessage>(NetMessageCodec.Decode(extendedServerJson));
        Assert.Equal(2, decodedServer.From);
        Assert.Equal("Bob", decodedServer.FromName);
        Assert.Equal("direct", decodedServer.Channel);
        Assert.Equal(3, decodedServer.To);
        Assert.Equal("Ann", decodedServer.ToName);

        string systemJson = NetMessageCodec.Encode(new ChatServerMessage(0, string.Empty, "ошибка", "system"));
        var system = Assert.IsType<ChatServerMessage>(NetMessageCodec.Decode(systemJson));
        Assert.Equal("system", system.Channel);
        Assert.Equal(0, system.From);

        // Старый серверный JSON без addитивных полей читается как общий канал.
        var legacyServerDecoded = Assert.IsType<ChatServerMessage>(NetMessageCodec.Decode("{\"type\":\"chat\",\"from\":1,\"fromName\":\"Host\",\"text\":\"hi\"}"));
        Assert.Null(legacyServerDecoded.Channel);
        Assert.Equal(0, legacyServerDecoded.To);
    }

    [Fact]
    public void RoomHost_RoutesChannelsPrivateSystemAndCensor()
    {
        var host = new RoomHost(123UL, hostName: "Host");
        var hostChat = new List<ChatServerMessage>();
        host.ChatBroadcast += message => hostChat.Add(message);
        FakePeer bob = Join(host, 1, "Bob");
        FakePeer ann = Join(host, 2, "Ann");

        // Общий канал — старая форма без channel (совместимость).
        bob.Deliver(new ChatClientMessage("  всем привет  "));
        ChatServerMessage general = LastChat(bob);
        Assert.Equal("всем привет", general.Text);
        Assert.Null(general.Channel);
        Assert.Equal("всем привет", LastChat(ann).Text);
        Assert.Single(hostChat);

        // Канал экипажа — аддитивное поле channel.
        bob.Deliver(new ChatClientMessage("экипаж, на мостик", "crew"));
        Assert.Equal("crew", LastChat(bob).Channel);
        Assert.Equal("crew", LastChat(ann).Channel);
        Assert.Equal(2, hostChat.Count);

        // Клиент не может подделать системный канал.
        bob.Deliver(new ChatClientMessage("фейк", "system"));
        ChatServerMessage spoof = LastChat(ann);
        Assert.Null(spoof.Channel);
        Assert.Equal("фейк", spoof.Text);

        // Хост-сообщение в канал экипажа.
        host.SendHostChat("хост на связи", ChatChannel.Crew);
        Assert.Equal("crew", LastChat(ann).Channel);
        Assert.Equal("хост на связи", LastChat(ann).Text);

        // Профанити цензурируется на хосте.
        bob.Deliver(new ChatClientMessage("бля" + "дь"));
        Assert.Equal("*****", LastChat(ann).Text);

        // ЛС клиент → другой клиент: получают только отправитель и адресат, хост не в курсе.
        int hostBefore = hostChat.Count;
        int annBefore = CountChats(ann);
        bob.Deliver(new ChatClientMessage("секрет для Энн", "direct", "ann"));
        ChatServerMessage toAnn = LastChat(ann);
        Assert.Equal("direct", toAnn.Channel);
        Assert.Equal(3, toAnn.To);
        Assert.Equal("Ann", toAnn.ToName);
        Assert.Equal("секрет для Энн", toAnn.Text);
        Assert.Equal("direct", LastChat(bob).Channel);
        Assert.Equal(hostBefore, hostChat.Count);
        Assert.Equal(annBefore + 1, CountChats(ann));

        // ЛС клиент → хост: эхо отправителю + событие хосту, второго клиента не трогаем.
        int annChats = CountChats(ann);
        bob.Deliver(new ChatClientMessage("шепчу хосту", "direct", "Host"));
        ChatServerMessage toHost = hostChat[^1];
        Assert.Equal("direct", toHost.Channel);
        Assert.Equal(1, toHost.To);
        Assert.Equal("Host", toHost.ToName);
        Assert.Equal("шепчу хосту", toHost.Text);
        Assert.Equal("direct", LastChat(bob).Channel);
        Assert.Equal(annChats, CountChats(ann));

        // ЛС хост → клиент: получает адресат и хост-UI, второй клиент — нет.
        int bobChats = CountChats(bob);
        host.SendHostChat("ответ хоста", ChatChannel.Direct, "Bob");
        ChatServerMessage hostDirect = LastChat(bob);
        Assert.Equal("direct", hostDirect.Channel);
        Assert.Equal(2, hostDirect.To);
        Assert.Equal("Bob", hostDirect.ToName);
        Assert.Equal("direct", hostChat[^1].Channel);
        Assert.Equal("ответ хоста", LastChat(bob).Text);
        Assert.Equal(annChats, CountChats(ann));
        Assert.True(CountChats(bob) >= bobChats);

        // Несуществующий получатель — системная ошибка только отправителю.
        int annChatsBefore = CountChats(ann);
        bob.Deliver(new ChatClientMessage("никому", "direct", "Nobody"));
        ChatServerMessage error = LastChat(bob);
        Assert.Equal(0, error.From);
        Assert.Equal("system", error.Channel);
        Assert.Contains("не найден", error.Text, StringComparison.Ordinal);
        Assert.Equal(annChatsBefore, CountChats(ann));

        // Пустой текст игнорируется.
        int bobChatsNow = CountChats(bob);
        bob.Deliver(new ChatClientMessage("   ", "general"));
        Assert.Equal(bobChatsNow, CountChats(bob));
    }

    [Fact]
    public void InputHints_MentionChatAndStayDeviceSpecific()
    {
        Assert.Equal("чат", PromptFormatter.ActionName(InputAction.FlightChat));
        foreach (InputDeviceKind device in Enum.GetValues<InputDeviceKind>())
        {
            string hint = PromptFormatter.ChatHint(device);
            Assert.False(string.IsNullOrWhiteSpace(hint));
            Assert.True(hint.Length <= 140, $"Слишком длинная подсказка чата: {hint}");
            if (PromptFormatter.IsGamepad(device))
            {
                Assert.DoesNotContain("Esc", hint);
                Assert.DoesNotContain("Enter", hint);
                Assert.DoesNotContain("[", hint);
            }

            foreach (FlightMode mode in new[] { FlightMode.EliteAligned, FlightMode.Newtonian })
            {
                string compact = PromptFormatter.FlightHelpCompact(device, mode: mode);
                Assert.True(compact.Split('\n').Length <= 2);
                Assert.True(compact.Length <= 220, $"Слишком длинная компактная подсказка ({compact.Length}).");
                Assert.False(compact.Contains('{'), compact);
            }
        }
    }

    [Fact]
    public void CoreChatSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string chatDir = Path.Combine(root!, "src", "Core", "Chat");
        string[] files = Directory.GetFiles(chatDir, "*.cs");
        Assert.NotEmpty(files);
        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "DateTime",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "Guid",
            "Godot",
            "Console.WriteLine",
            "Thread.Sleep",
            "Stopwatch",
            "Environment.TickCount",
        };
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    private static ChatMessage Message(long id, string text) => new()
    {
        Id = id,
        Channel = ChatChannel.General,
        Kind = ChatMessageKind.Player,
        FromPlayerId = 1,
        FromName = "Host",
        Text = text,
    };

    private static FakePeer Join(RoomHost host, int peerId, string name)
    {
        var link = new FakePeer(peerId);
        host.AddPeer(link);
        link.Deliver(new HelloMessage(1, name, "ABC123"));
        return link;
    }

    private static ChatServerMessage LastChat(FakePeer peer)
    {
        List<ChatServerMessage> chats = peer.Messages().OfType<ChatServerMessage>().ToList();
        Assert.NotEmpty(chats);
        return chats[^1];
    }

    private static int CountChats(FakePeer peer) => peer.Messages().OfType<ChatServerMessage>().Count();

    private static string? FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }

    private sealed class FakePeer : IPeerLink
    {
        private readonly object _sync = new();
        private readonly List<string> _sent = new();

        public FakePeer(int peerId)
        {
            PeerId = peerId;
        }

        public int PeerId { get; }

        public bool IsConnected { get; private set; } = true;

        public event Action<IPeerLink, string>? FrameReceived;

        public event Action<IPeerLink, string?>? Closed;

        public void SendFrame(string frameJson)
        {
            lock (_sync)
            {
                if (!IsConnected)
                {
                    throw new InvalidOperationException("Fake link closed.");
                }

                _sent.Add(frameJson);
            }
        }

        public void Close(string? reason = null)
        {
            if (!IsConnected)
            {
                return;
            }

            IsConnected = false;
            Closed?.Invoke(this, reason);
        }

        public void Deliver(NetMessage message) => FrameReceived?.Invoke(this, NetMessageCodec.Encode(message));

        public List<NetMessage> Messages()
        {
            lock (_sync)
            {
                return _sent.Select(NetMessageCodec.Decode).ToList();
            }
        }
    }
}
