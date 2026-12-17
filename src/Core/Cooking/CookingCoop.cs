using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Cooking;

/// <summary>Правила кооп-готовки (данные, без сети).</summary>
/// <remarks>
/// Синергия зависит от наличия шефа и разнообразия ролей. Она добавляется к среднему вкладу
/// участников и влияет на итоговый балл в <see cref="CookingEngine"/>. Сетевой протокол не
/// затрагивается: сессия — локальные данные.
/// </remarks>
public static class CookingCoopRules
{
    /// <summary>Максимум участников на одной кухне.</summary>
    public const int MaxParticipants = 4;

    /// <summary>Вычисляет синергию команды 0..1.</summary>
    /// <param name="participants">Участники.</param>
    public static double Synergy01(IReadOnlyList<CookingParticipant>? participants)
    {
        if (participants is null || participants.Count <= 1)
        {
            return 0.0;
        }

        bool hasHeadChef = false;
        bool hasPrep = false;
        bool hasDishwasher = false;
        for (int i = 0; i < participants.Count; i++)
        {
            switch (participants[i].Role)
            {
                case CookingRole.HeadChef:
                    hasHeadChef = true;
                    break;
                case CookingRole.Prep:
                    hasPrep = true;
                    break;
                case CookingRole.Dishwasher:
                    hasDishwasher = true;
                    break;
            }
        }

        int distinct = (hasHeadChef ? 1 : 0) + (hasPrep ? 1 : 0) + (hasDishwasher ? 1 : 0);
        double roleBonus = (distinct - 1) / 2.0;
        double chefBonus = hasHeadChef ? 0.25 : 0.0;
        return Math.Clamp(0.25 + (roleBonus * 0.35) + chefBonus, 0.0, 1.0);
    }

    /// <summary>Проверяет, можно ли добавить участника (без изменения сессии).</summary>
    /// <param name="participants">Текущие участники.</param>
    /// <param name="candidate">Кандидат.</param>
    public static bool CanAddParticipant(IReadOnlyList<CookingParticipant>? participants, CookingParticipant? candidate)
    {
        if (candidate is null || !candidate.IsValid)
        {
            return false;
        }

        if (participants is null)
        {
            return true;
        }

        if (participants.Count >= MaxParticipants)
        {
            return false;
        }

        for (int i = 0; i < participants.Count; i++)
        {
            if (string.Equals(participants[i].ParticipantId, candidate.ParticipantId, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }
}