using System;
using System.Collections.Generic;
using DarkSpace.Core.Npc;

namespace DarkSpace.Core.Population;

/// <summary>
/// Детерминированные реакции NPC населения на репутацию, розыск, оружие, веру и язык игрока.
/// </summary>
/// <remarks>
/// Возвращает чистые данные для диалога/торговли/журнала; ничего не меняет в мире.
/// Формулировки отказа привязаны к розыску, оружию или языковому барьеру и не являются
/// расовой неприязнью.
/// </remarks>
public static class PopulationReactionRules
{
    /// <summary>Вычисляет реакцию участника на контекст игрока.</summary>
    /// <param name="plan">План места.</param>
    /// <param name="member">Участник населения.</param>
    /// <param name="context">Контекст игрока.</param>
    /// <returns>Реакция: отношение, счёт, множитель цен, отказ, переводчик, реплика и причины.</returns>
    /// <exception cref="ArgumentNullException">Если любой аргумент равен <see langword="null"/>.</exception>
    public static PopulationReaction Resolve(
        PopulationPlan plan,
        NpcPopulationMember member,
        PopulationPlayerContext context)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(context);
        var reasons = new List<string>(4);
        int wanted = Math.Clamp(context.WantedLevel, 0, 6);
        bool translatorRequired = member.TranslatorRequired && !context.TranslatorAvailable;
        bool lawEnforcement = member.Archetype is NpcArchetype.Guard or NpcArchetype.Mercenary;
        bool criminal = member.Archetype is NpcArchetype.Pirate or NpcArchetype.Smuggler;
        bool offersPublicService = ContainsPublicService(member);

        int score = member.PlayerStanding;
        score += Math.Clamp(context.Standing, -1000, 1000) / 5;
        score += Math.Clamp(context.RaceRelation, -1000, 1000) / 10;
        if (context.SameFaith)
        {
            score += 50;
            reasons.Add("общая вера и знакомый календарь обрядов");
        }

        if (translatorRequired)
        {
            score -= 120;
            reasons.Add("инопланетное наречие без переводчика");
        }
        else if (!member.SpeaksCommon && context.TranslatorAvailable)
        {
            score += 15;
            reasons.Add("переводчик сглаживает разговор");
        }

        if (wanted >= 1)
        {
            score -= 35 * wanted;
            reasons.Add("уровень розыска " + wanted.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        if (context.WeaponDrawn)
        {
            score -= 320;
            reasons.Add("оружие в руках");
        }

        if (wanted >= 3)
        {
            if (plan.FactionId == DarkSpace.Core.Factions.FactionId.RustRaiders && criminal)
            {
                reasons.Add("в этом месте свои правила и своя охрана");
            }
            else if (lawEnforcement)
            {
                score -= 260;
                reasons.Add("охрана действует по протоколу розыска");
            }
        }

        bool refusesService = false;
        if (context.WeaponDrawn && offersPublicService && !criminal)
        {
            refusesService = true;
            reasons.Add("сервис закрыт, пока оружие в руках");
        }
        else if (wanted >= 3 && offersPublicService && !criminal)
        {
            refusesService = true;
            reasons.Add("открытые услуги недоступны при розыске 3+");
        }

        score = Math.Clamp(score, -1000, 1000);
        PopulationAttitude attitude = PopulationMemberGenerator.AttitudeFromScore(score);
        if (refusesService)
        {
            if (wanted >= 3 && attitude < PopulationAttitude.Cold)
            {
                attitude = PopulationAttitude.Cold;
            }
            else if (attitude < PopulationAttitude.Wary)
            {
                attitude = PopulationAttitude.Wary;
            }
        }

        if (lawEnforcement && wanted >= 3)
        {
            attitude = PopulationAttitude.Hostile;
        }

        int price = 1000 - (score / 4);
        if (attitude == PopulationAttitude.Hostile)
        {
            price = 1250;
        }

        price = Math.Clamp(price, 800, 1250);
        if (refusesService)
        {
            price = 1000;
        }

        string player = string.IsNullOrWhiteSpace(context.PlayerName) ? "пилот" : context.PlayerName.Trim();
        string line = BuildLine(member, attitude, refusesService, translatorRequired, wanted, context.WeaponDrawn, player);
        if (reasons.Count == 0)
        {
            reasons.Add("обычный визит без особых обстоятельств");
        }

        return new PopulationReaction(
            attitude,
            score,
            price,
            refusesService,
            translatorRequired,
            line,
            reasons.AsReadOnly());
    }

    private static bool ContainsPublicService(NpcPopulationMember member)
    {
        for (int i = 0; i < member.Services.Count; i++)
        {
            PopulationServiceKind service = member.Services[i];
            if (service is PopulationServiceKind.Trade or PopulationServiceKind.Board
                or PopulationServiceKind.Healing or PopulationServiceKind.Repair
                or PopulationServiceKind.Passage or PopulationServiceKind.Blessing
                or PopulationServiceKind.Quest)
            {
                return true;
            }
        }

        return false;
    }

    private static string BuildLine(
        NpcPopulationMember member,
        PopulationAttitude attitude,
        bool refusesService,
        bool translatorRequired,
        int wanted,
        bool weaponDrawn,
        string player)
    {
        if (translatorRequired)
        {
            return $"{member.Name} говорит на наречии «{member.LanguageName}» и показывает на переводчик.";
        }

        if (refusesService)
        {
            if (weaponDrawn)
            {
                return $"{member.Name} поднимает ладони: «{player}, уберите оружие — тогда поговорим».";
            }

            return wanted >= 3
                ? $"{member.Name} качает головой: «{player}, сначала разберитесь с розыском»."
                : $"{member.Name} занят и просит вернуться позже.";
        }

        return attitude switch
        {
            PopulationAttitude.Friendly => $"{member.Name} улыбается: «{player}, рад вас видеть. Спрашивайте».",
            PopulationAttitude.Warm => $"{member.Name} кивает: «{player}, проходите. Чай ещё горячий».",
            PopulationAttitude.Neutral => $"{member.Name} кивает: «{player}, слушаю».",
            PopulationAttitude.Wary => $"{member.Name} присматривается: «{player}, говорите по делу».",
            PopulationAttitude.Cold => $"{member.Name} отвечает сухо: «{player}, время — деньги».",
            PopulationAttitude.Suspicious => $"{member.Name} хмурится: «{player}, не люблю лишних вопросов».",
            _ => $"{member.Name} смотрит настороженно: «{player}, лучше не задерживайтесь».",
        };
    }
}
