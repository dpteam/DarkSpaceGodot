using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Activities;
using DarkSpace.Core.Network.Net;

namespace DarkSpace.UI.Gameplay.Activities;

/// <summary>Решение по введённой игроком строке чата.</summary>
/// <param name="Send">Отправлять ли <see cref="Text"/> в сетевой чат.</param>
/// <param name="Text">Текст для отправки (нормализованный).</param>
/// <param name="LocalLines">Локальные строки ленты (справка/подсказки), не уходящие в сеть.</param>
public readonly record struct ActivityInputResult(bool Send, string Text, IReadOnlyList<ActivityFeedLine> LocalLines);

/// <summary>Результат обработки входящей реплики чата активностями.</summary>
/// <param name="SuppressGeneric">Скрыть реплику из общей ленты (служебный протокол или команда игры).</param>
/// <param name="FeedLines">Строки ленты, порождённые активностями.</param>
public readonly record struct ActivityInboundResult(bool SuppressGeneric, IReadOnlyList<ActivityFeedLine> FeedLines);

/// <summary>
/// Тонкий адаптер между <c>CrewOverlay</c>/<c>NetSession</c> и чистым ядром активностей
/// (<see cref="ChatActivityHostEngine"/> + <see cref="ChatActivityView"/>).
/// </summary>
/// <remarks>
/// Хост держит <see cref="ChatActivityHostEngine"/> и отправляет его протокольные ответы обычным
/// <c>SendChat</c>; клиенты только применяют пакеты <c>~A~</c> от хоста (PlayerId 1). Служебные
/// сообщения и распознанные команды не попадают в общую ленту чата — вместо них в ленту идут
/// строки <see cref="ActivityFeedLine"/> и рисуется панель <c>ChatActivityPanel</c>.
/// </remarks>
public sealed class ChatActivityController
{
    /// <summary>Сколько секунд держится справка <c>/games</c> без закрытия.</summary>
    public const double HelpSeconds = 20.0;

    private readonly bool _isHost;
    private readonly int _localPlayerId;
    private readonly int _hostPlayerId;
    private readonly Action<string> _sendChat;
    private readonly ChatActivityHostEngine? _hostEngine;
    private readonly ChatActivityView _view = new();
    private readonly List<KeyValuePair<int, string>> _roster = new();
    private double _helpRemaining;

    /// <summary>Создаёт контроллер активностей для текущей сетевой сессии.</summary>
    /// <param name="isHost">Является ли локальный игрок хостом.</param>
    /// <param name="localPlayerId">PlayerId локального игрока (1..4).</param>
    /// <param name="worldSeed">Мировой сид комнаты.</param>
    /// <param name="sendChat">Функция отправки сообщения в сетевой чат.</param>
    /// <param name="hostPlayerId">PlayerId хоста (по умолчанию 1).</param>
    public ChatActivityController(
        bool isHost,
        int localPlayerId,
        ulong worldSeed,
        Action<string> sendChat,
        int hostPlayerId = NetDefaults.HostPlayerId)
    {
        _isHost = isHost;
        _localPlayerId = localPlayerId;
        _hostPlayerId = hostPlayerId;
        _sendChat = sendChat ?? throw new ArgumentNullException(nameof(sendChat));
        if (isHost)
        {
            _hostEngine = new ChatActivityHostEngine(worldSeed, hostPlayerId);
        }
    }

    /// <summary>Представление викторины (фаза, вопрос, таймер, счёт).</summary>
    public ChatActivityView View => _view;

    /// <summary>Является ли локальный игрок хостом.</summary>
    public bool IsHost => _isHost;

    /// <summary>Открыта ли справка <c>/games</c>.</summary>
    public bool HelpVisible { get; private set; }

    /// <summary>Оставшееся время показа справки, секунды.</summary>
    public double HelpTimeRemaining => _helpRemaining;

    /// <summary>Есть ли что рисовать панели активностей (вопрос/итоги/справка).</summary>
    public bool HasVisibleContent => HelpVisible || _view.Phase != ActivityPhase.Idle;

    /// <summary>Обновляет ростер комнаты (имена и состав игроков).</summary>
    /// <param name="players">Пары PlayerId → имя из лобби.</param>
    public void SetRoster(IEnumerable<KeyValuePair<int, string>> players)
    {
        ArgumentNullException.ThrowIfNull(players);
        _roster.Clear();
        foreach (KeyValuePair<int, string> pair in players)
        {
            if (pair.Key >= 1)
            {
                _roster.Add(new KeyValuePair<int, string>(pair.Key, pair.Value ?? string.Empty));
            }
        }

        _view.SetRoster(_roster);
    }

    /// <summary>
    /// Обрабатывает строку, которую локальный игрок отправил из поля чата: решает, отправить ли
    /// её в сеть (и в каком виде), либо показать локальную подсказку/справку.
    /// </summary>
    /// <param name="raw">Введённый текст (уже санитизированный чатом).</param>
    public ActivityInputResult HandleLocalInput(string? raw)
    {
        string clean = (raw ?? string.Empty).Trim();
        if (clean.Length == 0)
        {
            return new ActivityInputResult(false, string.Empty, Array.Empty<ActivityFeedLine>());
        }

        if (ChatActivityCommands.TryParse(clean, out ChatActivityCommand command))
        {
            switch (command.Kind)
            {
                case ChatActivityCommandKind.Games:
                    if (HelpVisible)
                    {
                        CloseHelp();
                        return new ActivityInputResult(false, string.Empty, Array.Empty<ActivityFeedLine>());
                    }

                    OpenHelp();
                    return new ActivityInputResult(
                        false,
                        string.Empty,
                        new[] { new ActivityFeedLine(ActivityFeedKind.Info, "Справка по играм открыта справа. Esc — закрыть.") });

                case ChatActivityCommandKind.QuizStart:
                case ChatActivityCommandKind.QuizNext:
                case ChatActivityCommandKind.QuizStop:
                    if (!_isHost)
                    {
                        return LocalNotice(ChatActivityText.FormatNotice(ChatActivityProtocol.NoticeHostOnly));
                    }

                    return new ActivityInputResult(true, clean, Array.Empty<ActivityFeedLine>());

                case ChatActivityCommandKind.Answer:
                    return PrepareAnswer(command.Answer);

                case ChatActivityCommandKind.Dice:
                    if (!command.IsValid)
                    {
                        return LocalNotice(ChatActivityText.FormatNotice(ChatActivityProtocol.NoticeDiceHelp));
                    }

                    return new ActivityInputResult(true, clean, Array.Empty<ActivityFeedLine>());

                default:
                    return new ActivityInputResult(true, clean, Array.Empty<ActivityFeedLine>());
            }
        }

        if (ChatActivityCommands.TryParseAnswer(clean, out int bareChoice))
        {
            if (_view.Phase == ActivityPhase.Question)
            {
                return PrepareAnswer(bareChoice);
            }

            if (_view.Phase == ActivityPhase.Reveal)
            {
                return LocalNotice("Ответы принимаются только во время вопроса.");
            }
        }

        return new ActivityInputResult(true, clean, Array.Empty<ActivityFeedLine>());
    }

    /// <summary>
    /// Быстрый ответ клавишей 1–4 без открытия чата (во время активного вопроса). Ничего не делает
    /// вне вопроса, после истечения таймера или если игрок уже ответил.
    /// </summary>
    /// <param name="choice">Номер варианта 1..4.</param>
    public ActivityInputResult TryDirectAnswer(int choice)
    {
        if (_view.Phase != ActivityPhase.Question || _view.TimeRemaining <= 0.0 || _view.AnsweredPlayerIds.Contains(_localPlayerId))
        {
            return new ActivityInputResult(false, string.Empty, Array.Empty<ActivityFeedLine>());
        }

        return PrepareAnswer(choice);
    }

    /// <summary>
    /// Обрабатывает входящую реплику чата (свою или чужую): обновляет имена, применяет протокол
    /// хоста, а на хосте — запускает движок и рассылает его ответы.
    /// </summary>
    /// <param name="from">PlayerId отправителя (0 — системное сообщение).</param>
    /// <param name="fromName">Имя отправителя.</param>
    /// <param name="text">Текст сообщения.</param>
    /// <param name="isSystem">Системное ли сообщение (join/leave/ошибки).</param>
    public ActivityInboundResult OnChatReceived(int from, string? fromName, string? text, bool isSystem)
    {
        string body = text ?? string.Empty;
        if (body.Length == 0)
        {
            return new ActivityInboundResult(false, Array.Empty<ActivityFeedLine>());
        }

        if (!isSystem && from > 0 && !string.IsNullOrWhiteSpace(fromName))
        {
            _view.RegisterName(from, fromName);
        }

        if (ChatActivityProtocol.IsProtocol(body))
        {
            var lines = new List<ActivityFeedLine>(1);
            if (from == _hostPlayerId && ChatActivityProtocol.TryDecode(body, out ChatActivityPacket? packet) && packet is not null)
            {
                IReadOnlyList<ActivityFeedLine> applied = _view.ApplyPacket(packet);
                for (int i = 0; i < applied.Count; i++)
                {
                    lines.Add(applied[i]);
                }

                if (packet.Kind == ChatActivityProtocolKind.Question)
                {
                    // Новая викторина перекрывает справку /games, чтобы не прятать вопрос.
                    CloseHelp();
                }
            }

            return new ActivityInboundResult(true, lines);
        }

        if (_hostEngine is not null)
        {
            ChatActivityHostResult result = _hostEngine.OnChat(from, body);
            for (int i = 0; i < result.Outbound.Count; i++)
            {
                Send(result.Outbound[i]);
            }

            return new ActivityInboundResult(result.Consumed, Array.Empty<ActivityFeedLine>());
        }

        bool suppress = !isSystem && from > 0 && ChatActivityCommands.TryParse(body, out _);
        return new ActivityInboundResult(suppress, Array.Empty<ActivityFeedLine>());
    }

    /// <summary>Продвигает таймеры викторины, справки и шлёт автопереходы хоста.</summary>
    /// <param name="delta">Прошедшее время, секунды.</param>
    public void Tick(double delta)
    {
        if (double.IsNaN(delta) || double.IsInfinity(delta) || delta <= 0.0)
        {
            return;
        }

        if (_hostEngine is not null)
        {
            IReadOnlyList<string> outbound = _hostEngine.Tick(delta);
            for (int i = 0; i < outbound.Count; i++)
            {
                Send(outbound[i]);
            }
        }

        _view.Tick(delta);
        if (HelpVisible)
        {
            _helpRemaining -= delta;
            if (_helpRemaining <= 0.0)
            {
                HelpVisible = false;
                _helpRemaining = 0.0;
            }
        }
    }

    /// <summary>Открывает (или продлевает) справку <c>/games</c>.</summary>
    public void OpenHelp()
    {
        HelpVisible = true;
        _helpRemaining = HelpSeconds;
    }

    /// <summary>Закрывает справку <c>/games</c>.</summary>
    /// <returns><see langword="true"/>, если справка была открыта.</returns>
    public bool CloseHelp()
    {
        if (!HelpVisible)
        {
            return false;
        }

        HelpVisible = false;
        _helpRemaining = 0.0;
        return true;
    }

    /// <summary>Возвращает отображаемое имя игрока (из ростера/чата).</summary>
    /// <param name="playerId">PlayerId.</param>
    public string ResolveName(int playerId) => _view.ResolveName(playerId);

    private ActivityInputResult PrepareAnswer(int choice)
    {
        if (choice < 1 || choice > ChatActivityRules.AnswerChoiceCount)
        {
            return LocalNotice("Ответ — число от 1 до 4.");
        }

        if (_view.Phase == ActivityPhase.Idle || _view.Phase == ActivityPhase.Finished)
        {
            return LocalNotice("Сейчас нет активного вопроса.");
        }

        if (_view.Phase != ActivityPhase.Question)
        {
            return LocalNotice("Ответы принимаются только во время вопроса.");
        }

        if (_view.TimeRemaining <= 0.0)
        {
            return LocalNotice("Время на вопрос вышло — ждём следующий.");
        }

        if (_view.AnsweredPlayerIds.Contains(_localPlayerId))
        {
            return LocalNotice("Вы уже ответили на этот вопрос.");
        }

        return new ActivityInputResult(true, "/" + choice.ToString(CultureInfo.InvariantCulture), Array.Empty<ActivityFeedLine>());
    }

    private static ActivityInputResult LocalNotice(string text)
        => new(false, string.Empty, new[] { new ActivityFeedLine(ActivityFeedKind.Notice, text) });

    private void Send(string message)
    {
        try
        {
            _sendChat(message);
        }
        catch (Exception)
        {
            // Сеть закрылась между кадром и отправкой — активности не должны ронять HUD.
        }
    }
}
