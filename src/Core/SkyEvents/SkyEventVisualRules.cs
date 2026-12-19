using System;

namespace DarkSpace.Core.SkyEvents;

/// <summary>Визуальный канал события неба: какой процедурный объект показывает представление.</summary>
/// <remarks>
/// Канал — контракт между ядром и рендером: поверхность и полёт читают одно и то же отображение,
/// поэтому «звездопад» и пролетающий корабль выглядят одинаково в обоих местах наблюдения, а
/// LowSpec-бюджет задаётся в одном месте. Значения стабильны и попадают в тесты видимости.
/// </remarks>
public enum SkyVisualChannel
{
    /// <summary>Нет визуального объекта (канал не задан).</summary>
    None = 0,

    /// <summary>Серии штрихов (метеоры, болид, падающие обломки).</summary>
    Streaks = 1,

    /// <summary>Полосы сияния.</summary>
    AuroraBands = 2,

    /// <summary>Стены/листы пылевой или кислотной бури.</summary>
    StormSheets = 3,

    /// <summary>Пена прилива у берега.</summary>
    TideFoam = 4,

    /// <summary>Модель пролетающего корабля (торговец, патруль, пираты, «Сектанты»).</summary>
    ShipModel = 5,

    /// <summary>Модель пролетающего астероида.</summary>
    RockModel = 6,

    /// <summary>Точка спутника/станции над горизонтом.</summary>
    SkyPoint = 7,

    /// <summary>Спускаемая капсула.</summary>
    CapsuleModel = 8,

    /// <summary>Тёмный диск затмения.</summary>
    DarkDisc = 9,

    /// <summary>Вспышка звезды.</summary>
    SolarFlare = 10,
}

/// <summary>
/// Правила видимости и бюджетов процедурных объектов неба (PS1/LowSpec) для поверхности и полёта.
/// </summary>
/// <remarks>
/// <para>
/// Чистое ядро без движка: представление (<c>SystemFlightView</c>/<c>SurfaceWorldView</c>) только
/// раскладывает каналы в меши, а количество штрихов/полос берёт отсюда, чтобы LowSpec и обычный
/// режим не расходились между поверхностью и полётом.
/// </para>
/// <para>
/// Правила не меняют расписание событий (<see cref="SkyEventPlanner"/>) и не входят в
/// <c>SimulationSnapshot</c>: это подсказки представлению, а не состояние мира.
/// </para>
/// </remarks>
public static class SkyEventVisualRules
{
    /// <summary>Штрихов метеоров в обычном режиме.</summary>
    public const int NormalStreakCount = 8;

    /// <summary>Штрихов метеоров в LowSpec.</summary>
    public const int LowSpecStreakCount = 4;

    /// <summary>Штрихов падающих обломков в обычном режиме.</summary>
    public const int NormalDebrisStreakCount = 4;

    /// <summary>Штрихов падающих обломков в LowSpec.</summary>
    public const int LowSpecDebrisStreakCount = 3;

    /// <summary>Полос сияния в обычном режиме.</summary>
    public const int NormalAuroraBandCount = 7;

    /// <summary>Полос сияния в LowSpec.</summary>
    public const int LowSpecAuroraBandCount = 4;

    /// <summary>Листов бури в обычном режиме.</summary>
    public const int NormalStormSheetCount = 9;

    /// <summary>Листов бури в LowSpec.</summary>
    public const int LowSpecStormSheetCount = 5;

    /// <summary>Листов пены прилива в обычном режиме.</summary>
    public const int NormalTideFoamCount = 6;

    /// <summary>Листов пены прилива в LowSpec.</summary>
    public const int LowSpecTideFoamCount = 3;

    /// <summary>Минимальный видимый угловой размер события, градусы (меньше — точка теряется на PS1).</summary>
    public const double MinRenderableAngularSizeDeg = 0.15;

    /// <summary>Максимальный угловой размер объекта в полёте, градусы (бури/приливы туда не попадают).</summary>
    public const double MaxFlightAngularSizeDeg = 8.0;

    /// <summary>Визуальный канал события.</summary>
    /// <param name="kind">Тип события неба.</param>
    /// <returns>Канал; для неизвестного значения — <see cref="SkyVisualChannel.None"/>.</returns>
    public static SkyVisualChannel ChannelOf(SkyEventKind kind) => kind switch
    {
        SkyEventKind.MeteorShower => SkyVisualChannel.Streaks,
        SkyEventKind.Bolide => SkyVisualChannel.Streaks,
        SkyEventKind.DebrisFall => SkyVisualChannel.Streaks,
        SkyEventKind.Aurora => SkyVisualChannel.AuroraBands,
        SkyEventKind.DustStorm => SkyVisualChannel.StormSheets,
        SkyEventKind.AcidStorm => SkyVisualChannel.StormSheets,
        SkyEventKind.TideSurge => SkyVisualChannel.TideFoam,
        SkyEventKind.ShipTrade => SkyVisualChannel.ShipModel,
        SkyEventKind.ShipPatrol => SkyVisualChannel.ShipModel,
        SkyEventKind.ShipPirate => SkyVisualChannel.ShipModel,
        SkyEventKind.ShipCult => SkyVisualChannel.ShipModel,
        SkyEventKind.AsteroidPass => SkyVisualChannel.RockModel,
        SkyEventKind.SatellitePass => SkyVisualChannel.SkyPoint,
        SkyEventKind.StationPass => SkyVisualChannel.SkyPoint,
        SkyEventKind.DescentCapsule => SkyVisualChannel.CapsuleModel,
        SkyEventKind.Eclipse => SkyVisualChannel.DarkDisc,
        SkyEventKind.SolarFlare => SkyVisualChannel.SolarFlare,
        _ => SkyVisualChannel.None,
    };

    /// <summary>Канал существует только у поверхности (атмосфера/жидкость).</summary>
    /// <param name="channel">Визуальный канал.</param>
    public static bool IsGroundOnlyChannel(SkyVisualChannel channel)
        => channel is SkyVisualChannel.AuroraBands
            or SkyVisualChannel.StormSheets
            or SkyVisualChannel.TideFoam;

    /// <summary>
    /// Событие уже существует в мире как настоящий якорь, поэтому в полёте его не дублируют
    /// синтетическим мешем (станция — реальный объект той же сцены).
    /// </summary>
    /// <param name="kind">Тип события.</param>
    public static bool IsRealAnchorInFlight(SkyEventKind kind)
        => kind == SkyEventKind.StationPass;

    /// <summary>Видно ли событие этого типа в заданном месте наблюдения.</summary>
    /// <param name="kind">Тип события.</param>
    /// <param name="site">Место наблюдения (поверхность/орбита).</param>
    public static bool ShowsInSite(SkyEventKind kind, SkyEventSite site)
    {
        if (site == SkyEventSite.None)
        {
            return false;
        }

        SkyVisualChannel channel = ChannelOf(kind);
        if (channel == SkyVisualChannel.None)
        {
            return false;
        }

        bool ground = (site & SkyEventSite.Ground) != 0;
        bool orbit = (site & SkyEventSite.Orbit) != 0;
        // Станция в полёте — настоящий якорь сцены: второй синтетической точки не нужно.
        if (orbit && !ground && IsRealAnchorInFlight(kind))
        {
            return false;
        }

        // Атмосферные каналы (сияние, бури, прилив) живут только над площадкой: в вакууме их нет.
        return ground || (orbit && !IsGroundOnlyChannel(channel));
    }

    /// <summary>Сколько штрихов рисовать для события.</summary>
    /// <param name="kind">Тип события (метеоры/болид/обломки).</param>
    /// <param name="lowSpec">Щадящий профиль устройства.</param>
    public static int StreakCount(SkyEventKind kind, bool lowSpec)
    {
        bool debris = kind == SkyEventKind.DebrisFall;
        if (debris)
        {
            return lowSpec ? LowSpecDebrisStreakCount : NormalDebrisStreakCount;
        }

        return lowSpec ? LowSpecStreakCount : NormalStreakCount;
    }

    /// <summary>Сколько полос сияния рисовать.</summary>
    /// <param name="lowSpec">Щадящий профиль устройства.</param>
    public static int AuroraBandCount(bool lowSpec)
        => lowSpec ? LowSpecAuroraBandCount : NormalAuroraBandCount;

    /// <summary>Сколько листов бури рисовать.</summary>
    /// <param name="lowSpec">Щадящий профиль устройства.</param>
    public static int StormSheetCount(bool lowSpec)
        => lowSpec ? LowSpecStormSheetCount : NormalStormSheetCount;

    /// <summary>Сколько листов пены прилива рисовать.</summary>
    /// <param name="lowSpec">Щадящий профиль устройства.</param>
    public static int TideFoamCount(bool lowSpec)
        => lowSpec ? LowSpecTideFoamCount : NormalTideFoamCount;

    /// <summary>
    /// Угловой размер для рендера: кламп к читаемому диапазону, чтобы субпиксельные точки и
    /// «стены в пол-неба» не ломали кадр на 640×480.
    /// </summary>
    /// <param name="angularSizeDeg">Угловой размер из события, градусы.</param>
    /// <param name="site">Место наблюдения (в полёте диапазон уже).</param>
    public static double RenderAngularSizeDeg(double angularSizeDeg, SkyEventSite site)
    {
        if (!double.IsFinite(angularSizeDeg))
        {
            return MinRenderableAngularSizeDeg;
        }

        double max = (site & SkyEventSite.Orbit) != 0 ? MaxFlightAngularSizeDeg : 90.0;
        return Math.Clamp(angularSizeDeg, MinRenderableAngularSizeDeg, max);
    }

    /// <summary>
    /// Есть ли у события, видимого в этом месте, хотя бы один процедурный объект (проверка
    /// полноты каталога: «все реально видно где-то»).
    /// </summary>
    /// <param name="definition">Описание события из каталога.</param>
    public static bool HasVisibleChannel(SkyEventDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return ChannelOf(definition.Kind) != SkyVisualChannel.None
            && ShowsInSite(definition.Kind, definition.Sites);
    }
}