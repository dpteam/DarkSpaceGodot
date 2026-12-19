using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.PlanetsExtra;

namespace DarkSpace.Core.UI;

/// <summary>
/// Чистое форматирование подписей, карточек и маршрутов планет-сирот для карты системы и HUD.
/// </summary>
/// <remarks>
/// Не зависит от движка и текущей культуры: все числа и строки строятся в
/// <see cref="CultureInfo.InvariantCulture"/>. Используется картой системы, полётом и unit-тестами.
/// </remarks>
public static class PlanemoUiText
{
    /// <summary>Сколько минут в часе (для форматирования ETA и дедлайнов).</summary>
    private const double MinutesPerHour = 60.0;

    /// <summary>Русское название типа планеты-сироты по ASCII-идентификатору каталога.</summary>
    /// <param name="typeId">Идентификатор архетипа (например, <c>ice_wanderer</c>).</param>
    public static string TypeTitle(string typeId)
    {
        PlanemoDefinition? definition = PlanemoCatalog.FindPlanemo(typeId);
        if (definition is not null)
        {
            return definition.DisplayName;
        }

        return string.IsNullOrWhiteSpace(typeId) ? "Планета-сирота" : typeId;
    }

    /// <summary>Русская подпись редкости планеты-сироты.</summary>
    /// <param name="rarity">Редкость.</param>
    public static string RarityLabel(PlanemoRarity rarity) => rarity switch
    {
        PlanemoRarity.Common => "Обычная",
        PlanemoRarity.Rare => "Редкая",
        PlanemoRarity.Legendary => "Легендарная",
        _ => "Неизвестная",
    };

    /// <summary>Русская подпись привязки планеты-сироты к пространству.</summary>
    /// <param name="anchor">Привязка.</param>
    public static string AnchorLabel(PlanemoAnchor anchor) => anchor switch
    {
        PlanemoAnchor.SystemOutskirts => "окраина системы",
        PlanemoAnchor.InterstellarDrift => "межзвёздный дрейф",
        _ => "неизвестно",
    };

    /// <summary>Русская подпись вида награды с планеты-сироты.</summary>
    /// <param name="kind">Вид награды.</param>
    public static string RewardKindLabel(PlanemoRewardKind kind) => kind switch
    {
        PlanemoRewardKind.Minerals => "Руды и минералы",
        PlanemoRewardKind.Artifacts => "Артефакты",
        PlanemoRewardKind.Salvage => "Обломки и утиль",
        PlanemoRewardKind.ScienceData => "Научные данные",
        PlanemoRewardKind.FuelDepot => "Запас топлива",
        PlanemoRewardKind.ContractLead => "Зацепка для контракта",
        _ => "Ничего",
    };

    /// <summary>Русская подпись типа атмосферы планеты-сироты.</summary>
    /// <param name="atmosphere">Тип атмосферы.</param>
    public static string AtmosphereLabel(PlanemoAtmosphereKind atmosphere) => atmosphere switch
    {
        PlanemoAtmosphereKind.None => "нет",
        PlanemoAtmosphereKind.Thin => "тонкая",
        PlanemoAtmosphereKind.Toxic => "ядовитая",
        PlanemoAtmosphereKind.Ice => "ледяная взвесь",
        PlanemoAtmosphereKind.Lava => "лавовые испарения",
        PlanemoAtmosphereKind.SubsurfaceOcean => "океан под коркой",
        PlanemoAtmosphereKind.HydrogenHelium => "водородно-гелиевая",
        PlanemoAtmosphereKind.Steam => "паровая",
        _ => "неизвестная",
    };

    /// <summary>Русская подпись итога 50/50.</summary>
    /// <param name="outcome">Итог.</param>
    public static string OutcomeLabel(PlanemoOutcome outcome) => outcome switch
    {
        PlanemoOutcome.Payload => "есть сигнал",
        PlanemoOutcome.Empty => "пусто",
        _ => "неизвестно",
    };

    /// <summary>Русская подпись направления исследования.</summary>
    /// <param name="report">Отчёт исследования.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="report"/> равен <see langword="null"/>.</exception>
    public static string ResearchFieldLabel(PlanemoResearchReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return string.IsNullOrWhiteSpace(report.FieldTitle) ? "исследование" : report.FieldTitle;
    }

    /// <summary>Русская подпись вида контракта.</summary>
    /// <param name="kind">Вид контракта.</param>
    public static string ContractKindLabel(PlanemoContractKind kind) => kind switch
    {
        PlanemoContractKind.CargoRecovery => "вывоз груза",
        PlanemoContractKind.Survey => "научная съёмка",
        PlanemoContractKind.RelicHunt => "охота за артефактом",
        PlanemoContractKind.DeadBeacon => "проверка маяка",
        _ => "контракт",
    };

    /// <summary>Подпись режима фильтра карты планет-сирот.</summary>
    /// <param name="filter">Режим фильтра.</param>
    public static string FormatMapFilterLabel(PlanemoMapFilter filter) => filter switch
    {
        PlanemoMapFilter.All => "все сигналы",
        PlanemoMapFilter.Outskirts => "окраина",
        PlanemoMapFilter.Drift => "дрейф",
        PlanemoMapFilter.Undiscovered => "не открытые",
        PlanemoMapFilter.Claimed => "заявленные",
        _ => "все сигналы",
    };

    /// <summary>Подпись статуса: «не открыто», «открыто», «заявлено».</summary>
    /// <param name="discovered">Открыт ли объект сканированием.</param>
    /// <param name="claimed">Заявлена ли находка.</param>
    public static string FormatStatusLabel(bool discovered, bool claimed)
    {
        if (claimed)
        {
            return "заявлено";
        }

        return discovered ? "открыто" : "не открыто";
    }

    /// <summary>Строка типа для карточки: название архетипа, привязка и редкость.</summary>
    /// <param name="instance">Экземпляр планеты-сироты.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    public static string FormatTypeLine(PlanemoInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        return TypeTitle(instance.TypeId)
            + " · " + AnchorLabel(instance.Anchor)
            + " · " + RarityLabel(instance.Rarity);
    }

    /// <summary>
    /// Подсказка сканирования до заявки: «есть сигнал» или «сигнал не обнаружен».
    /// Что именно лежит на поверхности, остаётся скрытым до заявки.
    /// </summary>
    /// <param name="instance">Экземпляр планеты-сироты.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    public static string FormatSignalLine(PlanemoInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        return instance.HasPayload
            ? "СИГНАЛ: есть остаточная энергия и следы груза"
            : "СИГНАЛ: не обнаружен — пустышка или ловушка";
    }

    /// <summary>Строка опасностей и атмосферы для карточки.</summary>
    /// <param name="instance">Экземпляр планеты-сироты.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    public static string FormatHazardsLine(PlanemoInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        var parts = new List<string>(4);
        PlanemoHazard hazards = instance.Hazards;
        if ((hazards & PlanemoHazard.ExtremeCold) != 0)
        {
            parts.Add("холод");
        }

        if ((hazards & PlanemoHazard.Geothermal) != 0)
        {
            parts.Add("геотермальные зоны");
        }

        if ((hazards & PlanemoHazard.Radiation) != 0)
        {
            parts.Add("радиация");
        }

        if ((hazards & PlanemoHazard.ToxicAtmosphere) != 0)
        {
            parts.Add("ядовитая атмосфера");
        }

        if ((hazards & PlanemoHazard.Cryovolcanism) != 0)
        {
            parts.Add("криовулканизм");
        }

        if ((hazards & PlanemoHazard.UnstableCrust) != 0)
        {
            parts.Add("нестабильная кора");
        }

        if ((hazards & PlanemoHazard.DebrisField) != 0)
        {
            parts.Add("поле обломков");
        }

        string atmosphere = instance.HasAtmosphere
            ? "атмосфера: " + AtmosphereLabel(instance.Atmosphere)
            : "без атмосферы";
        return parts.Count == 0
            ? atmosphere + " · опасностей нет"
            : atmosphere + " · " + string.Join(", ", parts);
    }

    /// <summary>Строка условий поверхности: температура, радиация и геотермальный поток.</summary>
    /// <param name="instance">Экземпляр планеты-сироты.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    public static string FormatEnvironmentLine(PlanemoInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{instance.SurfaceTemperatureCelsius:0} °C · {instance.RadiationMillisievertsPerHour:0.0} мЗв/ч · "
            + $"тепло {instance.GeothermalFluxWattsPerSquareMeter:0.00} Вт/м²");
    }

    /// <summary>Форматирует ETA в минутах или часах игрового времени.</summary>
    /// <param name="seconds">Время, с.</param>
    public static string FormatEta(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0.0)
        {
            return "—";
        }

        double minutes = seconds / MinutesPerHour;
        if (minutes < 1.0)
        {
            return "< 1 мин";
        }

        if (minutes < MinutesPerHour)
        {
            return string.Create(CultureInfo.InvariantCulture, $"~{minutes:0} мин");
        }

        return string.Create(CultureInfo.InvariantCulture, $"~{minutes / MinutesPerHour:0.0} ч");
    }

    /// <summary>Строка маршрута: дистанция, сближение и оценка прибытия.</summary>
    /// <param name="route">Расчёт маршрута.</param>
    public static string FormatRouteLine(PlanemoRoutePlan route)
    {
        string distance = CuriosityUiText.FormatDistanceAu(route.DistanceAu);
        string closing = route.IsClosing
            ? "сближение " + FormatSpeed(route.ClosingSpeedAuPerSecond)
            : "дрейф " + FormatSpeed(route.TargetSpeedAuPerSecond);
        return distance + " · " + closing + " · прибытие " + FormatEta(route.EtaSeconds);
    }

    /// <summary>Строка контракта: вид, оплата, срок и требуемое количество.</summary>
    /// <param name="offer">Предложение контракта.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="offer"/> равен <see langword="null"/>.</exception>
    public static string FormatContractLine(PlanemoContractOffer offer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{ContractKindLabel(offer.Kind)} · {offer.PayoutCredits:0} кр · {offer.DeadlineHours} ч · ×{offer.RequiredQuantity}");
    }

    /// <summary>Строка исследования: направление, ценность и публикуемость.</summary>
    /// <param name="report">Отчёт исследования.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="report"/> равен <see langword="null"/>.</exception>
    public static string FormatResearchLine(PlanemoResearchReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{ResearchFieldLabel(report)} · ценность {report.Value}/100 · {(report.IsWorthPublishing ? "публикуется" : "в архив")}");
    }

    /// <summary>Строка стоянки: имя и координаты площадки.</summary>
    /// <param name="site">Стоянка.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="site"/> равен <see langword="null"/>.</exception>
    public static string FormatBaseLine(PlanemoBaseSite site)
    {
        ArgumentNullException.ThrowIfNull(site);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{site.Name} · {FormatCoordinate(site.LatitudeDeg, "ш")} {FormatCoordinate(site.LongitudeDeg, "д")}");
    }

    /// <summary>Строка посадочной площадки: координаты, курс и высота.</summary>
    /// <param name="site">Посадочная площадка.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="site"/> равен <see langword="null"/>.</exception>
    public static string FormatLandingLine(PlanemoLandingSite site)
    {
        ArgumentNullException.ThrowIfNull(site);
        string pad = site.UsesPad ? " · платформа" : string.Empty;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{FormatCoordinate(site.LatitudeDeg, "ш")} {FormatCoordinate(site.LongitudeDeg, "д")} · курс {site.HeadingDeg:0}° · {site.ElevationKm * 1000.0:0} м{pad}");
    }

    /// <summary>
    /// Карточка планеты-сироты для панели карты: свидетельство сигнала, окружение, маршрут,
    /// награда и производные данные. До открытия карточка скрывает детали.
    /// </summary>
    /// <param name="instance">Экземпляр планеты-сироты.</param>
    /// <param name="entry">Запись журнала или <see langword="null"/>, если объект ещё не открыт.</param>
    /// <param name="route">Расчёт маршрута.</param>
    /// <param name="survey">Производные данные для заявленной находки или <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<string> FormatCardLines(
        PlanemoInstance instance,
        PlanemoJournalEntry? entry,
        PlanemoRoutePlan route,
        PlanemoSurveyResult? survey = null)
    {
        ArgumentNullException.ThrowIfNull(instance);
        var lines = new List<string>(9);
        bool discovered = entry is not null;
        bool claimed = entry?.Claimed ?? false;
        lines.Add(discovered ? "◇ " + instance.Name : "◇ Неизвестный сигнал");
        lines.Add(discovered ? FormatTypeLine(instance) : "Тип: не определён · требуется скан");
        lines.Add("Статус: " + FormatStatusLabel(discovered, claimed));
        lines.Add("Маршрут: " + FormatRouteLine(route));
        if (discovered)
        {
            lines.Add(FormatSignalLine(instance));
            lines.Add(FormatHazardsLine(instance));
            lines.Add(FormatEnvironmentLine(instance));
        }

        if (claimed && instance.HasPayload)
        {
            lines.Add(
                "Награда: " + RewardKindLabel(instance.RewardKind)
                + " ×" + instance.RewardQuantity.ToString(CultureInfo.InvariantCulture));
        }
        else if (claimed)
        {
            lines.Add("Итог: пустышка или ловушка — лута нет");
        }

        if (claimed && instance.HasPayload && survey is { } data)
        {
            lines.Add("Исследование: " + FormatResearchLine(data.Research));
            if (data.Contract is { } contract)
            {
                lines.Add("Контракт: " + FormatContractLine(contract));
            }

            if (data.BaseSite is { } baseSite)
            {
                lines.Add("Стоянка: " + FormatBaseLine(baseSite));
            }

            if (data.LandingSite is { } landing)
            {
                lines.Add("Посадка: " + FormatLandingLine(landing));
            }
        }

        return lines;
    }

    /// <summary>Тост ленты уведомлений после сканирования.</summary>
    /// <param name="outcome">Результат сканирования.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="outcome"/> равен <see langword="null"/>.</exception>
    public static string FormatScanToast(PlanemoScanOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        if (outcome.Instance is not { } instance)
        {
            return "СКАН: НИЧЕГО НЕ НАЙДЕНО";
        }

        string prefix = outcome.IsNewDiscovery ? "ОТКРЫТО" : "ПОВТОРНЫЙ СКАН";
        return prefix + ": " + instance.Name + " · " + (outcome.HasSignal ? "ЕСТЬ СИГНАЛ" : "СИГНАЛ НЕ ОБНАРУЖЕН");
    }

    /// <summary>Короткая строка для строки цели после сканирования.</summary>
    /// <param name="outcome">Результат сканирования.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="outcome"/> равен <see langword="null"/>.</exception>
    public static string FormatScanShortMessage(PlanemoScanOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        if (outcome.Instance is not { } instance)
        {
            return "РЯДОМ НЕТ ПЛАНЕТ-СИРОТ";
        }

        return outcome.IsNewDiscovery
            ? "ОТКРЫТО: " + instance.Name
            : "УЖЕ ОТКРЫТО: " + instance.Name + " (×" + (outcome.Entry?.ScanCount ?? 1).ToString(CultureInfo.InvariantCulture) + ")";
    }

    /// <summary>Тост ленты уведомлений после заявки находки.</summary>
    /// <param name="outcome">Результат заявки.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="outcome"/> равен <see langword="null"/>.</exception>
    public static string FormatClaimToast(PlanemoClaimOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        if (outcome.Instance is not { } instance)
        {
            return "ЗАЯВКА: НИЧЕГО НЕ НАЙДЕНО";
        }

        if (outcome.Claim is not { } claim)
        {
            return "ЗАЯВКА: " + outcome.Reason;
        }

        if (!claim.HasPayload)
        {
            return "ПУСТО: " + instance.Name + " · " + instance.RewardText;
        }

        return "НАХОДКА: " + instance.Name + " · " + RewardKindLabel(claim.RewardKind)
            + " ×" + claim.RewardQuantity.ToString(CultureInfo.InvariantCulture)
            + " · " + claim.RewardText;
    }

    /// <summary>Короткая строка для строки цели после заявки.</summary>
    /// <param name="outcome">Результат заявки.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="outcome"/> равен <see langword="null"/>.</exception>
    public static string FormatClaimShortMessage(PlanemoClaimOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        if (outcome.Instance is not { } instance)
        {
            return "РЯДОМ НЕТ ПЛАНЕТ-СИРОТ";
        }

        return outcome.IsClaimed && outcome.Claim is { HasPayload: true }
            ? "НАХОДКА: " + RewardKindLabel(outcome.Claim.RewardKind).ToUpperInvariant()
            : outcome.IsClaimed
                ? "ПУСТО: " + instance.Name
                : outcome.Reason;
    }

    private static string FormatSpeed(double auPerSecond)
    {
        if (!double.IsFinite(auPerSecond) || auPerSecond < 0.0)
        {
            return "—";
        }

        return auPerSecond < 0.01
            ? string.Create(CultureInfo.InvariantCulture, $"{auPerSecond * 1000.0:0.0}·10⁻³ а.е./с")
            : string.Create(CultureInfo.InvariantCulture, $"{auPerSecond:0.000} а.е./с");
    }

    private static string FormatCoordinate(double degrees, string suffix)
        => string.Create(CultureInfo.InvariantCulture, $"{degrees:0.0}°{suffix}");
}