using System;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Quests;

namespace DarkSpace.UI.Gameplay.Quests;

/// <summary>
/// Адаптер между диалогом NPC/жителя и ядром личных поручений: генерирует предложение,
/// добавляет его в журнал, принимает/отклоняет и принимает отчёт при возврате к NPC.
/// </summary>
/// <remarks>
/// <para>
/// Класс не зависит от Godot: его можно использовать из хаба станции, города/поселения,
/// поверхности или сетевого хоста. UI-панель <see cref="PersonalQuestOfferPanel"/> лишь показывает
/// данные предложения и поднимает события; хост вызывает методы адаптера и обновляет журнал.
/// </para>
/// <para>
/// Пример подключения в диалоге NPC:
/// <code>
/// var adapter = new QuestDialogAdapter(questService);
/// var offer = adapter.GenerateOffer(PersonalQuestRequest.FromProfile(worldSeed, profile,
///     level: playerLevel, reputation: factionRep, relationship: relation));
/// panel.Open(offer, QuestDialogAdapter.RelationTierLabel(relation));
/// panel.Accepted += o =&gt; adapter.Accept(o, simTime, context);
/// panel.Declined += o =&gt; adapter.Decline(o, simTime);
/// // При возврате к NPC с готовым заданием:
/// QuestResult report = adapter.ReturnToNpc(instanceId, simTime, choiceId, context);
/// </code>
/// </para>
/// </remarks>
public sealed class QuestDialogAdapter
{
    /// <summary>Создаёт адаптер поверх сервиса заданий.</summary>
    /// <param name="service">Сервис заданий.</param>
    public QuestDialogAdapter(QuestService service)
    {
        Service = service ?? throw new ArgumentNullException(nameof(service));
    }

    /// <summary>Сервис заданий, с которым работает адаптер.</summary>
    public QuestService Service { get; }

    /// <summary>Создаёт детерминированное личное поручение по запросу жителя.</summary>
    /// <param name="request">Запрос NPC.</param>
    /// <param name="slot">Необязательный слот.</param>
    public QuestOffer GenerateOffer(PersonalQuestRequest request, int? slot = null)
        => PersonalQuestGenerator.Generate(request, slot);

    /// <summary>Генерирует предложение из профиля NPC (детерминированная обвязка).</summary>
    /// <param name="profile">Профиль NPC.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="level">Уровень игрока.</param>
    /// <param name="reputation">Репутация у фракции NPC.</param>
    /// <param name="relationship">Отношение NPC 0..1000.</param>
    /// <param name="slot">Слот.</param>
    /// <param name="simTime">Игровое время.</param>
    /// <param name="locationName">Имя станции/города/поселения.</param>
    public QuestOffer GenerateOfferFromProfile(
        NpcProfile profile,
        ulong worldSeed,
        int level = 1,
        int reputation = 0,
        int relationship = 300,
        int slot = 0,
        double simTime = 0.0,
        string? locationName = null)
    {
        PersonalQuestRequest request = PersonalQuestRequest.FromProfile(
            worldSeed,
            profile,
            level,
            reputation,
            relationship,
            slot,
            simTime,
            locationName);
        return GenerateOffer(request, slot);
    }

    /// <summary>Добавляет предложение в журнал (если его ещё нет) и возвращает результат.</summary>
    /// <param name="offer">Предложение.</param>
    /// <param name="simTime">Игровое время.</param>
    public QuestResult Offer(QuestOffer offer, double simTime)
    {
        ArgumentNullException.ThrowIfNull(offer);
        if (Service.Log.Find(offer.OfferId) is not null)
        {
            return QuestResult.Ok(Service.Log.Find(offer.OfferId), "Предложение уже в журнале.", "already-offered");
        }

        return Service.Offer(offer, simTime);
    }

    /// <summary>Принимает предложение (при необходимости сначала добавляет его в журнал).</summary>
    /// <param name="offer">Предложение.</param>
    /// <param name="simTime">Игровое время.</param>
    /// <param name="context">Контекст игрока для проверки требований.</param>
    public QuestResult Accept(QuestOffer offer, double simTime, QuestContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(offer);
        if (Service.Log.Find(offer.OfferId) is null)
        {
            QuestResult offered = Service.Offer(offer, simTime);
            if (!offered.Success)
            {
                return offered;
            }
        }

        return Service.Accept(offer.OfferId, simTime, context);
    }

    /// <summary>Отклоняет предложение (при необходимости сначала добавляет его в журнал).</summary>
    /// <param name="offer">Предложение.</param>
    /// <param name="simTime">Игровое время.</param>
    public QuestResult Decline(QuestOffer offer, double simTime)
    {
        ArgumentNullException.ThrowIfNull(offer);
        if (Service.Log.Find(offer.OfferId) is null)
        {
            QuestResult offered = Service.Offer(offer, simTime);
            if (!offered.Success)
            {
                return offered;
            }
        }

        return Service.Decline(offer.OfferId, simTime);
    }

    /// <summary>Принимает отчёт у NPC и завершает личное поручение.</summary>
    /// <param name="instanceId">Id записи журнала.</param>
    /// <param name="simTime">Игровое время.</param>
    /// <param name="choiceId">Выбранный вариант при сдаче (если есть).</param>
    /// <param name="context">Контекст игрока.</param>
    public QuestResult ReturnToNpc(string instanceId, double simTime, string? choiceId = null, QuestContext? context = null)
        => Service.ReturnToNpc(instanceId, simTime, choiceId, context);

    /// <summary>Краткая строка награды для панели/диалога.</summary>
    /// <param name="offer">Предложение.</param>
    public static string DescribeReward(QuestOffer offer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        return offer.Definition.Rewards.Describe();
    }

    /// <summary>Подпись ступени отношения NPC для панели предложения.</summary>
    /// <param name="relationship">Отношение 0..1000.</param>
    public static string RelationTierLabel(int relationship)
    {
        int value = Math.Clamp(relationship, 0, 1000);
        if (value < 100)
        {
            return "настороженное (" + value + "/1000)";
        }

        if (value < 300)
        {
            return "знакомство (" + value + "/1000)";
        }

        if (value < 500)
        {
            return "приятельское (" + value + "/1000)";
        }

        if (value < 700)
        {
            return "дружеское (" + value + "/1000)";
        }

        if (value < 900)
        {
            return "близкое (" + value + "/1000)";
        }

        return "родное (" + value + "/1000)";
    }

    /// <summary>Демо/тестовый хук: детерминированный профиль жителя для проверки выдачи поручения.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="npcSeed">Сид NPC.</param>
    public static NpcProfile CreateDemoProfile(ulong worldSeed, ulong npcSeed = 0x3003UL)
        => NpcProfileGenerator.Generate(new NpcGenerationRequest
        {
            WorldSeed = worldSeed,
            Faction = FactionId.FreeTradersGuild,
            NpcSeed = npcSeed,
            Archetype = NpcArchetype.Barkeep,
            Settlement = SettlementKind.OrbitalStation,
            RaceIndex = 2,
            RaceName = "весперы",
        });

    /// <summary>Демо/тестовый хук: готовое личное поручение для стенда/интеграции.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="simTime">Игровое время.</param>
    public static QuestOffer CreateDemoOffer(ulong worldSeed, double simTime = 0.0)
    {
        NpcProfile profile = CreateDemoProfile(worldSeed);
        PersonalQuestRequest request = PersonalQuestRequest.FromProfile(
            worldSeed,
            profile,
            level: 1,
            reputation: 40,
            relationship: 420,
            slot: 0,
            simTime: simTime,
            locationName: "Станция Тихий Док");
        return PersonalQuestGenerator.Generate(request, 0);
    }
}
