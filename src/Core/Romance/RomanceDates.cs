using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Romance;

/// <summary>Погода на свидании (влияет на открытые места).</summary>
public enum RomanceWeather
{
    /// <summary>Ясно.</summary>
    Clear = 0,

    /// <summary>Дождь.</summary>
    Rain = 1,

    /// <summary>Буря.</summary>
    Storm = 2,

    /// <summary>Радиационный фон.</summary>
    Radiation = 3,
}

/// <summary>Описание места свидания.</summary>
public sealed class RomanceVenueDefinition
{
    /// <summary>Место.</summary>
    public RomanceVenueKind Kind { get; init; }

    /// <summary>Название.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Базовая цена в кредитах.</summary>
    public int BaseCost { get; init; }

    /// <summary>Базовое качество 0…1000.</summary>
    public int BaseQuality { get; init; }

    /// <summary>Приватность 0…100 (100 — наедине).</summary>
    public int Privacy { get; init; }

    /// <summary>Открытое место (зависит от погоды).</summary>
    public bool IsOutdoor { get; init; }

    /// <summary>Религиозное место.</summary>
    public bool IsReligious { get; init; }

    /// <summary>Подходящие занятия.</summary>
    public RomanceActivityKind[] Activities { get; init; } = Array.Empty<RomanceActivityKind>();
}

/// <summary>Каталог мест свиданий.</summary>
public static class RomanceVenueCatalog
{
    private static readonly RomanceVenueDefinition[] Definitions =
    {
        new()
        {
            Kind = RomanceVenueKind.Bar,
            Title = "бар",
            BaseCost = 40,
            BaseQuality = 540,
            Privacy = 20,
            Activities = new[]
            {
                RomanceActivityKind.Conversation, RomanceActivityKind.Music,
                RomanceActivityKind.Game, RomanceActivityKind.Meal,
            },
        },
        new()
        {
            Kind = RomanceVenueKind.Park,
            Title = "парк",
            BaseCost = 10,
            BaseQuality = 580,
            Privacy = 40,
            IsOutdoor = true,
            Activities = new[]
            {
                RomanceActivityKind.Walk, RomanceActivityKind.Conversation,
                RomanceActivityKind.Stargazing, RomanceActivityKind.Meal,
            },
        },
        new()
        {
            Kind = RomanceVenueKind.Cabin,
            Title = "каюта",
            BaseCost = 0,
            BaseQuality = 560,
            Privacy = 95,
            Activities = new[]
            {
                RomanceActivityKind.Conversation, RomanceActivityKind.Meal,
                RomanceActivityKind.Music, RomanceActivityKind.Silence,
            },
        },
        new()
        {
            Kind = RomanceVenueKind.Planet,
            Title = "поверхность планеты",
            BaseCost = 80,
            BaseQuality = 620,
            Privacy = 70,
            IsOutdoor = true,
            Activities = new[]
            {
                RomanceActivityKind.Walk, RomanceActivityKind.Stargazing,
                RomanceActivityKind.Conversation,
            },
        },
        new()
        {
            Kind = RomanceVenueKind.Ship,
            Title = "корабль на орбите",
            BaseCost = 60,
            BaseQuality = 600,
            Privacy = 80,
            Activities = new[]
            {
                RomanceActivityKind.Stargazing, RomanceActivityKind.Conversation,
                RomanceActivityKind.Music, RomanceActivityKind.Silence,
            },
        },
        new()
        {
            Kind = RomanceVenueKind.Market,
            Title = "рынок",
            BaseCost = 30,
            BaseQuality = 500,
            Privacy = 10,
            Activities = new[]
            {
                RomanceActivityKind.Walk, RomanceActivityKind.Game,
                RomanceActivityKind.Meal, RomanceActivityKind.Conversation,
            },
        },
        new()
        {
            Kind = RomanceVenueKind.Temple,
            Title = "храм",
            BaseCost = 15,
            BaseQuality = 570,
            Privacy = 60,
            IsReligious = true,
            Activities = new[]
            {
                RomanceActivityKind.Silence, RomanceActivityKind.Conversation,
                RomanceActivityKind.Music,
            },
        },
        new()
        {
            Kind = RomanceVenueKind.ObservationDeck,
            Title = "смотровая палуба",
            BaseCost = 20,
            BaseQuality = 610,
            Privacy = 50,
            Activities = new[]
            {
                RomanceActivityKind.Stargazing, RomanceActivityKind.Silence,
                RomanceActivityKind.Conversation, RomanceActivityKind.Music,
            },
        },
    };

    /// <summary>Все места в порядке перечисления.</summary>
    public static IReadOnlyList<RomanceVenueDefinition> All => Definitions;

    /// <summary>Возвращает описание места.</summary>
    /// <param name="kind">Место.</param>
    public static RomanceVenueDefinition Get(RomanceVenueKind kind)
    {
        int index = (int)kind;
        return index >= 0 && index < Definitions.Length ? Definitions[index] : Definitions[0];
    }

    /// <summary>Проверяет, подходит ли занятие месту.</summary>
    /// <param name="venue">Место.</param>
    /// <param name="activity">Занятие.</param>
    public static bool Supports(RomanceVenueKind venue, RomanceActivityKind activity)
    {
        RomanceActivityKind[] activities = Get(venue).Activities;
        for (int i = 0; i < activities.Length; i++)
        {
            if (activities[i] == activity)
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>Запрос на свидание.</summary>
public sealed class RomanceDateRequest
{
    /// <summary>Отношения.</summary>
    public RomanceRelationship Relationship { get; init; } = new();

    /// <summary>Профиль цели.</summary>
    public RomanceProfile Target { get; init; } = new();

    /// <summary>Место.</summary>
    public RomanceVenueKind Venue { get; init; }

    /// <summary>Занятие.</summary>
    public RomanceActivityKind Activity { get; init; }

    /// <summary>Игровая секунда.</summary>
    public long Second { get; init; }

    /// <summary>Бюджет на свидание в кредитах.</summary>
    public int Budget { get; init; }

    /// <summary>Свидание на виду у других.</summary>
    public bool IsPublic { get; init; }

    /// <summary>Погода.</summary>
    public RomanceWeather Weather { get; init; }

    /// <summary>Число свидетелей.</summary>
    public int Witnesses { get; init; }

    /// <summary>Есть ли другой партнёр.</summary>
    public bool HasOtherPartner { get; init; }
}

/// <summary>Результат свидания.</summary>
public sealed class RomanceDateResult
{
    /// <summary>Место.</summary>
    public RomanceVenueKind Venue { get; set; }

    /// <summary>Занятие.</summary>
    public RomanceActivityKind Activity { get; set; }

    /// <summary>Качество 0…1000.</summary>
    public int Quality { get; set; }

    /// <summary>Исход.</summary>
    public RomanceOutcome Outcome { get; set; }

    /// <summary>Применённые дельты.</summary>
    public RomanceStatDelta Deltas { get; set; } = new();

    /// <summary>Потраченные кредиты.</summary>
    public int Cost { get; set; }

    /// <summary>Короткая сводка.</summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>Реплики/описания.</summary>
    public List<string> Lines { get; set; } = new();

    /// <summary>Риски.</summary>
    public List<RomanceRiskKind> Risks { get; set; } = new();
}

/// <summary>Оценка свиданий по месту, занятию, погоде, бюджету и характеру.</summary>
/// <remarks>
/// Качество — детерминированная сумма базовых и штрафных баллов плюс небольшой
/// детерминированный разброс от сида отношений.
/// </remarks>
public static class RomanceDates
{
    /// <summary>Оценивает свидание и применяет эффект к отношениям.</summary>
    /// <param name="request">Запрос.</param>
    /// <returns>Результат свидания.</returns>
    /// <exception cref="ArgumentNullException">Если запрос или его части равны <see langword="null"/>.</exception>
    public static RomanceDateResult Evaluate(RomanceDateRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Relationship);
        ArgumentNullException.ThrowIfNull(request.Target);
        RomanceRelationship relationship = request.Relationship;
        RomanceProfile target = request.Target;
        target.Normalize();
        relationship.Normalize();
        RomanceVenueDefinition venue = RomanceVenueCatalog.Get(request.Venue);
        int quality = venue.BaseQuality;
        bool supported = RomanceVenueCatalog.Supports(request.Venue, request.Activity);
        quality += supported ? 180 : -220;
        if (target.PreferredVenue == request.Venue)
        {
            quality += 120;
        }

        if (target.PreferredActivity == request.Activity)
        {
            quality += 100;
        }

        if (venue.IsOutdoor)
        {
            quality += request.Weather switch
            {
                RomanceWeather.Clear => 40,
                RomanceWeather.Rain => -90,
                RomanceWeather.Storm => -190,
                RomanceWeather.Radiation => -260,
                _ => 0,
            };
        }

        int budget = RomanceJson.Clamp(request.Budget, 0, 100000);
        quality += Math.Min(150, budget / 8);
        if (request.IsPublic)
        {
            quality -= target.Reservedness / 3;
            quality -= Math.Min(150, Math.Max(0, request.Witnesses) * 4);
            quality -= venue.Privacy / 3;
        }
        else if (venue.Privacy >= 60)
        {
            quality += 60;
        }

        if (venue.IsReligious)
        {
            quality += target.Faith switch
            {
                RomanceFaithKind.ArchitectOrthodox => 120,
                RomanceFaithKind.ArchitectReformist => 90,
                RomanceFaithKind.Keeper => 100,
                RomanceFaithKind.Tribal => 40,
                RomanceFaithKind.Sectant => 30,
                RomanceFaithKind.Secular => -220,
                RomanceFaithKind.Raider => -260,
                _ => 0,
            };
        }

        if (request.Venue == RomanceVenueKind.Bar
            && target.Faith is RomanceFaithKind.ArchitectOrthodox or RomanceFaithKind.Keeper)
        {
            quality -= 160;
        }

        if (request.Venue == RomanceVenueKind.Cabin
            && target.Reservedness >= 70
            && relationship.Stage < RomanceStage.Couple)
        {
            quality -= 240;
        }

        if (request.HasOtherPartner && request.IsPublic)
        {
            quality -= 220;
        }

        quality += relationship.CompatibilityScore / 5 - 100;
        ulong hash = RomanceSeeds.For(
            relationship.Seed == 0UL ? 1UL : relationship.Seed,
            RomanceSeedPurpose.Date,
            RomanceSeeds.Pair(relationship.OwnerId, relationship.TargetId),
            request.Second,
            (int)request.Activity);
        quality += RomanceSeeds.Range(hash, -40, 41);
        quality = RomanceJson.Clamp(quality, 0, 1000);

        var result = new RomanceDateResult
        {
            Venue = request.Venue,
            Activity = request.Activity,
            Quality = quality,
            Cost = venue.BaseCost + budget / 2,
            Outcome = quality >= 650 ? RomanceOutcome.Success
                : quality >= 430 ? RomanceOutcome.Partial
                : quality >= 250 ? RomanceOutcome.Awkward
                : RomanceOutcome.Rejected,
        };

        var delta = new RomanceStatDelta
        {
            Affection = 26,
            Attraction = 22,
            Trust = 10,
            Attachment = 14,
            Passion = 10,
        };
        delta.Scale(quality);
        if (result.Outcome is RomanceOutcome.Awkward or RomanceOutcome.Rejected)
        {
            delta.Grievance = result.Outcome == RomanceOutcome.Rejected ? 80 : 30;
            delta.Trust -= 20;
        }

        result.Deltas = relationship.Stats.Apply(delta);
        relationship.LastDateSecond = Math.Max(0L, request.Second);
        relationship.DateCount = Math.Min(1000000, relationship.DateCount + 1);
        relationship.AddDate(new RomanceDateRecord
        {
            Second = request.Second,
            Venue = request.Venue,
            Activity = request.Activity,
            Quality = quality,
            Outcome = result.Outcome,
        });
        relationship.MarkAction(RomanceActionKind.Date, request.Second);
        relationship.RefreshStage();
        relationship.AddHistory(
            RomanceSource.Date,
            RomanceActionKind.Date,
            request.Second,
            $"{venue.Title}: {ActivityName(request.Activity)}, качество {quality}");

        if (request.HasOtherPartner)
        {
            result.Risks.Add(RomanceRiskKind.Jealousy);
            result.Risks.Add(RomanceRiskKind.Breakup);
        }

        if (request.IsPublic && (target.Reservedness >= 60 || request.Witnesses >= 3))
        {
            result.Risks.Add(RomanceRiskKind.Scandal);
        }

        if (target.Faith == RomanceFaithKind.Sectant && request.Venue != RomanceVenueKind.Temple)
        {
            result.Risks.Add(RomanceRiskKind.SecretExposure);
        }

        if (venue.IsReligious
            && target.Faith is RomanceFaithKind.Raider or RomanceFaithKind.Secular)
        {
            result.Risks.Add(RomanceRiskKind.ReligiousOffense);
        }

        result.Summary = quality >= 650
            ? $"{venue.Title}: вечер удался"
            : quality >= 430
                ? $"{venue.Title}: вышло неплохо"
                : $"{venue.Title}: что-то пошло не так";
        result.Lines.Add(quality >= 650
            ? $"Время с {target.Name} летит незаметно; {venue.Title} будто создан для вас двоих."
            : quality >= 430
                ? $"С {target.Name} было спокойно, хотя пара неловких пауз всё же случилась."
                : $"{target.Name} старается не показывать разочарования, но вечер вышел скомканным.");
        return result;
    }

    /// <summary>Возвращает русское название занятия.</summary>
    /// <param name="activity">Занятие.</param>
    public static string ActivityName(RomanceActivityKind activity) => activity switch
    {
        RomanceActivityKind.Conversation => "разговор",
        RomanceActivityKind.Dance => "танец",
        RomanceActivityKind.Stargazing => "звёзды",
        RomanceActivityKind.Walk => "прогулка",
        RomanceActivityKind.Meal => "ужин",
        RomanceActivityKind.Music => "музыка",
        RomanceActivityKind.Game => "игра",
        RomanceActivityKind.Silence => "тишина",
        _ => "встреча",
    };
}
