using System;

namespace DarkSpace.Core.Secrets;

/// <summary>
/// Проверка входа в секретную систему: собирает условия правила, знания игрока и контекст,
/// возвращая детерминированное решение с причиной отказа.
/// </summary>
/// <remarks>
/// <para>Порядок проверок фиксирован и одинаков в одиночной игре, кооперативе и тестах:</para>
/// <list type="number">
/// <item><description>неизвестный секрет → <see cref="SecretAccessRefusal.InvalidRequest"/>;</description></item>
/// <item><description>исчезнувшая система → <see cref="SecretAccessRefusal.SystemVanished"/>;</description></item>
/// <item><description>израсходованный одноразовый вход →
/// <see cref="SecretAccessRefusal.AlreadyConsumed"/>;</description></item>
/// <item><description>активный кулдаун → <see cref="SecretAccessRefusal.CooldownActive"/>;</description></item>
/// <item><description>читерский флаг (если разрешён) открывает вход целиком;</description></item>
/// <item><description>координаты → слухи → квест → предмет → ранг.</description></item>
/// </list>
/// <para>
/// Метод не бросает исключений на пустых данных и не меняет состояние: запись визита остаётся
/// делом мира (<see cref="SecretAccessState.RecordVisit"/>).
/// </para>
/// </remarks>
public static class SecretAccessEvaluator
{
    /// <summary>Проверяет, может ли игрок войти в секретную систему.</summary>
    /// <param name="definition">Определение секрета; <see langword="null"/> даёт отказ.</param>
    /// <param name="context">Возможности игрока; <see langword="null"/> трактуется как пустой.</param>
    /// <param name="progress">Знания о секрете; <see langword="null"/> трактуется как пустое состояние.</param>
    /// <param name="clockSecond">Игровая секунда проверки (отрицательная трактуется как 0).</param>
    public static SecretAccessDecision Evaluate(
        SecretSystemDefinition? definition,
        SecretAccessContext? context,
        SecretAccessState? progress,
        long clockSecond)
    {
        if (definition == null)
        {
            return SecretAccessDecision.Deny(
                SecretAccessRefusal.InvalidRequest,
                SecretAccessGateKind.None,
                SecretSystemText.RefusalText(SecretAccessRefusal.InvalidRequest));
        }

        SecretAccessContext player = context ?? SecretAccessContext.Empty;
        SecretAccessState state = progress ?? new SecretAccessState(definition.Id);
        SecretAccessRule rule = definition.Access;
        long now = Math.Max(0L, clockSecond);

        if (state.Availability == SecretAvailability.Vanished)
        {
            return Deny(SecretAccessRefusal.SystemVanished, SecretAccessGateKind.None);
        }

        bool sandbox = player.CheatFlagEnabled && rule.AllowCheatFlag;
        if (state.Availability == SecretAvailability.Consumed && rule.OneShot && !sandbox)
        {
            return Deny(SecretAccessRefusal.AlreadyConsumed, SecretAccessGateKind.None);
        }

        if (rule.CooldownSeconds > 0 && state.LastVisitSecond >= 0L)
        {
            long elapsed = now > state.LastVisitSecond ? now - state.LastVisitSecond : 0L;
            if (elapsed < rule.CooldownSeconds)
            {
                return Deny(SecretAccessRefusal.CooldownActive, SecretAccessGateKind.None);
            }
        }

        if (sandbox)
        {
            return SecretAccessDecision.Allow(
                rule.RequiredGates | SecretAccessGateKind.CheatFlag,
                true,
                SecretSystemText.SandboxGrantText(definition));
        }

        SecretAccessGateKind satisfied = SecretAccessGateKind.None;

        if (rule.Requires(SecretAccessGateKind.Coordinates))
        {
            if (!state.CoordinatesKnown)
            {
                return SecretAccessDecision.Deny(
                    SecretAccessRefusal.CoordinatesUnknown,
                    satisfied,
                    SecretSystemText.RefusalText(SecretAccessRefusal.CoordinatesUnknown));
            }

            satisfied |= SecretAccessGateKind.Coordinates;
        }

        if (rule.Requires(SecretAccessGateKind.Rumors))
        {
            if (state.RumorsHeard < rule.RequiredRumors)
            {
                return SecretAccessDecision.Deny(
                    SecretAccessRefusal.RumorsInsufficient,
                    satisfied,
                    SecretSystemText.RefusalText(SecretAccessRefusal.RumorsInsufficient));
            }

            satisfied |= SecretAccessGateKind.Rumors;
        }

        if (rule.Requires(SecretAccessGateKind.Quest))
        {
            bool done = state.QuestCompleted || player.HasQuest(rule.RequiredQuestId);
            if (!done)
            {
                return SecretAccessDecision.Deny(
                    SecretAccessRefusal.QuestIncomplete,
                    satisfied,
                    SecretSystemText.RefusalText(SecretAccessRefusal.QuestIncomplete));
            }

            satisfied |= SecretAccessGateKind.Quest;
        }

        if (rule.Requires(SecretAccessGateKind.Item))
        {
            if (!player.HasItem(rule.RequiredItemId))
            {
                return SecretAccessDecision.Deny(
                    SecretAccessRefusal.ItemMissing,
                    satisfied,
                    SecretSystemText.RefusalText(SecretAccessRefusal.ItemMissing));
            }

            satisfied |= SecretAccessGateKind.Item;
        }

        if (rule.Requires(SecretAccessGateKind.Rank))
        {
            if (player.Rank < rule.RequiredRank)
            {
                return SecretAccessDecision.Deny(
                    SecretAccessRefusal.RankTooLow,
                    satisfied,
                    SecretSystemText.RefusalText(SecretAccessRefusal.RankTooLow));
            }

            satisfied |= SecretAccessGateKind.Rank;
        }

        if (rule.RequiredGates == SecretAccessGateKind.CheatFlag && !player.CheatFlagEnabled)
        {
            return Deny(SecretAccessRefusal.CheatNotAllowed, satisfied);
        }

        return SecretAccessDecision.Allow(
            satisfied,
            false,
            SecretSystemText.GrantText(definition));
    }

    /// <summary>Проверяет, выполнены ли все обычные условия входа (без записи визита).</summary>
    /// <param name="definition">Определение секрета.</param>
    /// <param name="context">Возможности игрока.</param>
    /// <param name="progress">Знания о секрете.</param>
    /// <param name="clockSecond">Игровая секунда проверки.</param>
    public static bool IsOpen(
        SecretSystemDefinition? definition,
        SecretAccessContext? context,
        SecretAccessState? progress,
        long clockSecond)
        => Evaluate(definition, context, progress, clockSecond).Granted;

    private static SecretAccessDecision Deny(SecretAccessRefusal refusal, SecretAccessGateKind satisfied)
        => SecretAccessDecision.Deny(refusal, satisfied, SecretSystemText.RefusalText(refusal));
}
