using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Chat;

/// <summary>Поверхность, в которой открыт текстовый чат: станционный хаб или сетевое лобби.</summary>
public enum ChatSurface
{
    /// <summary>Свободная прогулка по станции (одиночная или сетевая docked-сессия).</summary>
    StationHub = 0,

    /// <summary>Экран сетевого лобби до старта игры.</summary>
    Lobby = 1,
}

/// <summary>Куда UI должен отправить принятую строку чата.</summary>
/// <param name="Text">Санитизированный текст (для <c>/me</c> уже с префиксом протокола).</param>
/// <param name="Channel">Канал назначения.</param>
/// <param name="ToName">Имя получателя для <see cref="ChatChannel.Direct"/> (иначе пусто).</param>
public readonly record struct HubChatOutbound(string Text, ChatChannel Channel, string ToName);

/// <summary>Вид результата отправки строки чата в хабе/лобби.</summary>
public enum HubChatSubmitKind
{
    /// <summary>Строка отклонена (пустая, read-only канал, неверная команда, кулдаун).</summary>
    Rejected = 0,

    /// <summary>Локальная команда (<c>/help</c>, <c>/channel</c> и т.п.) — сеть не нужна.</summary>
    LocalCommand = 1,

    /// <summary>Локальное сообщение одиночного рейса: уже добавлено в модель с ответами «Вестника».</summary>
    LocalMessage = 2,

    /// <summary>Сетевое сообщение: UI должен отправить его через <c>NetSession.SendChat</c>.</summary>
    NetworkMessage = 3,
}

/// <summary>Результат разбора и проверки одной строки чата хаба/лобби.</summary>
/// <param name="Kind">Вид результата.</param>
/// <param name="Text">Текст к отправке (пусто для локальных команд).</param>
/// <param name="Channel">Канал назначения.</param>
/// <param name="ToName">Имя получателя личного сообщения (пусто, если не ЛС).</param>
/// <param name="Notice">Подсказка или причина отказа для UI (пусто при успехе).</param>
public readonly record struct HubChatSubmitResult(
    HubChatSubmitKind Kind,
    string Text,
    ChatChannel Channel,
    string ToName,
    string Notice)
{
    /// <summary>Строка принята (локально или к сетевой отправке).</summary>
    public bool Accepted => Kind != HubChatSubmitKind.Rejected;

    /// <summary>Сообщение нужно отправить через сетевой слой.</summary>
    public bool NeedsNetwork => Kind == HubChatSubmitKind.NetworkMessage;

    /// <summary>Обычное сообщение отправлено — панель можно закрыть.</summary>
    public bool ShouldClose => Kind is HubChatSubmitKind.LocalMessage or HubChatSubmitKind.NetworkMessage;

    /// <summary>Команда обработана локально — поле ввода очищается, панель остаётся открытой.</summary>
    public bool IsLocalCommand => Kind == HubChatSubmitKind.LocalCommand;
}

/// <summary>
/// Чистый адаптер текстового чата для станционного хаба и сетевого лобби.
/// </summary>
/// <remarks>
/// <para>
/// Не зависит от движка: держит <see cref="ChatModel"/>, <see cref="ChatInputModel"/> и
/// <see cref="ChatSinglePlayerService"/>, разбирает слэш-команды, проверяет канал/адресата и
/// возвращает решение «локально / в сеть / отказ». Оверлеи (<c>HubChatOverlay</c>) только рисуют
/// и маршрутизируют ввод, поэтому вся логика каналов, истории, кулдаунов и команд покрыта
/// unit-тестами без запуска движка.
/// </para>
/// <para>
/// Время передаёт вызывающая сторона (монотонные секунды UI), поэтому сообщения, непрочитанное
/// и кулдауны детерминированы. В сети доступны общий/экипаж/рядом/личка/система; канал «Вестник»
/// (ИИ и новости Галнета) включается только в одиночном хабе. В лобби «Вестник» не показывается,
/// а его ответы на <c>/news</c> и <c>/ai</c> приходят системной строкой в активный канал.
/// </para>
/// </remarks>
public sealed class HubChatAdapter
{
    /// <summary>Сколько секунд показывается подсказка/ошибка ввода.</summary>
    public const double NoticeSeconds = 3.0;

    /// <summary>Строк истории по умолчанию в раскрытой панели 640×480.</summary>
    public const int DefaultVisibleLines = 17;

    /// <summary>Символов в строке по умолчанию для раскрытой панели.</summary>
    public const int DefaultCharsPerLine = 62;

    private static readonly ChatChannel[] OnlineChannels =
    {
        ChatChannel.General,
        ChatChannel.Crew,
        ChatChannel.Local,
        ChatChannel.Direct,
        ChatChannel.System,
    };

    private readonly ChatInputModel _input = new();
    private ChatSinglePlayerService? _single;
    private string _localName;
    private bool _online;
    private double _noticeUntil;
    private int _visibleLines = DefaultVisibleLines;
    private int _charsPerLine = DefaultCharsPerLine;

    /// <summary>Создаёт адаптер для хаба или лобби.</summary>
    /// <param name="surface">Поверхность, в которой открыт чат.</param>
    /// <param name="localPlayerId">PlayerId локального игрока (0/1 — одиночный рейс).</param>
    /// <param name="localName">Отображаемое имя локального игрока.</param>
    /// <param name="worldSeed">Мировой сид для детерминированных новостей и ответов «Вестника».</param>
    public HubChatAdapter(ChatSurface surface, int localPlayerId, string localName, ulong worldSeed = 0UL)
    {
        Surface = surface;
        Model = new ChatModel(Math.Max(0, localPlayerId));
        _localName = NormalizeName(localName);
        _single = new ChatSinglePlayerService(worldSeed);
        IsOnline = surface == ChatSurface.Lobby;
    }

    /// <summary>Поверхность чата.</summary>
    public ChatSurface Surface { get; }

    /// <summary>Модель истории, каналов и непрочитанного.</summary>
    public ChatModel Model { get; }

    /// <summary>Модель ввода: лимит, кулдаун, антиспам и история строк.</summary>
    public ChatInputModel Input => _input;

    /// <summary>Есть ли сетевая сессия (сообщения уходят в сеть, локальное эхо не добавляется).</summary>
    public bool IsOnline
    {
        get => _online;
        set
        {
            if (_online == value)
            {
                return;
            }

            _online = value;
            if (!IsChannelVisible(Model.ActiveChannel))
            {
                SetChannel(ChatChannel.General);
            }
        }
    }

    /// <summary>Отображаемое имя локального игрока.</summary>
    public string LocalName => _localName;

    /// <summary>Открыт ли чат (влияет на счётчик непрочитанного).</summary>
    public bool IsOpen => Model.IsOpen;

    /// <summary>Каналы, доступные на текущей поверхности (порядок вкладок).</summary>
    public IReadOnlyList<ChatChannel> Channels => _online ? OnlineChannels : ChatChannels.Order;

    /// <summary>Количество видимых строк истории в раскрытой панели.</summary>
    public int VisibleLines
    {
        get => _visibleLines;
        set => _visibleLines = Math.Clamp(value, 1, 64);
    }

    /// <summary>Символов в строке истории (для переноса и расчёта прокрутки).</summary>
    public int CharsPerLine
    {
        get => _charsPerLine;
        set => _charsPerLine = Math.Clamp(value, 8, 160);
    }

    /// <summary>Максимально допустимое смещение прокрутки активного канала в строках.</summary>
    public int MaxScroll
    {
        get
        {
            IReadOnlyList<ChatDisplayLine> lines = ChatFormatter.BuildLines(
                Model.Channel(Model.ActiveChannel).Messages,
                CharsPerLine);
            return Math.Max(0, lines.Count - VisibleLines);
        }
    }

    /// <summary>Индекс выбранной быстрой фразы.</summary>
    public int QuickPhraseIndex { get; private set; }

    /// <summary>Количество быстрых фраз (для геймпада/тача).</summary>
    public int QuickPhraseCount => ChatFormatter.QuickPhrases.Count;

    /// <summary>Текущая быстрая фраза.</summary>
    public string QuickPhrase => ChatFormatter.QuickPhrases[QuickPhraseIndex];

    /// <summary>Последняя подсказка/ошибка ввода.</summary>
    public string Notice { get; private set; } = string.Empty;

    /// <summary>
    /// Поставщик строки состава канала для <c>/who</c> (обычно из состояния лобби).
    /// <see langword="null"/> — честная строка «только вы».
    /// </summary>
    public Func<string>? RosterLine { get; set; }

    /// <summary>Открывает чат и сбрасывает навигацию по истории ввода.</summary>
    /// <param name="nowSeconds">Монотонное время UI.</param>
    public void Open(double nowSeconds)
    {
        Notice = string.Empty;
        _noticeUntil = 0.0;
        Model.SetOpen(true);
        _input.ResetHistoryCursor();
        QuickPhraseIndex = 0;
    }

    /// <summary>Закрывает чат.</summary>
    public void Close()
    {
        Model.SetOpen(false);
        _input.ResetHistoryCursor();
        Notice = string.Empty;
        _noticeUntil = 0.0;
    }

    /// <summary>Задаёт имя локального игрока (например, после входа в комнату).</summary>
    /// <param name="localName">Новое имя (пустое заменяется на «Пилот»).</param>
    public void SetLocalName(string? localName) => _localName = NormalizeName(localName);

    /// <summary>Пересоздаёт детерминированный источник новостей/ответов под мировой сид комнаты.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    public void SetWorldSeed(ulong worldSeed) => _single = new ChatSinglePlayerService(worldSeed);

    /// <summary>Переключает активный канал, если он доступен на поверхности.</summary>
    /// <param name="channel">Канал; недоступный заменяется общим.</param>
    public void SetChannel(ChatChannel channel)
    {
        ChatChannel target = IsChannelVisible(channel) ? channel : ChatChannel.General;
        Model.SetActiveChannel(target);
    }

    /// <summary>Переключает канал по кругу среди вкладок текущей поверхности.</summary>
    /// <param name="direction">+1 — следующий, −1 — предыдущий.</param>
    public void CycleChannel(int direction)
    {
        IReadOnlyList<ChatChannel> channels = Channels;
        int index = 0;
        for (int i = 0; i < channels.Count; i++)
        {
            if (channels[i] == Model.ActiveChannel)
            {
                index = i;
                break;
            }
        }

        int next = ((index + direction) % channels.Count + channels.Count) % channels.Count;
        Model.SetActiveChannel(channels[next]);
    }

    /// <summary>Проверяет, доступен ли канал на текущей поверхности.</summary>
    /// <param name="channel">Канал.</param>
    public bool IsChannelVisible(ChatChannel channel)
    {
        IReadOnlyList<ChatChannel> channels = Channels;
        for (int i = 0; i < channels.Count; i++)
        {
            if (channels[i] == channel)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Прокручивает историю активного канала с ограничением по числу строк.</summary>
    /// <param name="delta">Сдвиг в строках (положительный — к старым сообщениям).</param>
    public void ScrollBy(int delta)
    {
        Model.ScrollBy(delta, MaxScroll);
    }

    /// <summary>Переключает выбранную быструю фразу по кругу.</summary>
    /// <param name="direction">+1 — следующая, −1 — предыдущая.</param>
    public void CycleQuickPhrase(int direction)
    {
        int count = QuickPhraseCount;
        if (count == 0)
        {
            return;
        }

        QuickPhraseIndex = ((QuickPhraseIndex + direction) % count + count) % count;
    }

    /// <summary>Отправляет выбранную быструю фразу.</summary>
    /// <param name="nowSeconds">Монотонное время UI.</param>
    public HubChatSubmitResult SubmitQuickPhrase(double nowSeconds) => Submit(QuickPhrase, nowSeconds);

    /// <summary>
    /// Разбирает и проверяет введённую строку: команды, канал, адресата, кулдаун и антиспам.
    /// В одиночном хабе сообщение сразу добавляется в модель вместе с ответом «Вестника»;
    /// в сети возвращается <see cref="HubChatSubmitKind.NetworkMessage"/> для отправки UI.
    /// </summary>
    /// <param name="raw">Введённый текст.</param>
    /// <param name="nowSeconds">Монотонное время UI.</param>
    public HubChatSubmitResult Submit(string? raw, double nowSeconds)
    {
        double now = Normalize(nowSeconds);
        string clean = ChatTextSanitizer.Sanitize(raw);
        if (clean.Length == 0)
        {
            return Reject("Пустое сообщение.", now);
        }

        ChatChannel writable = ChatChannels.IsWritable(Model.ActiveChannel)
            ? Model.ActiveChannel
            : ChatChannel.General;
        ChatCommand command = ChatCommands.Parse(clean);
        switch (command.Kind)
        {
            case ChatCommandKind.Help:
            {
                IReadOnlyList<string> lines = ChatFormatter.HelpLines();
                for (int i = 0; i < lines.Count; i++)
                {
                    Model.AddSystem(lines[i], now, writable, tag: "help");
                }

                _input.RememberSent(clean);
                return LocalCommand();
            }

            case ChatCommandKind.Channel:
                if (command.IsValid && IsChannelVisible(command.Channel))
                {
                    Model.SetActiveChannel(command.Channel);
                }
                else
                {
                    SetNotice("Каналы: общий, экипаж, рядом, личка, система.", now);
                }

                _input.RememberSent(clean);
                return LocalCommand();

            case ChatCommandKind.Clear:
                Model.ClearChannel(Model.ActiveChannel);
                Model.AddSystem("Канал очищен.", now, writable, tag: "help");
                _input.RememberSent(clean);
                return LocalCommand();

            case ChatCommandKind.Filter:
                if (command.IsValid)
                {
                    Model.FilterEnabled = command.ToggleOn;
                    Model.AddSystem(
                        command.ToggleOn ? "Фильтр чата: ВКЛ." : "Фильтр чата: ВЫКЛ.",
                        now,
                        writable,
                        tag: "help");
                    SetNotice(command.ToggleOn ? "Фильтр чата включён." : "Фильтр чата выключен.", now);
                }
                else
                {
                    SetNotice("Использование: /filter on|off", now);
                }

                _input.RememberSent(clean);
                return LocalCommand();

            case ChatCommandKind.Who:
                Model.AddSystem(RosterLine?.Invoke() ?? "В канале: только вы (" + _localName + ").", now, writable, tag: "help");
                _input.RememberSent(clean);
                return LocalCommand();

            case ChatCommandKind.Ping:
                Model.AddSystem("Понг: канал связи отвечает.", now, writable, tag: "help");
                _input.RememberSent(clean);
                return LocalCommand();

            case ChatCommandKind.News:
                return HandleNews(clean, now, writable);

            case ChatCommandKind.Ai:
                if (!command.IsValid)
                {
                    return Reject("Использование: /ai вопрос", now);
                }

                return HandleAi(clean, command.Text, now, writable);

            case ChatCommandKind.Echo:
                if (!command.IsValid)
                {
                    return Reject("Использование: /echo текст", now);
                }

                Model.AddSystem("ЭХО: " + command.Text, now, writable, tag: "echo");
                _input.RememberSent(clean);
                return LocalCommand();

            case ChatCommandKind.Me when !command.IsValid:
                return Reject("Использование: /me действие", now);

            case ChatCommandKind.Whisper when !command.IsValid:
                return Reject("Использование: /w имя текст", now);

            case ChatCommandKind.Whisper when !_online:
                Model.AddSystem(
                    "В одиночном рейсе некому шептать — напишите в общий канал или спросите «Вестника».",
                    now,
                    writable);
                _input.RememberSent(clean);
                return LocalCommand();
        }

        ChatChannel channel = command.Kind switch
        {
            ChatCommandKind.Whisper => ChatChannel.Direct,
            ChatCommandKind.Me => writable,
            _ => Model.ActiveChannel,
        };

        if (channel == ChatChannel.System)
        {
            return Reject("Канал «Система» только для чтения.", now);
        }

        if (channel == ChatChannel.Direct && command.Kind != ChatCommandKind.Whisper)
        {
            return Reject("Личное сообщение: /w имя текст.", now);
        }

        if (!IsChannelVisible(channel))
        {
            channel = ChatChannel.General;
        }

        ChatSubmitResult submit = _input.Submit(clean, now);
        if (!submit.Accepted)
        {
            return Reject(submit.Error, now);
        }

        bool emote = command.Kind == ChatCommandKind.Me;
        string text = command.Kind is ChatCommandKind.Me or ChatCommandKind.Whisper ? command.Text : submit.Text;
        if (text.Length == 0)
        {
            return Reject("Пустое сообщение.", now);
        }

        if (_online)
        {
            string outgoing = emote ? "/me " + text : text;
            string toName = command.Kind == ChatCommandKind.Whisper ? command.TargetName : string.Empty;
            return new HubChatSubmitResult(HubChatSubmitKind.NetworkMessage, outgoing, channel, toName, string.Empty);
        }

        Model.AddLocalPlayer(text, _localName, now, channel, emote);
        AddReplies(text, channel, now);
        return new HubChatSubmitResult(HubChatSubmitKind.LocalMessage, text, channel, string.Empty, string.Empty);
    }

    /// <summary>Добавляет системную строку в ленту.</summary>
    /// <param name="text">Текст.</param>
    /// <param name="timeSeconds">Монотонное время UI.</param>
    /// <param name="channel">Канал (по умолчанию системный).</param>
    /// <param name="tag">Служебная метка стиля.</param>
    public void AddSystem(string? text, double timeSeconds, ChatChannel? channel = null, string tag = "")
        => Model.AddSystem(text ?? string.Empty, Normalize(timeSeconds), channel, tag);

    /// <summary>Добавляет входящее сетевое сообщение (или системную строку) в модель.</summary>
    /// <param name="isSystem">Системное сообщение комнаты.</param>
    /// <param name="channel">Канал сообщения.</param>
    /// <param name="fromPlayerId">PlayerId отправителя (0 — система).</param>
    /// <param name="fromName">Имя отправителя.</param>
    /// <param name="text">Текст (может начинаться с <c>/me </c>).</param>
    /// <param name="timeSeconds">Монотонное время UI.</param>
    /// <param name="toPlayerId">PlayerId получателя для ЛС.</param>
    /// <param name="toName">Имя получателя для ЛС.</param>
    public void AddNetworkMessage(
        bool isSystem,
        ChatChannel channel,
        int fromPlayerId,
        string fromName,
        string text,
        double timeSeconds,
        int toPlayerId = 0,
        string toName = "")
    {
        string value = text ?? string.Empty;
        if (isSystem || channel == ChatChannel.System || fromPlayerId <= 0)
        {
            Model.AddSystem(value, Normalize(timeSeconds), ChatChannel.System, tag: "net");
            return;
        }

        ChatChannel target = channel == ChatChannel.Onboard ? ChatChannel.General : channel;
        bool emote = value.StartsWith("/me ", StringComparison.Ordinal);
        if (emote)
        {
            value = value[4..].Trim();
        }

        if (value.Length == 0)
        {
            return;
        }

        Model.AddIncomingPlayer(target, fromPlayerId, fromName, value, Normalize(timeSeconds), toPlayerId, toName ?? string.Empty, emote);
    }

    /// <summary>Добавляет готовую запись одиночного сервиса (новость/реплика ИИ/система).</summary>
    /// <param name="spawn">Запись.</param>
    /// <param name="timeSeconds">Монотонное время UI.</param>
    public void AddSpawn(ChatSpawn spawn, double timeSeconds) => AddSpawnCore(spawn, Normalize(timeSeconds));

    /// <summary>Возвращает активную подсказку/ошибку ввода или пустую строку.</summary>
    /// <param name="nowSeconds">Монотонное время UI.</param>
    public string ActiveNotice(double nowSeconds)
        => Notice.Length > 0 && Normalize(nowSeconds) < _noticeUntil ? Notice : string.Empty;

    /// <summary>Сбрасывает историю ввода, кулдауны и выбранную быструю фразу.</summary>
    public void ResetInput()
    {
        _input.Reset();
        QuickPhraseIndex = 0;
        Notice = string.Empty;
        _noticeUntil = 0.0;
    }

    private HubChatSubmitResult HandleNews(string clean, double now, ChatChannel writable)
    {
        ChatSpawn spawn = _single?.NextNews()
            ?? new ChatSpawn(ChatChannel.Onboard, ChatMessageKind.News, "Галнет молчит: связи с редакцией нет.");
        if (IsChannelVisible(ChatChannel.Onboard))
        {
            Model.SetActiveChannel(ChatChannel.Onboard);
            AddSpawnCore(spawn, now);
        }
        else
        {
            Model.AddSystem("ВЕСТНИК · НОВОСТИ: " + spawn.Text, now, writable, tag: "news");
        }

        _input.RememberSent(clean);
        return LocalCommand();
    }

    private HubChatSubmitResult HandleAi(string clean, string prompt, double now, ChatChannel writable)
    {
        ChatSpawn spawn = _single?.AnswerAi(prompt)
            ?? new ChatSpawn(ChatChannel.Onboard, ChatMessageKind.Ai, "«Вестник» молчит: нет связи.");
        if (IsChannelVisible(ChatChannel.Onboard))
        {
            Model.SetActiveChannel(ChatChannel.Onboard);
            Model.AddLocalPlayer(prompt, _localName, now, ChatChannel.Onboard);
            AddSpawnCore(spawn, now);
        }
        else
        {
            Model.AddSystem("ВЕСТНИК: " + spawn.Text, now, writable, tag: "ai");
        }

        _input.RememberSent(clean);
        return LocalCommand();
    }

    private void AddReplies(string text, ChatChannel channel, double now)
    {
        if (_single is null)
        {
            return;
        }

        IReadOnlyList<ChatSpawn> replies = _single.OnPlayerMessage(text, channel);
        for (int i = 0; i < replies.Count; i++)
        {
            AddSpawnCore(replies[i], now);
        }
    }

    private void AddSpawnCore(ChatSpawn spawn, double now)
    {
        switch (spawn.Kind)
        {
            case ChatMessageKind.Ai:
                Model.AddAi(spawn.Text, now);
                break;
            case ChatMessageKind.News:
                Model.AddNews(spawn.Text, now);
                break;
            default:
                Model.AddSystem(spawn.Text, now, spawn.Channel, tag: "spawn");
                break;
        }
    }

    private HubChatSubmitResult Reject(string notice, double now)
    {
        SetNotice(notice, now);
        return new HubChatSubmitResult(HubChatSubmitKind.Rejected, string.Empty, Model.ActiveChannel, string.Empty, notice);
    }

    private HubChatSubmitResult LocalCommand()
        => new(HubChatSubmitKind.LocalCommand, string.Empty, Model.ActiveChannel, string.Empty, string.Empty);

    private void SetNotice(string notice, double now)
    {
        Notice = notice ?? string.Empty;
        _noticeUntil = now + NoticeSeconds;
    }

    private static string NormalizeName(string? name)
        => string.IsNullOrWhiteSpace(name) ? "Пилот" : name.Trim();

    private static double Normalize(double seconds) => double.IsFinite(seconds) ? Math.Max(0.0, seconds) : 0.0;
}