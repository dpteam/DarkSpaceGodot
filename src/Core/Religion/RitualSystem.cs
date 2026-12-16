using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Religion;

/// <summary>Наступление праздника в конкретном году и его активность в указанный день.</summary>
public sealed class HolidayOccurrence
{
    /// <summary>Идентификатор праздника.</summary>
    public string HolidayId { get; init; } = string.Empty;

    /// <summary>Название праздника.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Тип праздника.</summary>
    public HolidayKind Kind { get; init; }

    /// <summary>День года начала праздника 0…359.</summary>
    public int DayOfYear { get; init; }

    /// <summary>Абсолютный день мира (начало праздника).</summary>
    public long EpochDay { get; init; }

    /// <summary>Праздник активен в запрошенный день.</summary>
    public bool IsActive { get; init; }
}

/// <summary>Детерминированный календарь праздников религии (год = 360 дней).</summary>
public static class ReligionCalendar
{
    /// <summary>Возвращает день года 0…359 для абсолютного дня мира.</summary>
    /// <param name="epochDay">Абсолютный день мира (может быть отрицательным).</param>
    public static int DayOfYear(long epochDay)
    {
        long mod = epochDay % ReligionLimits.DaysPerYear;
        if (mod < 0)
        {
            mod += ReligionLimits.DaysPerYear;
        }

        return (int)mod;
    }

    /// <summary>Возвращает номер года (floor-деление абсолютного дня на длину года).</summary>
    /// <param name="epochDay">Абсолютный день мира.</param>
    public static int YearOf(long epochDay)
    {
        long year = epochDay / ReligionLimits.DaysPerYear;
        if (epochDay < 0 && epochDay % ReligionLimits.DaysPerYear != 0)
        {
            year--;
        }

        return (int)year;
    }

    /// <summary>Возвращает абсолютный день по номеру года и дню года.</summary>
    /// <param name="yearIndex">Номер года.</param>
    /// <param name="dayOfYear">День года 0…359 (клампится).</param>
    public static long DayInEpoch(int yearIndex, int dayOfYear)
    {
        int day = Math.Clamp(dayOfYear, 0, ReligionLimits.DaysPerYear - 1);
        return ((long)yearIndex * ReligionLimits.DaysPerYear) + day;
    }

    /// <summary>Возвращает праздник религии, активный в абсолютный день, или <see langword="null"/>.</summary>
    /// <param name="religion">Религия.</param>
    /// <param name="epochDay">Абсолютный день мира.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="religion"/> равен <see langword="null"/>.</exception>
    public static HolidayDef? ActiveHoliday(ReligionDef religion, long epochDay)
    {
        ArgumentNullException.ThrowIfNull(religion);
        return religion.FindActiveHoliday(DayOfYear(epochDay));
    }

    /// <summary>Строит расписание всех праздников религии на указанный год.</summary>
    /// <param name="religion">Религия.</param>
    /// <param name="yearIndex">Номер года.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="religion"/> равен <see langword="null"/>.</exception>
    public static List<HolidayOccurrence> BuildYear(ReligionDef religion, int yearIndex)
    {
        ArgumentNullException.ThrowIfNull(religion);
        var result = new List<HolidayOccurrence>(religion.Holidays.Count);
        for (int i = 0; i < religion.Holidays.Count; i++)
        {
            HolidayDef holiday = religion.Holidays[i];
            result.Add(new HolidayOccurrence
            {
                HolidayId = holiday.Id,
                Name = holiday.Name,
                Kind = holiday.Kind,
                DayOfYear = holiday.DayOfYear,
                EpochDay = DayInEpoch(yearIndex, holiday.DayOfYear),
                IsActive = false,
            });
        }

        result.Sort(static (left, right) => left.EpochDay != right.EpochDay
            ? left.EpochDay.CompareTo(right.EpochDay)
            : string.CompareOrdinal(left.HolidayId, right.HolidayId));
        return result;
    }

    /// <summary>Возвращает ближайший праздник (текущий активный или следующий).</summary>
    /// <param name="religion">Религия.</param>
    /// <param name="epochDay">Абсолютный день мира.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="religion"/> равен <see langword="null"/>.</exception>
    public static HolidayOccurrence? NextHoliday(ReligionDef religion, long epochDay)
    {
        ArgumentNullException.ThrowIfNull(religion);
        if (religion.Holidays.Count == 0)
        {
            return null;
        }

        int day = DayOfYear(epochDay);
        HolidayDef? active = religion.FindActiveHoliday(day);
        if (active is not null)
        {
            int elapsed = (day - active.DayOfYear + ReligionLimits.DaysPerYear) % ReligionLimits.DaysPerYear;
            return new HolidayOccurrence
            {
                HolidayId = active.Id,
                Name = active.Name,
                Kind = active.Kind,
                DayOfYear = active.DayOfYear,
                EpochDay = epochDay - elapsed,
                IsActive = true,
            };
        }

        HolidayDef? best = null;
        int bestOffset = int.MaxValue;
        for (int i = 0; i < religion.Holidays.Count; i++)
        {
            HolidayDef holiday = religion.Holidays[i];
            int offset = (holiday.DayOfYear - day + ReligionLimits.DaysPerYear) % ReligionLimits.DaysPerYear;
            if (offset == 0)
            {
                offset = ReligionLimits.DaysPerYear;
            }

            if (offset < bestOffset || (offset == bestOffset && best is not null && string.CompareOrdinal(holiday.Id, best.Id) < 0))
            {
                best = holiday;
                bestOffset = offset;
            }
        }

        if (best is null)
        {
            return null;
        }

        return new HolidayOccurrence
        {
            HolidayId = best.Id,
            Name = best.Name,
            Kind = best.Kind,
            DayOfYear = best.DayOfYear,
            EpochDay = epochDay + bestOffset,
            IsActive = false,
        };
    }
}

/// <summary>Контекст проведения обряда: верующий, организация, день, средства и участники.</summary>
public sealed class RitualContext
{
    /// <summary>Верующий (или игрок), который проводит обряд.</summary>
    public FaithProfile Believer { get; init; } = new();

    /// <summary>Организация, принимающая обряд (может быть <see langword="null"/>).</summary>
    public ReligionOrg? Organization { get; init; }

    /// <summary>Абсолютный день мира.</summary>
    public long EpochDay { get; init; }

    /// <summary>Доступные кредиты у участника.</summary>
    public int Credits { get; init; }

    /// <summary>Сумма добровольного пожертвования для обряда десятины (0 — минимум обряда).</summary>
    public int OfferingCredits { get; init; }

    /// <summary>Доступные товары и припасы.</summary>
    public int Goods { get; init; }

    /// <summary>Число участников обряда.</summary>
    public int Participants { get; init; } = 1;

    /// <summary>Обряд проводится в храме или святилище.</summary>
    public bool InTemple { get; init; }

    /// <summary>Уровень розыска участника (0…6).</summary>
    public int WantedLevel { get; init; }
}

/// <summary>Итог проведения обряда: успех/код, потраченные средства и применённые эффекты.</summary>
public sealed class RitualOutcome
{
    /// <summary>Обряда проведён.</summary>
    public bool Success { get; init; }

    /// <summary>Код причины.</summary>
    public ReligionErrorCode Code { get; init; }

    /// <summary>Русский текст причины или подтверждения.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>Тип обряда.</summary>
    public RitualKind Kind { get; init; }

    /// <summary>День проведения.</summary>
    public long EpochDay { get; init; }

    /// <summary>Потраченные кредиты (включая десятину).</summary>
    public int CreditsSpent { get; init; }

    /// <summary>Потраченные товары.</summary>
    public int GoodsSpent { get; init; }

    /// <summary>Применённые эффекты (с учётом праздничных поправок).</summary>
    public List<RitualEffect> Applied { get; init; } = new();

    /// <summary>Суммарный сдвиг репутации.</summary>
    public int ReputationDelta { get; init; }

    /// <summary>Суммарный сдвиг набожности.</summary>
    public int PietyDelta { get; init; }

    /// <summary>Суммарный сдвиг сомнений.</summary>
    public int DoubtDelta { get; init; }

    /// <summary>Суммарный сдвиг святости организации.</summary>
    public int SanctityDelta { get; init; }

    /// <summary>Суммарное внимание розыска.</summary>
    public int WantedDelta { get; init; }

    /// <summary>Суммарный сдвиг морали.</summary>
    public int MoraleDelta { get; init; }

    /// <summary>Суммарный сдвиг здоровья.</summary>
    public int HealthDelta { get; init; }

    /// <summary>Суммарный сдвиг товаров.</summary>
    public int GoodsDelta { get; init; }

    /// <summary>Суммарное пополнение казны (десятина).</summary>
    public int TreasuryDelta { get; init; }

    /// <summary>Обряд прошёл в праздничный день.</summary>
    public bool IsHoliday { get; init; }
}

/// <summary>Правила и исполнение обрядов: требования, эффекты, кулдауны и календарь.</summary>
public static class RitualSystem
{
    /// <summary>Минимальная воинственность религии для обряда инквизиции.</summary>
    public const int MinInquisitionMilitancy = 300;

    /// <summary>Проверяет, можно ли провести обряд.</summary>
    /// <param name="religion">Религия.</param>
    /// <param name="ritual">Обряд.</param>
    /// <param name="context">Контекст проведения.</param>
    /// <returns>Успех или отказ с кодом и русским текстом.</returns>
    /// <exception cref="ArgumentNullException">Если любой из аргументов равен <see langword="null"/>.</exception>
    public static ReligionResult CanPerform(ReligionDef religion, RitualDef ritual, RitualContext context)
    {
        ArgumentNullException.ThrowIfNull(religion);
        ArgumentNullException.ThrowIfNull(ritual);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(context.Believer);

        FaithProfile believer = context.Believer;
        if (believer.ReligionId != 0UL && believer.ReligionId != religion.Id)
        {
            return ReligionMessages.Fail(ReligionErrorCode.InvalidFaithProfile, "Верующий относится к другой вере.");
        }

        if (believer.EffectiveDevotion < ritual.MinPiety)
        {
            return ReligionMessages.Fail(ReligionErrorCode.InsufficientPiety);
        }

        if (context.Participants < ritual.MinParticipants)
        {
            return ReligionMessages.Fail(ReligionErrorCode.RitualNotAllowed, "Недостаточно участников обряда.");
        }

        if (context.Goods < ritual.MinGoods)
        {
            return ReligionMessages.Fail(ReligionErrorCode.InsufficientGoods);
        }

        int requiredCredits = RequiredCredits(ritual, context);
        if (context.Credits < requiredCredits)
        {
            return ReligionMessages.Fail(ReligionErrorCode.InsufficientFunds);
        }

        if (ritual.NeedsTemple && !context.InTemple)
        {
            return ReligionMessages.Fail(ReligionErrorCode.RitualNotAllowed, "Обряд проводится только в храме.");
        }

        if (ritual.NeedsHoliday && ReligionCalendar.ActiveHoliday(religion, context.EpochDay) is null)
        {
            return ReligionMessages.Fail(ReligionErrorCode.WrongDay);
        }

        if (ritual.MinSanctity > 0)
        {
            if (context.Organization is null)
            {
                return ReligionMessages.Fail(ReligionErrorCode.RitualNotAllowed, "Нужна религиозная организация.");
            }

            if (context.Organization.Sanctity < ritual.MinSanctity)
            {
                return ReligionMessages.Fail(ReligionErrorCode.InsufficientSanctity);
            }
        }

        if (ritual.Kind == RitualKind.Inquisition && religion.Militancy < MinInquisitionMilitancy)
        {
            return ReligionMessages.Fail(ReligionErrorCode.RitualNotAllowed, "Эта вера не ведёт инквизицию.");
        }

        if (ritual.CooldownDays > 0
            && believer.LastRitualDay >= 0
            && context.EpochDay - believer.LastRitualDay < ritual.CooldownDays)
        {
            return ReligionMessages.Fail(ReligionErrorCode.AlreadyPerformed);
        }

        return ReligionResult.Ok();
    }

    /// <summary>
    /// Проводит обряд: проверяет требования, списывает средства, применяет эффекты к верующему и организации.
    /// </summary>
    /// <param name="religion">Религия.</param>
    /// <param name="kind">Тип обряда.</param>
    /// <param name="context">Контекст проведения; профиль веры и организация мутируются.</param>
    /// <returns>Итог обряда; при отказе <see cref="RitualOutcome.Success"/> равен <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="religion"/> или <paramref name="context"/> равны <see langword="null"/>.</exception>
    public static RitualOutcome Perform(ReligionDef religion, RitualKind kind, RitualContext context)
    {
        ArgumentNullException.ThrowIfNull(religion);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(context.Believer);
        RitualDef? ritual = religion.FindRitual(kind);
        if (ritual is null)
        {
            return new RitualOutcome
            {
                Success = false,
                Code = ReligionErrorCode.UnknownRitual,
                Message = ReligionMessages.For(ReligionErrorCode.UnknownRitual),
                Kind = kind,
                EpochDay = context.EpochDay,
            };
        }

        ReligionResult check = CanPerform(religion, ritual, context);
        if (!check.Success)
        {
            return new RitualOutcome
            {
                Success = false,
                Code = check.Code,
                Message = check.Message,
                Kind = kind,
                EpochDay = context.EpochDay,
            };
        }

        HolidayDef? activeHoliday = ReligionCalendar.ActiveHoliday(religion, context.EpochDay);
        bool isHoliday = activeHoliday is not null;
        int creditsSpent = RequiredCredits(ritual, context);
        FaithProfile believer = context.Believer;
        ReligionOrg? organization = context.Organization;

        int piety = 0;
        int doubt = 0;
        int reputation = 0;
        int sanctity = 0;
        int wanted = 0;
        int morale = 0;
        int health = 0;
        int goods = 0;
        int treasury = 0;
        var applied = new List<RitualEffect>(ritual.Effects.Count);

        for (int i = 0; i < ritual.Effects.Count; i++)
        {
            RitualEffect effect = ritual.Effects[i];
            int amount = effect.Amount;
            if (isHoliday && (kind == RitualKind.Festival || kind == RitualKind.Procession) && amount > 0)
            {
                amount += amount / 4;
            }

            applied.Add(new RitualEffect(effect.Kind, amount));
            switch (effect.Kind)
            {
                case RitualEffectKind.Piety:
                    piety += amount;
                    believer.Devotion = Math.Clamp(believer.Devotion + amount, 0, 1000);
                    break;
                case RitualEffectKind.Doubt:
                    doubt += amount;
                    believer.Doubt = Math.Clamp(believer.Doubt + amount, 0, 1000);
                    break;
                case RitualEffectKind.Reputation:
                    reputation += amount;
                    if (organization is not null)
                    {
                        organization.AttitudeToPlayer = Math.Clamp(organization.AttitudeToPlayer + amount, -1000, 1000);
                    }

                    break;
                case RitualEffectKind.Sanctity:
                    sanctity += amount;
                    if (organization is not null)
                    {
                        organization.Sanctity = Math.Clamp(organization.Sanctity + amount, 0, 1000);
                    }

                    break;
                case RitualEffectKind.Wanted:
                    wanted += amount;
                    break;
                case RitualEffectKind.Morale:
                    morale += amount;
                    break;
                case RitualEffectKind.Health:
                    health += amount;
                    break;
                case RitualEffectKind.Goods:
                    goods += amount;
                    break;
                case RitualEffectKind.Treasury:
                    treasury += amount;
                    break;
            }
        }

        if (kind == RitualKind.Tithe)
        {
            treasury += creditsSpent;
            believer.TithePaidCredits = Math.Clamp(believer.TithePaidCredits + creditsSpent, 0, 10_000_000);
            if (organization is not null)
            {
                organization.Economy.TreasuryCredits = Math.Clamp(
                    organization.Economy.TreasuryCredits + creditsSpent,
                    0,
                    100_000_000);
            }
        }

        if (organization is not null && morale > 0)
        {
            organization.AttitudeToPlayer = Math.Clamp(organization.AttitudeToPlayer + (morale / 10), -1000, 1000);
        }

        believer.RitualsAttended = Math.Clamp(believer.RitualsAttended + 1, 0, 1_000_000);
        believer.LastRitualDay = context.EpochDay;
        if (kind == RitualKind.Pilgrimage)
        {
            believer.Pilgrimages = Math.Clamp(believer.Pilgrimages + 1, 0, 10_000);
        }

        believer.Normalize();
        return new RitualOutcome
        {
            Success = true,
            Code = ReligionErrorCode.None,
            Message = string.Create(CultureInfo.InvariantCulture, $"Обряд «{ritual.Name}» проведён."),
            Kind = kind,
            EpochDay = context.EpochDay,
            CreditsSpent = creditsSpent,
            GoodsSpent = ritual.MinGoods,
            Applied = applied,
            ReputationDelta = reputation,
            PietyDelta = piety,
            DoubtDelta = doubt,
            SanctityDelta = sanctity,
            WantedDelta = wanted,
            MoraleDelta = morale,
            HealthDelta = health,
            GoodsDelta = goods,
            TreasuryDelta = treasury,
            IsHoliday = isHoliday,
        };
    }

    /// <summary>Вычисляет обязательные кредиты для обряда с учётом пожертвования.</summary>
    /// <param name="ritual">Обряд.</param>
    /// <param name="context">Контекст.</param>
    public static int RequiredCredits(RitualDef ritual, RitualContext context)
    {
        ArgumentNullException.ThrowIfNull(ritual);
        ArgumentNullException.ThrowIfNull(context);
        if (ritual.Kind != RitualKind.Tithe)
        {
            return Math.Max(0, ritual.MinCredits);
        }

        int offering = context.OfferingCredits <= 0 ? ritual.MinCredits : context.OfferingCredits;
        return Math.Max(ritual.MinCredits, Math.Clamp(offering, 0, 1_000_000));
    }
}
