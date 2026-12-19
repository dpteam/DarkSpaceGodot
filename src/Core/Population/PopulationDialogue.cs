using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.MarkovReasoning;
using DarkSpace.Core.Npc;

namespace DarkSpace.Core.Population;

/// <summary>Смысловое действие выбора в диалоге жителя населения.</summary>
public enum PopulationDialogueAction
{
    /// <summary>Обычный переход по ветке.</summary>
    None = 0,

    /// <summary>Закрыть диалог.</summary>
    Close = 1,

    /// <summary>Открыть витрину/ценник жителя.</summary>
    Trade = 2,

    /// <summary>Обмен товарами без кредитов (информационный обмен).</summary>
    Barter = 3,

    /// <summary>Показать слухи.</summary>
    Rumors = 4,

    /// <summary>Открыть доску контрактов станции.</summary>
    MissionBoard = 5,

    /// <summary>Открыть личное поручение жителя.</summary>
    PersonalQuest = 6,
}

/// <summary>Вариант ответа в узле диалога жителя.</summary>
public sealed class PopulationDialogueChoice
{
    internal PopulationDialogueChoice(
        string id,
        string text,
        string? nextNodeId,
        PopulationDialogueAction action)
    {
        Id = id;
        Text = text;
        NextNodeId = nextNodeId;
        Action = action;
    }

    /// <summary>Стабильный id выбора (например, <c>pop.talk</c>, <c>pop.trade.item.0</c>).</summary>
    public string Id { get; }

    /// <summary>Подпись выбора (≤ 42 символов).</summary>
    public string Text { get; }

    /// <summary>Следующий узел или <see langword="null"/>, если выбор закрывает диалог/открывает панель.</summary>
    public string? NextNodeId { get; }

    /// <summary>Смысловое действие для интегратора.</summary>
    public PopulationDialogueAction Action { get; }

    /// <summary>Индекс позиции витрины для выбора покупки (−1 — не применимо).</summary>
    public int TradeItemIndex
    {
        get
        {
            const string prefix = "pop.trade.item.";
            if (!Id.StartsWith(prefix, StringComparison.Ordinal))
            {
                return -1;
            }

            return int.TryParse(
                Id.AsSpan(prefix.Length),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out int index)
                ? index
                : -1;
        }
    }
}

/// <summary>Узел диалогового дерева жителя: 1–3 реплики и 1–4 варианта ответа.</summary>
public sealed class PopulationDialogueNode
{
    internal PopulationDialogueNode(
        string id,
        IReadOnlyList<string> lines,
        IReadOnlyList<PopulationDialogueChoice> choices)
    {
        Id = id;
        Lines = lines;
        Choices = choices;
    }

    /// <summary>Идентификатор узла внутри дерева (корень — <c>root</c>).</summary>
    public string Id { get; }

    /// <summary>Реплики жителя (1–3, каждая ≤ 74 символов).</summary>
    public IReadOnlyList<string> Lines { get; }

    /// <summary>Варианты ответа (1–4).</summary>
    public IReadOnlyList<PopulationDialogueChoice> Choices { get; }
}

/// <summary>Детерминированное диалоговое дерево жителя населения и его реакция на игрока.</summary>
public sealed class PopulationDialogueTree
{
    private readonly Dictionary<string, PopulationDialogueNode> _byId;

    internal PopulationDialogueTree(
        PopulationPlan plan,
        NpcPopulationMember member,
        PopulationPlayerContext context,
        PopulationReaction reaction,
        PopulationTradeQuote trade,
        string rootNodeId,
        IReadOnlyList<PopulationDialogueNode> nodes)
    {
        Plan = plan;
        Member = member;
        Context = context;
        Reaction = reaction;
        Trade = trade;
        RootNodeId = rootNodeId;
        Nodes = nodes;
        _byId = new Dictionary<string, PopulationDialogueNode>(StringComparer.Ordinal);
        for (int i = 0; i < nodes.Count; i++)
        {
            PopulationDialogueNode node = nodes[i];
            if (!_byId.ContainsKey(node.Id))
            {
                _byId[node.Id] = node;
            }
        }
    }

    /// <summary>План населённого места.</summary>
    public PopulationPlan Plan { get; }

    /// <summary>Житель, с которым идёт разговор.</summary>
    public NpcPopulationMember Member { get; }

    /// <summary>Контекст игрока (репутация, розыск, вера, язык).</summary>
    public PopulationPlayerContext Context { get; }

    /// <summary>Реакция жителя на контекст игрока.</summary>
    public PopulationReaction Reaction { get; }

    /// <summary>Котировка витрины/обмена жителя.</summary>
    public PopulationTradeQuote Trade { get; }

    /// <summary>id корневого узла (всегда <c>root</c>).</summary>
    public string RootNodeId { get; }

    /// <summary>Все узлы дерева в стабильном порядке.</summary>
    public IReadOnlyList<PopulationDialogueNode> Nodes { get; }

    /// <summary>Корневой узел.</summary>
    public PopulationDialogueNode Root => FindNode(RootNodeId) ?? Nodes[0];

    /// <summary>Находит узел по id или возвращает <see langword="null"/>.</summary>
    /// <param name="nodeId">Идентификатор узла.</param>
    public PopulationDialogueNode? FindNode(string? nodeId)
        => nodeId is not null && _byId.TryGetValue(nodeId, out PopulationDialogueNode? node) ? node : null;
}

/// <summary>
/// Детерминированный конструктор диалоговых деревьев жителей станции/города/поселения.
/// </summary>
/// <remarks>
/// <para>
/// Дерево полностью выводится из <c>(plan, slot, context)</c>: приветствие, реакция на репутацию
/// и розыск, слухи, витрина/обмен, указание на доску контрактов и личное поручение. Никаких
/// системных часов, <see cref="System.Random"/>, <see cref="Guid"/> или строковых хешей платформы.
/// </para>
/// <para>
/// Лимиты панели диалога 640×480: 3 реплики по 74 символа, 4 выбора по 42 символа. Из любого узла
/// есть выход (закрытие или действие панели), поэтому игрок не может застрять.
/// </para>
/// </remarks>
public static class PopulationDialogueBuilder
{
    /// <summary>Максимум реплик в узле.</summary>
    public const int MaxNodeLines = 3;

    /// <summary>Максимум вариантов ответа в узле.</summary>
    public const int MaxChoices = 4;

    /// <summary>Максимальная длина реплики (символы).</summary>
    public const int MaxLineLength = 74;

    /// <summary>Максимальная длина подписи выбора (символы).</summary>
    public const int MaxChoiceTextLength = 42;

    private const int DialogueSalt = 20;

    /// <summary>Строит дерево диалога жителя по плану и контексту игрока.</summary>
    /// <param name="plan">План населённого места.</param>
    /// <param name="member">Участник населения.</param>
    /// <param name="context">Контекст игрока.</param>
    /// <returns>Детерминированное дерево с реакцией и котировкой.</returns>
    /// <exception cref="ArgumentNullException">Если любой аргумент равен <see langword="null"/>.</exception>
    public static PopulationDialogueTree Build(
        PopulationPlan plan,
        NpcPopulationMember member,
        PopulationPlayerContext context)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(context);

        PopulationReaction reaction = PopulationReactionRules.Resolve(plan, member, context);
        PopulationTradeQuote trade = PopulationTradeRules.Quote(plan, member, reaction);
        string player = NormalizePlayer(context.PlayerName);

        var nodes = new List<PopulationDialogueNode>(8)
        {
            BuildRoot(plan, member, context, reaction, trade, player),
            BuildTalk(plan, member, player),
            BuildRumors(plan, member, player),
        };

        if (trade.RefusesTrade)
        {
            nodes.Add(BuildRefusal(reaction, player));
        }
        else if (trade.HasItems)
        {
            nodes.Add(BuildTrade(plan, member, trade, player));
            nodes.Add(BuildTradeConfirm(player));
            nodes.Add(BuildBarter(trade, player));
            nodes.Add(BuildBarterDone(trade, player));
        }
        else
        {
            nodes.Add(BuildServices(member, player));
        }

        bool boardRelated = IsBoardRelated(member);
        if (boardRelated)
        {
            nodes.Add(BuildBoard(member, player));
        }

        if (member.QuestHooks.Count > 0)
        {
            nodes.Add(BuildQuest(plan, member, player));
        }

        return new PopulationDialogueTree(
            plan,
            member,
            context,
            reaction,
            trade,
            "root",
            nodes.AsReadOnly());
    }

    /// <summary>Строит только корневой узел (для тестов/лёгкого предпросмотра).</summary>
    /// <param name="plan">План населённого места.</param>
    /// <param name="member">Участник населения.</param>
    /// <param name="context">Контекст игрока.</param>
    public static PopulationDialogueNode BuildRoot(
        PopulationPlan plan,
        NpcPopulationMember member,
        PopulationPlayerContext context)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(context);
        PopulationReaction reaction = PopulationReactionRules.Resolve(plan, member, context);
        PopulationTradeQuote trade = PopulationTradeRules.Quote(plan, member, reaction);
        return BuildRoot(plan, member, context, reaction, trade, NormalizePlayer(context.PlayerName));
    }

    private static PopulationDialogueNode BuildRoot(
        PopulationPlan plan,
        NpcPopulationMember member,
        PopulationPlayerContext context,
        PopulationReaction reaction,
        PopulationTradeQuote trade,
        string player)
    {
        var lines = new List<string>(MaxNodeLines)
        {
            Fit(WithPlayer(member.Greeting, player), MaxLineLength),
            Fit(reaction.ReactionLine, MaxLineLength),
        };

        string moodLine = member.Rumors.Count > 0
            ? member.Rumors[(int)(DialogueHash(plan, member, 0) % (ulong)member.Rumors.Count)]
            : member.Lines.Count > 0
                ? member.Lines[(int)(DialogueHash(plan, member, 1) % (ulong)member.Lines.Count)]
                : member.ServiceNote;
        if (!string.IsNullOrWhiteSpace(moodLine))
        {
            lines.Add(Fit(moodLine, MaxLineLength));
        }

        var choices = new List<PopulationDialogueChoice>(MaxChoices)
        {
            new("pop.talk", "Поговорить о жизни", "talk", PopulationDialogueAction.None),
        };

        if (member.Rumors.Count > 0)
        {
            AddOptionalChoice(choices, new PopulationDialogueChoice("pop.rumors", "Какие слухи ходят?", "rumors", PopulationDialogueAction.Rumors));
        }

        if (trade.RefusesTrade)
        {
            AddOptionalChoice(choices, new PopulationDialogueChoice("pop.refuse", "Почему не торгуете?", "refuse", PopulationDialogueAction.None));
        }
        else if (trade.HasItems)
        {
            AddOptionalChoice(choices, new PopulationDialogueChoice("pop.trade", "Покажите товар", "trade", PopulationDialogueAction.Trade));
        }
        else
        {
            AddOptionalChoice(choices, new PopulationDialogueChoice("pop.services", "Какие здесь услуги?", "services", PopulationDialogueAction.None));
        }

        if (member.QuestHooks.Count > 0)
        {
            AddOptionalChoice(choices, new PopulationDialogueChoice("pop.quest", "Есть поручение?", "quest", PopulationDialogueAction.None));
        }
        else if (IsBoardRelated(member))
        {
            AddOptionalChoice(choices, new PopulationDialogueChoice("pop.board", "Где доска контрактов?", "board", PopulationDialogueAction.None));
        }

        AddChoice(choices, new PopulationDialogueChoice("pop.leave", "Уйти", null, PopulationDialogueAction.Close));
        return Node("root", lines, choices);
    }

    private static PopulationDialogueNode BuildTalk(
        PopulationPlan plan,
        NpcPopulationMember member,
        string player)
    {
        var lines = new List<string>(MaxNodeLines);
        int first = (int)(DialogueHash(plan, member, 2) % (ulong)Math.Max(1, member.Lines.Count));
        for (int i = 0; i < 2 && member.Lines.Count > 0; i++)
        {
            string line = WithPlayer(member.Lines[(first + i) % member.Lines.Count], player);
            if (!ContainsText(lines, line))
            {
                lines.Add(Fit(line, MaxLineLength));
            }
        }

        if (lines.Count == 0)
        {
            lines.Add(Fit(member.ServiceNote, MaxLineLength));
        }

        if (member.Topics.Count > 0)
        {
            lines.Add(Fit("Темы для разговора: " + TopicsLine(member), MaxLineLength));
        }

        var choices = new List<PopulationDialogueChoice>(MaxChoices);
        AddChoice(choices, new PopulationDialogueChoice("pop.talk.back", "Спросить ещё", "root", PopulationDialogueAction.None));
        if (member.Rumors.Count > 0)
        {
            AddChoice(choices, new PopulationDialogueChoice("pop.talk.rumors", "Перейти к слухам", "rumors", PopulationDialogueAction.Rumors));
        }

        if (member.QuestHooks.Count > 0)
        {
            AddChoice(choices, new PopulationDialogueChoice("pop.talk.quest", "Спросить о поручении", "quest", PopulationDialogueAction.None));
        }

        AddChoice(choices, new PopulationDialogueChoice("pop.talk.leave", "Попрощаться", null, PopulationDialogueAction.Close));
        return Node("talk", lines, choices);
    }

    private static PopulationDialogueNode BuildRumors(
        PopulationPlan plan,
        NpcPopulationMember member,
        string player)
    {
        var lines = new List<string>(MaxNodeLines);
        int start = (int)(DialogueHash(plan, member, 3) % (ulong)Math.Max(1, member.Rumors.Count));
        for (int i = 0; i < MaxNodeLines && member.Rumors.Count > 0; i++)
        {
            string rumor = member.Rumors[(start + i) % member.Rumors.Count];
            if (!ContainsText(lines, rumor))
            {
                lines.Add(Fit(rumor, MaxLineLength));
            }
        }

        if (lines.Count == 0)
        {
            lines.Add(Fit("Слухов нет. Только смены, очереди и вечная вентиляция.", MaxLineLength));
        }

        var choices = new List<PopulationDialogueChoice>(MaxChoices);
        AddChoice(choices, new PopulationDialogueChoice("pop.rumors.back", "Спасибо, пойду проверю", "root", PopulationDialogueAction.None));
        if (member.QuestHooks.Count > 0)
        {
            AddChoice(choices, new PopulationDialogueChoice("pop.rumors.quest", "Это связано с поручением?", "quest", PopulationDialogueAction.None));
        }

        AddChoice(choices, new PopulationDialogueChoice("pop.rumors.leave", "Уйти", null, PopulationDialogueAction.Close));
        _ = player;
        return Node("rumors", lines, choices);
    }

    private static PopulationDialogueNode BuildTrade(
        PopulationPlan plan,
        NpcPopulationMember member,
        PopulationTradeQuote trade,
        string player)
    {
        var lines = new List<string>(MaxNodeLines);
        string first = TradeLine(trade, 0);
        string second = trade.Items.Count > 1 ? TradeLine(trade, 1) : "Есть ещё пара позиций, но их лучше смотреть на месте.";
        lines.Add(Fit(first, MaxLineLength));
        lines.Add(Fit(second, MaxLineLength));
        if (trade.Barter is { } barter)
        {
            lines.Add(Fit(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Обмен: {barter.GiveQuantity} × {barter.GiveItem} ↔ {barter.GetQuantity} × {barter.GetItem}."),
                MaxLineLength));
        }

        var choices = new List<PopulationDialogueChoice>(MaxChoices);
        for (int i = 0; i < trade.Items.Count && choices.Count < MaxChoices - 3; i++)
        {
            PopulationTradeItem item = trade.Items[i];
            AddChoice(choices, new PopulationDialogueChoice(
                "pop.trade.item." + i.ToString(CultureInfo.InvariantCulture),
                Fit($"Купить: {item.Name} — {item.BuyPrice} кр.", MaxChoiceTextLength),
                "trade_confirm",
                PopulationDialogueAction.Trade));
        }

        if (trade.Barter is not null)
        {
            AddChoice(choices, new PopulationDialogueChoice("pop.barter", "Обмен без кредитов", "barter", PopulationDialogueAction.None));
        }

        AddChoice(choices, new PopulationDialogueChoice("pop.trade.back", "Назад", "root", PopulationDialogueAction.None));
        AddChoice(choices, new PopulationDialogueChoice("pop.trade.leave", "Уйти", null, PopulationDialogueAction.Close));
        _ = plan;
        _ = member;
        _ = player;
        return Node("trade", lines, choices);
    }

    private static PopulationDialogueNode BuildTradeConfirm(string player)
    {
        var lines = new List<string>(MaxNodeLines)
        {
            Fit("Цены окончательные: скидка/наценка уже учтены.", MaxLineLength),
            Fit("Касса жителя — наличными, но чек всё равно запишут в журнал смены.", MaxLineLength),
        };
        var choices = new List<PopulationDialogueChoice>(MaxChoices)
        {
            new("pop.trade.confirm", "Подтвердить и открыть кассу", null, PopulationDialogueAction.Trade),
            new("pop.trade.confirm.back", "Назад", "trade", PopulationDialogueAction.None),
            new("pop.trade.confirm.leave", "Уйти", null, PopulationDialogueAction.Close),
        };
        _ = player;
        return Node("trade_confirm", lines, choices);
    }

    private static PopulationDialogueNode BuildBarter(
        PopulationTradeQuote trade,
        string player)
    {
        PopulationBarterOffer? barter = trade.Barter;
        var lines = new List<string>(MaxNodeLines);
        if (barter is null)
        {
            lines.Add("Обмен сегодня не в ходу: товара мало, а слухов много.");
        }
        else
        {
            lines.Add(Fit(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Меняю {barter.GiveQuantity} × {barter.GiveItem} на {barter.GetQuantity} × {barter.GetItem}."),
                MaxLineLength));
            lines.Add(Fit(barter.Note, MaxLineLength));
        }

        var choices = new List<PopulationDialogueChoice>(MaxChoices);
        if (barter is not null)
        {
            AddChoice(choices, new PopulationDialogueChoice("pop.barter.accept", "Согласен на обмен", "barter_done", PopulationDialogueAction.Barter));
        }

        AddChoice(choices, new PopulationDialogueChoice("pop.barter.back", "Вернуться к ценам", "trade", PopulationDialogueAction.None));
        AddChoice(choices, new PopulationDialogueChoice("pop.barter.leave", "Уйти", null, PopulationDialogueAction.Close));
        _ = player;
        return Node("barter", lines, choices);
    }

    private static PopulationDialogueNode BuildBarterDone(
        PopulationTradeQuote trade,
        string player)
    {
        PopulationBarterOffer? barter = trade.Barter;
        var lines = new List<string>(MaxNodeLines)
        {
            "Договорились. Слухи свежие, товар — как повезёт.",
        };
        if (barter is not null)
        {
            lines.Add(Fit(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Обменяли: {barter.GiveQuantity} × {barter.GiveItem} на {barter.GetQuantity} × {barter.GetItem}."),
                MaxLineLength));
        }

        var choices = new List<PopulationDialogueChoice>(MaxChoices)
        {
            new("pop.barter.done.back", "Ещё вопрос", "root", PopulationDialogueAction.None),
            new("pop.barter.done.leave", "Уйти", null, PopulationDialogueAction.Close),
        };
        _ = player;
        return Node("barter_done", lines, choices);
    }

    private static PopulationDialogueNode BuildRefusal(PopulationReaction reaction, string player)
    {
        var lines = new List<string>(MaxNodeLines)
        {
            Fit(reaction.ReactionLine, MaxLineLength),
        };
        int shown = 0;
        for (int i = 0; i < reaction.Reasons.Count && shown < MaxNodeLines - 1; i++)
        {
            string reason = reaction.Reasons[i];
            if (!string.IsNullOrWhiteSpace(reason))
            {
                lines.Add(Fit("Причина: " + reason, MaxLineLength));
                shown++;
            }
        }

        var choices = new List<PopulationDialogueChoice>(MaxChoices)
        {
            new("pop.refuse.back", "Понятно. Вернусь позже", "root", PopulationDialogueAction.None),
            new("pop.refuse.leave", "Уйти", null, PopulationDialogueAction.Close),
        };
        _ = player;
        return Node("refuse", lines, choices);
    }

    private static PopulationDialogueNode BuildServices(NpcPopulationMember member, string player)
    {
        var lines = new List<string>(MaxNodeLines)
        {
            Fit(member.ServiceNote, MaxLineLength),
        };
        if (member.Services.Count > 0)
        {
            var services = new List<string>(member.Services.Count);
            for (int i = 0; i < member.Services.Count && services.Count < 3; i++)
            {
                services.Add(PopulationCatalog.ServiceLabel(member.Services[i]));
            }

            lines.Add(Fit("Услуги: " + string.Join(", ", services) + ".", MaxLineLength));
        }

        var choices = new List<PopulationDialogueChoice>(MaxChoices)
        {
            new("pop.services.back", "Спасибо", "root", PopulationDialogueAction.None),
            new("pop.services.leave", "Уйти", null, PopulationDialogueAction.Close),
        };
        if (member.QuestHooks.Count > 0)
        {
            AddChoice(choices, new PopulationDialogueChoice("pop.services.quest", "Спросить о поручении", "quest", PopulationDialogueAction.None));
        }

        _ = player;
        return Node("services", lines, choices);
    }

    private static PopulationDialogueNode BuildBoard(NpcPopulationMember member, string player)
    {
        var lines = new List<string>(MaxNodeLines)
        {
            "Доска контрактов — у клерка в канцелярии. Сроки читают до подписи.",
            Fit($"Сменно-вахтенный ориентир: {member.DistrictName}, якорь «{PopulationCatalog.AnchorLabel(member.AnchorKind)}».", MaxLineLength),
        };
        var choices = new List<PopulationDialogueChoice>(MaxChoices)
        {
            new("pop.board.open", "Открыть доску", null, PopulationDialogueAction.MissionBoard),
            new("pop.board.back", "Назад", "root", PopulationDialogueAction.None),
            new("pop.board.leave", "Уйти", null, PopulationDialogueAction.Close),
        };
        _ = player;
        return Node("board", lines, choices);
    }

    private static PopulationDialogueNode BuildQuest(
        PopulationPlan plan,
        NpcPopulationMember member,
        string player)
    {
        var lines = new List<string>(MaxNodeLines);
        int index = (int)(DialogueHash(plan, member, 4) % (ulong)Math.Max(1, member.QuestHooks.Count));
        lines.Add(Fit(member.QuestHooks.Count > 0 ? member.QuestHooks[index] : "Поручений пока нет.", MaxLineLength));
        if (member.QuestHooks.Count > 1)
        {
            string second = member.QuestHooks[(index + 1) % member.QuestHooks.Count];
            lines.Add(Fit(second, MaxLineLength));
        }

        lines.Add(Fit("Условия и награду обсудим у доски: без печати поручение не считается.", MaxLineLength));
        var choices = new List<PopulationDialogueChoice>(MaxChoices)
        {
            new("pop.quest.accept", "Взять поручение", null, PopulationDialogueAction.PersonalQuest),
            new("pop.quest.back", "Назад", "root", PopulationDialogueAction.None),
            new("pop.quest.leave", "Уйти", null, PopulationDialogueAction.Close),
        };
        _ = player;
        return Node("quest", lines, choices);
    }

    private static PopulationDialogueNode Node(
        string id,
        List<string> lines,
        List<PopulationDialogueChoice> choices)
    {
        if (lines.Count == 0)
        {
            lines.Add("...");
        }

        if (lines.Count > MaxNodeLines)
        {
            lines.RemoveRange(MaxNodeLines, lines.Count - MaxNodeLines);
        }

        if (choices.Count == 0)
        {
            choices.Add(new PopulationDialogueChoice("pop." + id + ".leave", "Уйти", null, PopulationDialogueAction.Close));
        }

        if (choices.Count > MaxChoices)
        {
            // Последний выбор всегда оставляем выходом, а лишние вырезаем из середины.
            choices.RemoveRange(MaxChoices - 1, choices.Count - MaxChoices);
        }

        return new PopulationDialogueNode(id, lines.AsReadOnly(), choices.AsReadOnly());
    }

    private static void AddChoice(List<PopulationDialogueChoice> choices, PopulationDialogueChoice choice)
    {
        for (int i = 0; i < choices.Count; i++)
        {
            if (string.Equals(choices[i].Id, choice.Id, StringComparison.Ordinal))
            {
                return;
            }
        }

        if (choices.Count < MaxChoices)
        {
            choices.Add(choice);
        }
    }

    private static void AddOptionalChoice(List<PopulationDialogueChoice> choices, PopulationDialogueChoice choice)
    {
        // Один слот всегда резервируем под «Уйти», чтобы из корня был прямой выход.
        if (choices.Count < MaxChoices - 1)
        {
            AddChoice(choices, choice);
        }
    }

    private static ulong DialogueHash(PopulationPlan plan, NpcPopulationMember member, int index)
        => PopulationSeeds.For(
            plan.RootSeed,
            PopulationSeedPurpose.MemberDialogue,
            member.Seed,
            member.Slot,
            DialogueSalt + index);

    private static string TradeLine(PopulationTradeQuote trade, int index)
    {
        PopulationTradeItem item = trade.Items[index];
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{item.Name}: купить {item.BuyPrice} кр., сдать {item.SellPrice} кр., запас {item.Stock}.");
    }

    private static string TopicsLine(NpcPopulationMember member)
    {
        var parts = new List<string>(3);
        for (int i = 0; i < member.Topics.Count && parts.Count < 3; i++)
        {
            parts.Add(TopicLabel(member.Topics[i]));
        }

        return string.Join(", ", parts);
    }

    private static string TopicLabel(ConversationTopic topic) => topic switch
    {
        ConversationTopic.SmallTalk => "быт",
        ConversationTopic.Work => "работа",
        ConversationTopic.Rumor => "слухи",
        ConversationTopic.Trade => "торговля",
        ConversationTopic.Faith => "вера",
        ConversationTopic.News => "новости",
        ConversationTopic.Ship => "корабли",
        ConversationTopic.Politics => "политика",
        ConversationTopic.Weather => "погода",
        ConversationTopic.Family => "семья",
        ConversationTopic.Gossip => "сплетни",
        ConversationTopic.Recruitment => "наём",
        ConversationTopic.Philosophy => "философия",
        _ => topic.ToString(),
    };

    private static bool IsBoardRelated(NpcPopulationMember member)
        => member.Archetype is NpcArchetype.Courier or NpcArchetype.Guard
            or NpcArchetype.Mercenary or NpcArchetype.Trader
            || member.NotableKind is PopulationNotableKind.Ambassador or PopulationNotableKind.Veteran;

    private static string NormalizePlayer(string? playerName)
    {
        string text = (playerName ?? string.Empty).Trim();
        return text.Length == 0 ? "пилот" : (text.Length <= 24 ? text : text[..24]);
    }

    private static string WithPlayer(string text, string player)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        string result = text.Replace("{player}", player, StringComparison.Ordinal);
        if (!string.Equals(player, "пилот", StringComparison.Ordinal))
        {
            result = result.Replace("пилот", player, StringComparison.Ordinal);
        }

        return result;
    }

    private static string Fit(string? text, int maxLength)
    {
        string value = (text ?? string.Empty).Trim();
        if (value.Length == 0)
        {
            return "…";
        }

        return value.Length <= maxLength ? value : value[..(maxLength - 1)] + "…";
    }

    private static bool ContainsText(List<string> lines, string text)
    {
        for (int i = 0; i < lines.Count; i++)
        {
            if (string.Equals(lines[i], text, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}