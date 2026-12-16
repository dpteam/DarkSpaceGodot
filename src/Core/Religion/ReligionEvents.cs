using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Religion;

/// <summary>Событие религиозной жизни: проповедь, обращение, раскол, слух или скандал.</summary>
public sealed class ReligionEvent
{
    /// <summary>Детерминированный идентификатор события.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Вид события.</summary>
    public ReligionEventKind Kind { get; set; }

    /// <summary>Идентификатор религии.</summary>
    public ulong ReligionId { get; set; }

    /// <summary>Название религии.</summary>
    public string ReligionName { get; set; } = string.Empty;

    /// <summary>Идентификатор организации (0 — события нет).</summary>
    public ulong OrgId { get; set; }

    /// <summary>Название организации.</summary>
    public string OrgName { get; set; } = string.Empty;

    /// <summary>Абсолютный день мира.</summary>
    public long EpochDay { get; set; }

    /// <summary>Заголовок для летописи или слуха.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Текст события.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Значимость 0…1000.</summary>
    public int Severity { get; set; }

    /// <summary>Сдвиг набожности общины −1000…+1000.</summary>
    public int FaithDelta { get; set; }

    /// <summary>Сдвиг репутации веры −1000…+1000.</summary>
    public int ReputationDelta { get; set; }

    /// <summary>Копия события.</summary>
    public ReligionEvent Clone() => new()
    {
        Id = Id,
        Kind = Kind,
        ReligionId = ReligionId,
        ReligionName = ReligionName,
        OrgId = OrgId,
        OrgName = OrgName,
        EpochDay = EpochDay,
        Title = Title,
        Text = Text,
        Severity = Severity,
        FaithDelta = FaithDelta,
        ReputationDelta = ReputationDelta,
    };

    /// <summary>Нормализует событие: перечисление, строки и клампы.</summary>
    /// <param name="fallbackIndex">Индекс для восстановления пустого идентификатора.</param>
    public void Normalize(int fallbackIndex = 0)
    {
        if (!Enum.IsDefined(Kind))
        {
            Kind = ReligionEventKind.Rumour;
        }

        Id = ReligionTextRules.Limit(Id, 48, string.Create(CultureInfo.InvariantCulture, $"event-{fallbackIndex}"));
        ReligionName = ReligionTextRules.Limit(ReligionName, ReligionLimits.MaxNameLength, "вера");
        OrgName = ReligionTextRules.Limit(OrgName, ReligionLimits.MaxNameLength, string.Empty);
        Title = ReligionTextRules.Limit(Title, 96, "Событие веры");
        Text = ReligionTextRules.Limit(Text, 280, string.Empty);
        Severity = Math.Clamp(Severity, 0, 1000);
        FaithDelta = Math.Clamp(FaithDelta, -1000, 1000);
        ReputationDelta = Math.Clamp(ReputationDelta, -1000, 1000);
    }
}

/// <summary>
/// Детерминированный генератор событий религиозной жизни: проповеди, обращения, слухи, расколы.
/// </summary>
/// <remarks>
/// Генератор не мутирует религию, организацию и состояние мира: события — чистые данные для
/// летописи, слухов и будущих диалогов. Все тексты подставляют плейсхолдеры <see cref="ReligionText"/>.
/// </remarks>
public static class ReligionEventGenerator
{
    private static readonly string[] SermonTemplates =
    {
        "«{deity} видит каждый неучтённый груз, {religion} помнит каждую свечу».",
        "«Ремонт — это молитва, а тишина в доке — это исповедь».",
        "«Не ищи знамений в пустоте: знамение — это твой вернувшийся экипаж».",
        "«Десятина не покупает место в чертеже, но открывает двери храма».",
    };

    private static readonly string[] ConversionTemplates =
    {
        "После долгого рейса капитан принял {religion} и принёс первую свечу.",
        "В доке {org} обратил трёх скептиков: их убедила не проповедь, а бесплатный суп.",
        "Семья шахтёров перешла в {religion} после того, как {deity} «уберег» их от обвала.",
    };

    private static readonly string[] RumourTemplates =
    {
        "Говорят, в {org} снова считали десятину дважды.",
        "В очереди у причала шепчутся: {religion} скупает старые свечи.",
        "Говорят, {deity} явился механику во сне и велел переписать журнал.",
    };

    private static readonly string[] PilgrimageTemplates =
    {
        "Караван паломников {religion} вышел к святыне; с ними идут трое безбилетников.",
        "Паломники {religion} вернулись с дороги и принесли чужую молитву.",
    };

    private static readonly string[] MiracleTemplates =
    {
        "В {org} загорелась свеча, которую не зажигали; община зовёт это знамением.",
        "Реактор {org} пережил перегрузку, и жрецы записали это в летопись {religion}.",
    };

    private static readonly string[] ReformTemplates =
    {
        "Собор {religion} сократил пост на один день и повысил десятину.",
        "Старейшины {org} разрешили читать догматы вслух на грузовой палубе.",
    };

    private static readonly string[] ScandalTemplates =
    {
        "Казна {org} не сошлась с книгой десятин: недостача ушла в закрытый рейс.",
        "В келье {org} нашли переписанный догмат и ящик чужой валюты.",
    };

    private static readonly string[] InquisitionTemplates =
    {
        "Инквизиция {religion} начала дознание в доке: ищут тайных еретиков.",
        "Дознаватели {org} проверяют трюмы на запрещённые книги и чужие иконы.",
    };

    private static readonly string[] SchismTemplates =
    {
        "Часть общины {religion} объявила о расколе: у них свой устав и свои свечи.",
        "В {org} случился раскол: меньшая часть ушла, забрав казну и печать.",
    };

    /// <summary>Генерирует одно событие религиозной жизни.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="religion">Религия.</param>
    /// <param name="organization">Организация (может быть <see langword="null"/>).</param>
    /// <param name="epochDay">Абсолютный день мира.</param>
    /// <param name="index">Номер события в серии.</param>
    /// <param name="forcedKind">Желаемый вид события; <see langword="null"/> — процедурный выбор.</param>
    /// <returns>Нормализованное событие.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="religion"/> равен <see langword="null"/>.</exception>
    public static ReligionEvent GenerateEvent(
        ulong worldSeed,
        ReligionDef religion,
        ReligionOrg? organization,
        long epochDay,
        int index,
        ReligionEventKind? forcedKind = null)
    {
        ArgumentNullException.ThrowIfNull(religion);
        ulong root = ReligionSeeds.Root(worldSeed, ReligionSeeds.ContentVersion);
        ulong key = ReligionSeeds.Mix(religion.Id ^ ReligionSeeds.Mix(unchecked((ulong)epochDay)));
        ReligionEventKind kind = forcedKind ?? PickKind(root, key, index);

        string deity = religion.Deities.Count > 0 ? religion.Deities[0].Name : religion.Name;
        string orgName = organization?.Name ?? string.Create(CultureInfo.InvariantCulture, $"община {religion.Name}");
        IReadOnlyList<string> templates = TemplatesFor(kind);
        int templateIndex = ReligionSeeds.Range(
            ReligionSeeds.For(root, ReligionSeedPurpose.SermonPick, key, index, 0),
            0,
            templates.Count);
        int severityBase = kind switch
        {
            ReligionEventKind.Rumour => 120,
            ReligionEventKind.Sermon => 150,
            ReligionEventKind.Conversion => 220,
            ReligionEventKind.Pilgrimage => 250,
            ReligionEventKind.Reform => 300,
            ReligionEventKind.Miracle => 420,
            ReligionEventKind.Scandal => 500,
            ReligionEventKind.Inquisition => 520,
            ReligionEventKind.Schism => 700,
            _ => 200,
        };

        var evt = new ReligionEvent
        {
            Id = string.Create(
                CultureInfo.InvariantCulture,
                $"religion-event-{religion.Id % 100000}-{epochDay}-{index}"),
            Kind = kind,
            ReligionId = religion.Id,
            ReligionName = religion.Name,
            OrgId = organization?.OrgId ?? 0UL,
            OrgName = organization?.Name ?? string.Empty,
            EpochDay = epochDay,
            Title = TitleFor(kind, religion.Name),
            Severity = Math.Clamp(
                severityBase + ReligionSeeds.Range(
                    ReligionSeeds.For(root, ReligionSeedPurpose.EventPick, key, index, 1),
                    0,
                    200),
                0,
                1000),
            FaithDelta = FaithDeltaFor(kind, religion),
            ReputationDelta = ReputationDeltaFor(kind, organization),
        };
        string text = templates[templateIndex]
            .Replace("{org}", orgName, StringComparison.Ordinal);
        evt.Text = ReligionText.Format(text, religion, deity, orgName, null);
        evt.Normalize(index);
        return evt;
    }

    /// <summary>Генерирует серию событий религиозной жизни (детерминированно).</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="religion">Религия.</param>
    /// <param name="organization">Организация (может быть <see langword="null"/>).</param>
    /// <param name="epochDay">Абсолютный день мира.</param>
    /// <param name="count">Число событий (1…64).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="religion"/> равен <see langword="null"/>.</exception>
    public static List<ReligionEvent> Generate(
        ulong worldSeed,
        ReligionDef religion,
        ReligionOrg? organization,
        long epochDay,
        int count)
    {
        ArgumentNullException.ThrowIfNull(religion);
        int total = Math.Clamp(count, 1, 64);
        var events = new List<ReligionEvent>(total);
        for (int i = 0; i < total; i++)
        {
            events.Add(GenerateEvent(worldSeed, religion, organization, epochDay, i));
        }

        return events;
    }

    /// <summary>
    /// Проверяет возможность раскола религии и, если он возможен, возвращает событие раскола.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="religion">Религия.</param>
    /// <param name="organization">Организация (может быть <see langword="null"/>).</param>
    /// <param name="epochDay">Абсолютный день мира.</param>
    /// <returns>Успех с событием раскола либо отказ <see cref="ReligionErrorCode.SchismNotAllowed"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="religion"/> равен <see langword="null"/>.</exception>
    public static ReligionResult<ReligionEvent> EvaluateSchism(
        ulong worldSeed,
        ReligionDef religion,
        ReligionOrg? organization,
        long epochDay)
    {
        ArgumentNullException.ThrowIfNull(religion);
        if (religion.Purity < 500 && religion.Militancy < 400)
        {
            return ReligionResult<ReligionEvent>.Fail(
                ReligionErrorCode.SchismNotAllowed,
                ReligionMessages.For(ReligionErrorCode.SchismNotAllowed));
        }

        ulong root = ReligionSeeds.Root(worldSeed, ReligionSeeds.ContentVersion);
        int threshold = Math.Clamp(((religion.Purity - 500) / 2) + 180 + (religion.Mysticism / 10), 0, 900);
        int roll = ReligionSeeds.Permille(
            ReligionSeeds.For(root, ReligionSeedPurpose.EventPick, religion.Id, epochDay, 77));
        if (roll >= threshold)
        {
            return ReligionResult<ReligionEvent>.Fail(
                ReligionErrorCode.SchismNotAllowed,
                "Община пока не готова к расколу.");
        }

        ReligionEvent evt = GenerateEvent(
            worldSeed,
            religion,
            organization,
            epochDay,
            77,
            ReligionEventKind.Schism);
        return ReligionResult<ReligionEvent>.Ok(evt);
    }

    private static ReligionEventKind PickKind(ulong root, ulong key, int index)
    {
        int roll = ReligionSeeds.Range(
            ReligionSeeds.For(root, ReligionSeedPurpose.EventPick, key, index, 0),
            0,
            100);
        return roll switch
        {
            < 24 => ReligionEventKind.Sermon,
            < 40 => ReligionEventKind.Rumour,
            < 54 => ReligionEventKind.Conversion,
            < 64 => ReligionEventKind.Pilgrimage,
            < 74 => ReligionEventKind.Reform,
            < 82 => ReligionEventKind.Miracle,
            < 90 => ReligionEventKind.Scandal,
            < 97 => ReligionEventKind.Inquisition,
            _ => ReligionEventKind.Schism,
        };
    }

    private static IReadOnlyList<string> TemplatesFor(ReligionEventKind kind) => kind switch
    {
        ReligionEventKind.Sermon => SermonTemplates,
        ReligionEventKind.Conversion => ConversionTemplates,
        ReligionEventKind.Schism => SchismTemplates,
        ReligionEventKind.Scandal => ScandalTemplates,
        ReligionEventKind.Miracle => MiracleTemplates,
        ReligionEventKind.Inquisition => InquisitionTemplates,
        ReligionEventKind.Pilgrimage => PilgrimageTemplates,
        ReligionEventKind.Reform => ReformTemplates,
        _ => RumourTemplates,
    };

    private static string TitleFor(ReligionEventKind kind, string religionName) => kind switch
    {
        ReligionEventKind.Sermon => string.Create(CultureInfo.InvariantCulture, $"Проповедь {religionName}"),
        ReligionEventKind.Conversion => "Новое обращение",
        ReligionEventKind.Schism => string.Create(CultureInfo.InvariantCulture, $"Раскол в {religionName}"),
        ReligionEventKind.Scandal => "Скандал в духовенстве",
        ReligionEventKind.Miracle => "Знамение",
        ReligionEventKind.Inquisition => "Дознание инквизиции",
        ReligionEventKind.Pilgrimage => "Паломничество",
        ReligionEventKind.Reform => "Реформа обряда",
        _ => "Слух на рынке",
    };

    private static int FaithDeltaFor(ReligionEventKind kind, ReligionDef religion) => kind switch
    {
        ReligionEventKind.Sermon => 10 + (religion.Missionary / 20),
        ReligionEventKind.Conversion => 20 + (religion.Missionary / 15),
        ReligionEventKind.Pilgrimage => 25,
        ReligionEventKind.Miracle => 40,
        ReligionEventKind.Reform => -15,
        ReligionEventKind.Scandal => -40,
        ReligionEventKind.Inquisition => -25,
        ReligionEventKind.Schism => -80,
        _ => 0,
    };

    private static int ReputationDeltaFor(ReligionEventKind kind, ReligionOrg? organization) => kind switch
    {
        ReligionEventKind.Sermon => 10,
        ReligionEventKind.Conversion => 15,
        ReligionEventKind.Pilgrimage => 20,
        ReligionEventKind.Miracle => 35,
        ReligionEventKind.Reform => -10,
        ReligionEventKind.Scandal => organization is not null && organization.Corruption > 500 ? -50 : -25,
        ReligionEventKind.Inquisition => -20,
        ReligionEventKind.Schism => -60,
        _ => 0,
    };
}
