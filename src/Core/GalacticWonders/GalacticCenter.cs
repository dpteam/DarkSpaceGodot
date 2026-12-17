using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.GalacticWonders;

/// <summary>Особое существо и одноразовое событие в центре галактики.</summary>
/// <param name="Id">Стабильный идентификатор центра.</param>
/// <param name="Seed">Сид, из которого построен центр.</param>
/// <param name="Name">Имя центра/явления.</param>
/// <param name="Description">Описание для карты и журнала.</param>
/// <param name="PositionAu">Позиция центра в галактических координатах, AU.</param>
/// <param name="RadiusAu">Визуальный радиус, AU.</param>
/// <param name="EntityName">Имя особого существа.</param>
/// <param name="EntityDescription">Кто это и почему с ним нельзя договориться дважды.</param>
/// <param name="ConversationId">Идентификатор диалога для будущего UI.</param>
/// <param name="DialogueLines">Три детерминированные реплики существа.</param>
/// <param name="RewardKind">Вид одноразовой награды.</param>
/// <param name="RewardAmount">Количество награды.</param>
/// <param name="RewardItemId">Идентификатор предмета награды.</param>
/// <param name="EndsGame">Завершает ли встреча игру событием «конец игры».</param>
/// <param name="IsOneTime">Одноразовая ли встреча.</param>
/// <param name="RednessRadiusAu">Радиус градиента покраснения фона, AU.</param>
public sealed record GalacticCenter(
    string Id,
    ulong Seed,
    string Name,
    string Description,
    Vector3D PositionAu,
    double RadiusAu,
    string EntityName,
    string EntityDescription,
    string ConversationId,
    IReadOnlyList<string> DialogueLines,
    WonderRewardKind RewardKind,
    int RewardAmount,
    string RewardItemId,
    bool EndsGame,
    bool IsOneTime,
    double RednessRadiusAu);

/// <summary>Итог встречи в центре галактики.</summary>
/// <param name="Granted">Выдана ли награда в этот раз.</param>
/// <param name="RewardKind">Вид награды.</param>
/// <param name="RewardAmount">Количество награды.</param>
/// <param name="RewardItemId">Идентификатор предмета награды.</param>
/// <param name="Badge">Достижение-маркер.</param>
/// <param name="EndsGame">Сработало ли событие «конец игры».</param>
/// <param name="IsRepeat">Повторная ли это встреча.</param>
/// <param name="Message">Текст для журнала/UI.</param>
public sealed record GalacticCenterVisit(
    bool Granted,
    WonderRewardKind RewardKind,
    int RewardAmount,
    string RewardItemId,
    DiscoveryBadge Badge,
    bool EndsGame,
    bool IsRepeat,
    string Message);

/// <summary>Детерминированный генератор центра галактики.</summary>
public static class GalacticCenterGenerator
{
    /// <summary>Идентификатор центра галактики.</summary>
    public const string CenterId = "galactic-center";

    private static readonly string[] Names =
    {
        "Сердце Галактики",
        "Тихий Венец",
        "Ядро Архитектора",
        "Последний Свет",
    };

    private static readonly string[] EntityNames =
    {
        "Хранитель Ядра",
        "Свидетель Конца",
        "Тот, Кто Считает Звёзды",
        "Молчаливый Архивариус",
        "Первый Голос",
    };

    private static readonly string[] Dialogue =
    {
        "Ты дошёл туда, куда не доходили карты. Это уже ответ.",
        "Галактика не просит тебя остаться. Она просит тебя выбрать.",
        "Я помню каждую звезду, которую ты потушил. И каждую, которую зажёг.",
        "Награда — не золото. Награда — право знать, что было до тебя.",
        "Иди. Или оставайся. В обоих случаях конец уже начался.",
        "Ты — не первый. Но, возможно, первый, кто спросил.",
    };

    private static readonly string[] Descriptions =
    {
        "Особое существо в сердце галактики: один разговор, одна награда и событие «конец игры».",
        "Ядро галактики, где сходятся все маршруты и заканчиваются все карты.",
        "Последний узел навигации: дальше — только выбор игрока и тишина.",
    };

    /// <summary>Создаёт детерминированный центр галактики.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    public static GalacticCenter Generate(ulong worldSeed, int galaxyIndex)
    {
        ulong root = GalacticWonderSeeds.Root(worldSeed);
        ulong key = GalacticWonderSeeds.PackSystem(galaxyIndex, 0);
        ulong seed = GalacticWonderSeeds.For(root, GalacticWonderDomain.GalacticCenter, key, GalacticWonderSeeds.PurposeCenterEntity, 0);
        var random = new DeterministicRandom(seed);

        string name = random.Pick(Names);
        string entity = random.Pick(EntityNames);
        string description = random.Pick(Descriptions);
        int firstLine = random.NextInt(Dialogue.Length);
        var lines = new List<string>(3);
        for (int i = 0; i < 3; i++)
        {
            lines.Add(Dialogue[(firstLine + i) % Dialogue.Length]);
        }

        double radius = random.NextDouble(0.05, 0.10);
        Vector3D position = WonderGeometry.UnitVector(random) * random.NextDouble(0.0, 0.02);
        double rednessRadius = random.NextDouble(30_000.0, 45_000.0);
        var dialogues = new ReadOnlyCollection<string>(lines);

        return new GalacticCenter(
            CenterId,
            seed,
            name,
            description,
            position,
            radius,
            entity,
            "Существо, которое знает о галактике больше, чем позволяет здравый смысл.",
            "galactic-center-" + galaxyIndex.ToString(System.Globalization.CultureInfo.InvariantCulture),
            dialogues,
            WonderRewardKind.EndGame,
            1,
            WonderConstants.ArchitectGiftId,
            EndsGame: true,
            IsOneTime: true,
            rednessRadius);
    }
}

/// <summary>Одноразовая встреча в центре галактики.</summary>
public static class GalacticCenterEncounter
{
    /// <summary>
    /// Разрешает визит в центр: первый визит выдаёт награду и «конец игры», повторный — только текст.
    /// </summary>
    /// <param name="center">Центр галактики.</param>
    /// <param name="alreadyVisited">Был ли игрок здесь раньше.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="center"/> равен <see langword="null"/>.</exception>
    public static GalacticCenterVisit Visit(GalacticCenter center, bool alreadyVisited)
    {
        ArgumentNullException.ThrowIfNull(center);
        if (alreadyVisited)
        {
            return new GalacticCenterVisit(
                false,
                WonderRewardKind.None,
                0,
                string.Empty,
                DiscoveryBadge.None,
                false,
                true,
                "Существо уже сказало всё, что собиралось. Оно смотрит сквозь тебя.");
        }

        return new GalacticCenterVisit(
            true,
            center.RewardKind,
            center.RewardAmount,
            center.RewardItemId,
            DiscoveryBadge.CoreCartographer,
            center.EndsGame,
            false,
            "Разговор окончен. Галактика больше не будет прежней.");
    }
}

/// <summary>Срез фонового градиента к центру галактики.</summary>
/// <param name="DistanceAu">Расстояние до центра, AU.</param>
/// <param name="Redness">Покраснение фона 0..1 (1 — в центре).</param>
/// <param name="Tint">Цвет фонового неба.</param>
/// <param name="StarDensityMultiplier">Множитель плотности звёзд фона.</param>
public readonly record struct GalacticBackgroundSample(
    double DistanceAu,
    double Redness,
    WonderColor Tint,
    double StarDensityMultiplier);

/// <summary>Градиент покраснения фона к центру галактики.</summary>
public static class GalacticCenterGradient
{
    /// <summary>Цвет дальнего фона (край галактики).</summary>
    public static WonderColor OuterTint => new(10, 14, 28);

    /// <summary>Цвет ядра (центр галактики).</summary>
    public static WonderColor InnerTint => new(96, 24, 20);

    /// <summary>Покраснение фона на расстоянии от центра: <c>(1 − d/r)^1.5</c>, 0..1.</summary>
    /// <param name="distanceAu">Расстояние до центра, AU.</param>
    /// <param name="galaxyRadiusAu">Радиус галактики, AU.</param>
    public static double Redness(double distanceAu, double galaxyRadiusAu)
    {
        if (!double.IsFinite(distanceAu) || !double.IsFinite(galaxyRadiusAu) || galaxyRadiusAu <= 0.0)
        {
            return 0.0;
        }

        double normalized = Math.Clamp(distanceAu / galaxyRadiusAu, 0.0, 1.0);
        return Math.Pow(1.0 - normalized, 1.5);
    }

    /// <summary>Цвет фона на расстоянии от центра.</summary>
    /// <param name="distanceAu">Расстояние до центра, AU.</param>
    /// <param name="galaxyRadiusAu">Радиус галактики, AU.</param>
    public static WonderColor Tint(double distanceAu, double galaxyRadiusAu)
        => OuterTint.Lerp(InnerTint, Redness(distanceAu, galaxyRadiusAu));

    /// <summary>Множитель плотности звёзд фона: <c>1 + 2.5·redness</c>.</summary>
    /// <param name="distanceAu">Расстояние до центра, AU.</param>
    /// <param name="galaxyRadiusAu">Радиус галактики, AU.</param>
    public static double StarDensityMultiplier(double distanceAu, double galaxyRadiusAu)
        => 1.0 + (2.5 * Redness(distanceAu, galaxyRadiusAu));

    /// <summary>Полный срез градиента по позиции.</summary>
    /// <param name="positionAu">Позиция в галактических координатах, AU.</param>
    /// <param name="galaxyRadiusAu">Радиус галактики, AU.</param>
    public static GalacticBackgroundSample Sample(Vector3D positionAu, double galaxyRadiusAu)
    {
        double distance = positionAu.Length;
        double redness = Redness(distance, galaxyRadiusAu);
        return new GalacticBackgroundSample(
            distance,
            redness,
            OuterTint.Lerp(InnerTint, redness),
            StarDensityMultiplier(distance, galaxyRadiusAu));
    }
}