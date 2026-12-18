using System;
using DarkSpace.Core.CosmicEvents;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Media.Reader;

/// <summary>
/// Детерминированный демонстрационный мир инопланетных СМИ для автономной панели: 16 изданий,
/// восемь событий и несколько подписок — без внешних ассетов и без реальных часов.
/// </summary>
/// <remarks>
/// <para>
/// Данные строятся только публичным API ядра СМИ (<see cref="MediaState.GenerateOutlets"/>,
/// <see cref="MediaState.Publish"/>), поэтому демо не дублирует правила генерации и всегда
/// совпадает с игровым миром при том же сиде. Это удобно и для тестов, и для запуска панели
/// без загрузки сцены в редакторе.
/// </para>
/// <para>
/// Бесшовный мир: демо не создаёт отдельный уровень и не телепортирует игрока — это временный
/// <c>MediaState</c> для превью, который заменяется настоящим состоянием через
/// <see cref="MediaReaderModel"/>.
/// </para>
/// </remarks>
public static class MediaReaderDemo
{
    /// <summary>Мировой сид демонстрационного мира.</summary>
    public const ulong DefaultWorldSeed = 0xA11E_4D1A_0001UL;

    /// <summary>Сид владельца демонстрационных изданий.</summary>
    public const ulong DefaultOwnerSeed = 0xA11E_4D1A_0002UL;

    /// <summary>Число изданий демо: все 16 архетипов каталога.</summary>
    public const int OutletCount = 16;

    /// <summary>Число демонстрационных событий.</summary>
    public const int EventCount = 8;

    /// <summary>Стартовая игровая секунда демо (день 2, 00:00).</summary>
    public const long StartSecond = 172_800L;

    /// <summary>Создаёт демонстрационное состояние СМИ.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="outletCount">Число изданий (1..16).</param>
    /// <returns>Состояние с изданиями, статьями и подписками.</returns>
    public static MediaState CreateState(ulong worldSeed = DefaultWorldSeed, int outletCount = OutletCount)
    {
        int count = Math.Clamp(outletCount, 1, MediaOutletCatalog.Count);
        var state = new MediaState(worldSeed, StartSecond);
        state.GenerateOutlets(DefaultOwnerSeed, count, FactionId.VoidSyndicate);
        CosmicEventAddress observer = CosmicEventAddress.System(0, 0, 1, 2, 7, "KX-7");
        var definitions = BuildEvents();
        for (int i = 0; i < definitions.Length; i++)
        {
            MediaEventSignal signal = MediaEventSignal.Create(
                definitions[i].Kind,
                definitions[i].Subject,
                definitions[i].Address,
                StartSecond + (i * 1_800L),
                definitions[i].EventId,
                320 + (i * 90),
                definitions[i].DangerLevel,
                definitions[i].Detail);
            state.Publish(signal, null, observer);
        }

        MediaArticle[] articles = state.Feed.CaptureArticles();
        long latest = StartSecond;
        for (int i = 0; i < articles.Length; i++)
        {
            if (articles[i].PublishedSecond > latest)
            {
                latest = articles[i].PublishedSecond;
            }
        }

        state.AdvanceTo(latest);
        SubscribeDemoOutlets(state, count);
        return state;
    }

    private static void SubscribeDemoOutlets(MediaState state, int outletCount)
    {
        int[] indexes = { 0, 2, 6 };
        int[] priorities = { 3, 2, 1 };
        for (int i = 0; i < indexes.Length; i++)
        {
            int index = Math.Min(indexes[i], outletCount - 1);
            state.Feed.Subscribe(state.Outlets[index].Id, priorities[i]);
        }
    }

    private static EventSeed[] BuildEvents() => new[]
    {
        new EventSeed(
            MediaEventKind.Supernova,
            "Сверхновая KX-9",
            CosmicEventAddress.System(0, 0, 1, 2, 9, "KX-9"),
            1_001UL,
            4,
            "Ударная волна идёт по внешним орбитам."),
        new EventSeed(
            MediaEventKind.War,
            "Кордон у сектора 4",
            CosmicEventAddress.System(0, 0, 2, 4, 21, "VR-21"),
            1_002UL,
            5,
            "Флот закрыл торговый коридор."),
        new EventSeed(
            MediaEventKind.PlayerWanted,
            "Розыск капитана «Тихой»",
            CosmicEventAddress.Body(0, 0, 1, 2, 7, 3, "KX-7", "KX-7 III"),
            1_003UL,
            3,
            "Награда за данные о курсе."),
        new EventSeed(
            MediaEventKind.Revolt,
            "Бунт в куполе Окраина",
            CosmicEventAddress.System(0, 0, 3, 6, 42, "OR-42"),
            1_004UL,
            4,
            "Смена власти и закрытые шлюзы."),
        new EventSeed(
            MediaEventKind.Discovery,
            "Находка у разлома",
            CosmicEventAddress.System(0, 0, 2, 9, 55, "RF-55"),
            1_005UL,
            2,
            "Приборы фиксируют странный сигнал."),
        new EventSeed(
            MediaEventKind.Blockade,
            "Блокада станции Меридиан",
            CosmicEventAddress.System(0, 0, 1, 3, 12, "MD-12"),
            1_006UL,
            4,
            "Фрахт задержан до особого распоряжения."),
        new EventSeed(
            MediaEventKind.Wormhole,
            "Червоточина над KX-7",
            CosmicEventAddress.System(0, 0, 1, 2, 7, "KX-7"),
            1_007UL,
            5,
            "Проход нестабилен и опасен для малых судов."),
        new EventSeed(
            MediaEventKind.Riot,
            "Беспорядки на нижних палубах",
            CosmicEventAddress.System(0, 0, 4, 11, 88, "LB-88"),
            1_008UL,
            3,
            "Патрули стянуты к докам."),
    };

    private readonly record struct EventSeed(
        MediaEventKind Kind,
        string Subject,
        CosmicEventAddress Address,
        ulong EventId,
        int DangerLevel,
        string Detail);
}
