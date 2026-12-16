using System;
using System.Linq;
using DarkSpace.Core.Religion;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты календаря и обрядов: требования, эффекты, кулдауны, десятина и инквизиция.</summary>
public sealed class ReligionRitualTests
{
    [Fact]
    public void Calendar_DayOfYearAndYear_HandleNegativeAndWrap()
    {
        Assert.Equal(0, ReligionCalendar.DayOfYear(0L));
        Assert.Equal(359, ReligionCalendar.DayOfYear(359L));
        Assert.Equal(0, ReligionCalendar.DayOfYear(360L));
        Assert.Equal(359, ReligionCalendar.DayOfYear(-1L));
        Assert.Equal(0, ReligionCalendar.DayOfYear(-360L));
        Assert.Equal(5, ReligionCalendar.DayOfYear(-355L));
        Assert.Equal(0, ReligionCalendar.YearOf(0L));
        Assert.Equal(1, ReligionCalendar.YearOf(360L));
        Assert.Equal(-1, ReligionCalendar.YearOf(-1L));
        Assert.Equal(-1, ReligionCalendar.YearOf(-360L));
        Assert.Equal(725L, ReligionCalendar.DayInEpoch(2, 5));
        Assert.Equal(719L, ReligionCalendar.DayInEpoch(1, 999));
        Assert.Equal(0L, ReligionCalendar.DayInEpoch(0, -10));
    }

    [Fact]
    public void Calendar_BuildYear_IsSortedDeterministicAndInYearBounds()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.PilgrimWay, religionSeed: 7UL);
        var first = ReligionCalendar.BuildYear(religion, 3);
        var second = ReligionCalendar.BuildYear(religion, 3);
        Assert.Equal(religion.Holidays.Count, first.Count);
        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(first[i].HolidayId, second[i].HolidayId);
            Assert.Equal(first[i].EpochDay, second[i].EpochDay);
            Assert.Equal(first[i].DayOfYear, second[i].DayOfYear);
            Assert.InRange(first[i].EpochDay, 3L * 360L, (3L * 360L) + 359L);
            Assert.False(first[i].IsActive);
            if (i > 0)
            {
                Assert.True(first[i - 1].EpochDay <= first[i].EpochDay);
            }
        }
    }

    [Fact]
    public void Calendar_ActiveHoliday_RespectsDuration()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion();
        religion.Holidays.Clear();
        religion.Holidays.Add(new HolidayDef
        {
            Id = "holiday-test",
            Name = "Долгий праздник",
            Kind = HolidayKind.HighHolyDay,
            DayOfYear = 10,
            DurationDays = 3,
            Description = "тест",
        });
        religion.Normalize();
        Assert.Null(ReligionCalendar.ActiveHoliday(religion, ReligionCalendar.DayInEpoch(0, 9)));
        Assert.NotNull(ReligionCalendar.ActiveHoliday(religion, ReligionCalendar.DayInEpoch(0, 10)));
        Assert.NotNull(ReligionCalendar.ActiveHoliday(religion, ReligionCalendar.DayInEpoch(0, 12)));
        Assert.Null(ReligionCalendar.ActiveHoliday(religion, ReligionCalendar.DayInEpoch(0, 13)));
        Assert.NotNull(ReligionCalendar.ActiveHoliday(religion, ReligionCalendar.DayInEpoch(5, 11)));
        Assert.Equal("holiday-test", religion.FindActiveHoliday(11)!.Id);
    }

    [Fact]
    public void Calendar_NextHoliday_ReturnsActiveOrStrictlyUpcoming()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.Monotheism, religionSeed: 21UL);
        HolidayDef holiday = religion.Holidays[0];
        long start = ReligionCalendar.DayInEpoch(2, holiday.DayOfYear);
        HolidayOccurrence? active = ReligionCalendar.NextHoliday(religion, start);
        Assert.NotNull(active);
        Assert.True(active!.IsActive);
        Assert.Equal(holiday.DayOfYear, active.DayOfYear);

        long quietDay = -1L;
        for (long day = start; day < start + 360L; day++)
        {
            if (ReligionCalendar.ActiveHoliday(religion, day) is null)
            {
                quietDay = day;
                break;
            }
        }

        Assert.True(quietDay >= 0L);
        HolidayOccurrence? upcoming = ReligionCalendar.NextHoliday(religion, quietDay);
        Assert.NotNull(upcoming);
        Assert.False(upcoming!.IsActive);
        Assert.True(upcoming.EpochDay > quietDay);
        Assert.True(upcoming.EpochDay - quietDay < 360L);
        Assert.NotNull(ReligionCalendar.ActiveHoliday(religion, upcoming.EpochDay));
        Assert.Equal(upcoming.DayOfYear, ReligionCalendar.DayOfYear(upcoming.EpochDay));

        var noHolidays = new ReligionDef { Name = "Без праздников" };
        Assert.Null(ReligionCalendar.NextHoliday(noHolidays, 0L));
    }

    [Fact]
    public void Perform_Prayer_AppliesPietyAndUpdatesBeliever()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.Monotheism);
        RitualDef prayer = religion.FindRitual(RitualKind.Prayer)!;
        FaithProfile believer = ReligionTestKit.BelieverFor(religion, devotion: 500, doubt: 100);
        var context = new RitualContext
        {
            Believer = believer,
            EpochDay = 1L,
            Credits = 0,
            Goods = 0,
            Participants = 1,
            InTemple = false,
        };

        RitualOutcome outcome = RitualSystem.Perform(religion, RitualKind.Prayer, context);

        Assert.True(outcome.Success, $"{outcome.Code}: {outcome.Message}");
        Assert.Equal(ReligionErrorCode.None, outcome.Code);
        Assert.Equal(RitualKind.Prayer, outcome.Kind);
        Assert.Equal(1L, outcome.EpochDay);
        Assert.False(string.IsNullOrWhiteSpace(outcome.Message));
        Assert.NotEmpty(outcome.Applied);
        Assert.True(outcome.PietyDelta > 0);
        Assert.Equal(Math.Min(1000, 500 + outcome.PietyDelta), believer.Devotion);
        Assert.Equal(1, believer.RitualsAttended);
        Assert.Equal(1L, believer.LastRitualDay);
        Assert.Equal(0, outcome.CreditsSpent);
        Assert.Equal(0, outcome.GoodsSpent);
        Assert.False(outcome.IsHoliday);
        Assert.Equal(prayer.MinCredits, outcome.CreditsSpent);
    }

    [Fact]
    public void Perform_Fails_WhenPietyTooLow()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion();
        FaithProfile believer = ReligionTestKit.BelieverFor(religion, devotion: 0, doubt: 0);
        var context = new RitualContext { Believer = believer, EpochDay = 1L, Participants = 1 };
        RitualOutcome outcome = RitualSystem.Perform(religion, RitualKind.Prayer, context);
        Assert.False(outcome.Success);
        Assert.Equal(ReligionErrorCode.InsufficientPiety, outcome.Code);
        Assert.False(string.IsNullOrWhiteSpace(outcome.Message));
        Assert.Equal(0, believer.RitualsAttended);
        Assert.Equal(-1L, believer.LastRitualDay);
    }

    [Fact]
    public void Perform_Fails_WhenFundsOrGoodsInsufficient()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion();
        ReligionTestKit.EnsureRitual(religion, RitualKind.Pilgrimage);
        FaithProfile believer = ReligionTestKit.BelieverFor(religion, devotion: 900);
        RitualOutcome noFunds = RitualSystem.Perform(religion, RitualKind.Pilgrimage, new RitualContext
        {
            Believer = believer,
            EpochDay = 1L,
            Credits = 0,
            Participants = 1,
        });
        Assert.False(noFunds.Success);
        Assert.Equal(ReligionErrorCode.InsufficientFunds, noFunds.Code);

        ReligionTestKit.EnsureRitual(religion, RitualKind.Sacrifice);
        RitualOutcome noGoods = RitualSystem.Perform(religion, RitualKind.Sacrifice, new RitualContext
        {
            Believer = ReligionTestKit.BelieverFor(religion, devotion: 900),
            EpochDay = 1L,
            Credits = 1000,
            Goods = 0,
            Participants = 1,
            InTemple = true,
        });
        Assert.False(noGoods.Success);
        Assert.Equal(ReligionErrorCode.InsufficientGoods, noGoods.Code);
        Assert.Equal(0, believer.TithePaidCredits);
    }

    [Fact]
    public void Perform_Sacrifice_RequiresTempleAndConsumesGoods()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion();
        ReligionTestKit.EnsureRitual(religion, RitualKind.Sacrifice);
        RitualDef sacrifice = religion.FindRitual(RitualKind.Sacrifice)!;

        RitualOutcome noTemple = RitualSystem.Perform(religion, RitualKind.Sacrifice, new RitualContext
        {
            Believer = ReligionTestKit.BelieverFor(religion, devotion: 900),
            EpochDay = 2L,
            Credits = 1000,
            Goods = 5,
            Participants = 1,
            InTemple = false,
        });
        Assert.False(noTemple.Success);
        Assert.Equal(ReligionErrorCode.RitualNotAllowed, noTemple.Code);

        FormalContext(out RitualContext context, religion, 2L, 5);
        RitualOutcome outcome = RitualSystem.Perform(religion, RitualKind.Sacrifice, context);
        Assert.True(outcome.Success);
        Assert.Equal(sacrifice.MinGoods, outcome.GoodsSpent);
        Assert.Equal(sacrifice.MinCredits, outcome.CreditsSpent);
        Assert.True(outcome.PietyDelta > 0);
        Assert.True(outcome.SanctityDelta > 0);
    }

    private static void FormalContext(out RitualContext context, ReligionDef religion, long day, int goods)
    {
        context = new RitualContext
        {
            Believer = ReligionTestKit.BelieverFor(religion, devotion: 900),
            EpochDay = day,
            Credits = 1000,
            Goods = goods,
            Participants = 1,
            InTemple = true,
        };
    }

    [Fact]
    public void Perform_Festival_RequiresHolidayAndGetsHolidayBonus()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.ArchitectCult, religionSeed: 33UL);
        ReligionTestKit.EnsureRitual(religion, RitualKind.Festival);
        const long epochDay = 100L;
        int dayOfYear = ReligionCalendar.DayOfYear(epochDay);

        religion.Holidays.Clear();
        religion.Holidays.Add(new HolidayDef
        {
            Id = "holiday-festival",
            Name = "Праздник теста",
            Kind = HolidayKind.HighHolyDay,
            DayOfYear = dayOfYear,
            DurationDays = 1,
            Description = "тест",
        });
        religion.Normalize();

        ReligionDef noHoliday = religion.Clone();
        noHoliday.Holidays.Clear();
        noHoliday.Normalize();
        RitualOutcome wrongDay = RitualSystem.Perform(noHoliday, RitualKind.Festival, new RitualContext
        {
            Believer = ReligionTestKit.BelieverFor(noHoliday, devotion: 800),
            EpochDay = epochDay,
            Credits = 500,
            Participants = 5,
        });
        Assert.False(wrongDay.Success);
        Assert.Equal(ReligionErrorCode.WrongDay, wrongDay.Code);

        RitualOutcome outcome = RitualSystem.Perform(religion, RitualKind.Festival, new RitualContext
        {
            Believer = ReligionTestKit.BelieverFor(religion, devotion: 800),
            EpochDay = epochDay,
            Credits = 500,
            Participants = 5,
        });
        Assert.True(outcome.Success);
        Assert.True(outcome.IsHoliday);
        RitualEffect morale = outcome.Applied.First(effect => effect.Kind == RitualEffectKind.Morale);
        RitualEffect templateMorale = ReligionCatalog.GetRitualTemplate(RitualKind.Festival)
            .Effects.First(effect => effect.Kind == RitualEffectKind.Morale);
        Assert.True(morale.Amount > templateMorale.Amount);
        Assert.Equal(templateMorale.Amount + (templateMorale.Amount / 4), morale.Amount);

        RitualOutcome tooFew = RitualSystem.Perform(religion, RitualKind.Festival, new RitualContext
        {
            Believer = ReligionTestKit.BelieverFor(religion, devotion: 800),
            EpochDay = epochDay,
            Credits = 500,
            Participants = 2,
        });
        Assert.False(tooFew.Success);
        Assert.Equal(ReligionErrorCode.RitualNotAllowed, tooFew.Code);
    }

    [Fact]
    public void Perform_RespectsCooldown()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion();
        FaithProfile believer = ReligionTestKit.BelieverFor(religion, devotion: 800);
        var context = new RitualContext { Believer = believer, EpochDay = 10L, Participants = 1 };
        RitualOutcome first = RitualSystem.Perform(religion, RitualKind.Prayer, context);
        Assert.True(first.Success);

        RitualOutcome repeat = RitualSystem.Perform(religion, RitualKind.Prayer, new RitualContext
        {
            Believer = believer,
            EpochDay = 10L,
            Participants = 1,
        });
        Assert.False(repeat.Success);
        Assert.Equal(ReligionErrorCode.AlreadyPerformed, repeat.Code);

        RitualOutcome nextDay = RitualSystem.Perform(religion, RitualKind.Prayer, new RitualContext
        {
            Believer = believer,
            EpochDay = 11L,
            Participants = 1,
        });
        Assert.True(nextDay.Success);
        Assert.Equal(2, believer.RitualsAttended);
        Assert.Equal(11L, believer.LastRitualDay);
    }

    [Fact]
    public void Perform_Pilgrimage_IncrementsPilgrimagesAndReputation()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.PilgrimWay, religionSeed: 9UL);
        ReligionTestKit.EnsureRitual(religion, RitualKind.Pilgrimage);
        FaithProfile believer = ReligionTestKit.BelieverFor(religion, devotion: 900);
        RitualOutcome outcome = RitualSystem.Perform(religion, RitualKind.Pilgrimage, new RitualContext
        {
            Believer = believer,
            EpochDay = 5L,
            Credits = 1000,
            Participants = 1,
        });
        Assert.True(outcome.Success);
        Assert.Equal(1, believer.Pilgrimages);
        Assert.True(outcome.ReputationDelta > 0);
        Assert.True(outcome.PietyDelta > 0);
        Assert.Equal(religion.FindRitual(RitualKind.Pilgrimage)!.MinCredits, outcome.CreditsSpent);
    }

    [Fact]
    public void Perform_Tithe_TransfersOfferingToTreasury()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.ArchitectCult);
        ReligionTestKit.EnsureRitual(religion, RitualKind.Tithe);
        ReligionOrg org = ReligionTestKit.SampleOrg(religion);
        org.Economy.TreasuryCredits = 1000;
        FaithProfile believer = ReligionTestKit.BelieverFor(religion, devotion: 600);
        RitualOutcome outcome = RitualSystem.Perform(religion, RitualKind.Tithe, new RitualContext
        {
            Believer = believer,
            Organization = org,
            EpochDay = 3L,
            Credits = 500,
            OfferingCredits = 200,
            Participants = 1,
        });
        Assert.True(outcome.Success);
        Assert.Equal(200, outcome.CreditsSpent);
        Assert.Equal(200, outcome.TreasuryDelta);
        Assert.Equal(1200, org.Economy.TreasuryCredits);
        Assert.Equal(200, believer.TithePaidCredits);
        Assert.True(outcome.SanctityDelta > 0);
    }

    [Fact]
    public void Perform_Tithe_FailsWhenCreditsInsufficient()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.ArchitectCult);
        ReligionTestKit.EnsureRitual(religion, RitualKind.Tithe);
        FaithProfile believer = ReligionTestKit.BelieverFor(religion, devotion: 600);
        RitualOutcome outcome = RitualSystem.Perform(religion, RitualKind.Tithe, new RitualContext
        {
            Believer = believer,
            EpochDay = 3L,
            Credits = 5,
            OfferingCredits = 200,
            Participants = 1,
        });
        Assert.False(outcome.Success);
        Assert.Equal(ReligionErrorCode.InsufficientFunds, outcome.Code);
        Assert.Equal(0, believer.TithePaidCredits);
    }

    [Fact]
    public void Perform_Inquisition_RequiresMilitancySanctityAndAppliesEffects()
    {
        ReligionDef peaceful = ReligionTestKit.SampleReligion(ReligionArchetype.Syncretism, religionSeed: 5UL);
        Assert.True(peaceful.Militancy < RitualSystem.MinInquisitionMilitancy);
        ReligionTestKit.EnsureRitual(peaceful, RitualKind.Inquisition);
        ReligionOrg peacefulOrg = ReligionTestKit.SampleOrg(peaceful);
        peacefulOrg.Sanctity = 900;
        RitualOutcome denied = RitualSystem.Perform(peaceful, RitualKind.Inquisition, new RitualContext
        {
            Believer = ReligionTestKit.BelieverFor(peaceful, devotion: 1000),
            Organization = peacefulOrg,
            EpochDay = 50L,
            Credits = 1000,
            Participants = 3,
            InTemple = true,
        });
        Assert.False(denied.Success);
        Assert.Equal(ReligionErrorCode.RitualNotAllowed, denied.Code);

        ReligionDef militant = ReligionTestKit.SampleReligion(ReligionArchetype.Monotheism, religionSeed: 5UL);
        Assert.True(militant.Militancy >= RitualSystem.MinInquisitionMilitancy);
        ReligionTestKit.EnsureRitual(militant, RitualKind.Inquisition);
        ReligionOrg org = ReligionTestKit.SampleOrg(militant);
        org.Sanctity = 0;
        RitualOutcome tooUnholy = RitualSystem.Perform(militant, RitualKind.Inquisition, new RitualContext
        {
            Believer = ReligionTestKit.BelieverFor(militant, devotion: 1000),
            Organization = org,
            EpochDay = 50L,
            Credits = 1000,
            Participants = 3,
            InTemple = true,
        });
        Assert.False(tooUnholy.Success);
        Assert.Equal(ReligionErrorCode.InsufficientSanctity, tooUnholy.Code);

        org.Sanctity = 900;
        org.AttitudeToPlayer = 0;
        RitualOutcome outcome = RitualSystem.Perform(militant, RitualKind.Inquisition, new RitualContext
        {
            Believer = ReligionTestKit.BelieverFor(militant, devotion: 1000),
            Organization = org,
            EpochDay = 50L,
            Credits = 1000,
            Participants = 3,
            InTemple = true,
        });
        Assert.True(outcome.Success);
        Assert.True(outcome.SanctityDelta > 0);
        Assert.True(outcome.WantedDelta > 0);
        Assert.True(outcome.ReputationDelta < 0);
        Assert.True(org.AttitudeToPlayer < 0);
    }

    [Fact]
    public void Perform_UnknownRitual_ReturnsUnknownRitual()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion();
        religion.Rituals.Clear();
        religion.Normalize();
        RitualOutcome outcome = RitualSystem.Perform(religion, RitualKind.Wedding, new RitualContext
        {
            Believer = ReligionTestKit.BelieverFor(religion, devotion: 1000),
            EpochDay = 1L,
            Credits = 1000,
            Participants = 10,
            InTemple = true,
        });
        Assert.False(outcome.Success);
        Assert.Equal(ReligionErrorCode.UnknownRitual, outcome.Code);
        Assert.Equal(RitualKind.Wedding, outcome.Kind);
    }

    [Fact]
    public void Perform_ForeignFaithProfile_IsRejected()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion();
        FaithProfile stranger = ReligionTestKit.BelieverFor(religion, devotion: 900);
        stranger.ReligionId = religion.Id + 77UL;
        RitualOutcome outcome = RitualSystem.Perform(religion, RitualKind.Prayer, new RitualContext
        {
            Believer = stranger,
            EpochDay = 1L,
            Participants = 1,
        });
        Assert.False(outcome.Success);
        Assert.Equal(ReligionErrorCode.InvalidFaithProfile, outcome.Code);
        Assert.Equal(0, stranger.RitualsAttended);
    }

    [Fact]
    public void Perform_FastReducesHealth_FuneralComforts()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.ArchitectCult, religionSeed: 12UL);
        ReligionTestKit.EnsureRitual(religion, RitualKind.Fast);
        RitualOutcome fast = RitualSystem.Perform(religion, RitualKind.Fast, new RitualContext
        {
            Believer = ReligionTestKit.BelieverFor(religion, devotion: 900),
            EpochDay = 7L,
            Participants = 1,
        });
        Assert.True(fast.Success);
        Assert.True(fast.HealthDelta < 0);
        Assert.True(fast.DoubtDelta < 0);
        Assert.True(fast.PietyDelta > 0);

        ReligionTestKit.EnsureRitual(religion, RitualKind.Funeral);
        RitualOutcome funeral = RitualSystem.Perform(religion, RitualKind.Funeral, new RitualContext
        {
            Believer = ReligionTestKit.BelieverFor(religion, devotion: 900, doubt: 200),
            EpochDay = 8L,
            Credits = 100,
            Goods = 2,
            Participants = 2,
            InTemple = true,
        });
        Assert.True(funeral.Success);
        Assert.True(funeral.DoubtDelta < 0);
        Assert.True(funeral.HealthDelta > 0);
        Assert.Equal(religion.FindRitual(RitualKind.Funeral)!.MinGoods, funeral.GoodsSpent);
    }

    [Fact]
    public void CanPerform_NullArguments_Throw()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion();
        RitualDef prayer = religion.FindRitual(RitualKind.Prayer)!;
        var context = new RitualContext { Believer = ReligionTestKit.BelieverFor(religion) };
        Assert.Throws<ArgumentNullException>(() => RitualSystem.CanPerform(null!, prayer, context));
        Assert.Throws<ArgumentNullException>(() => RitualSystem.CanPerform(religion, null!, context));
        Assert.Throws<ArgumentNullException>(() => RitualSystem.CanPerform(religion, prayer, null!));
        Assert.Throws<ArgumentNullException>(() => RitualSystem.Perform(null!, RitualKind.Prayer, context));
        Assert.Throws<ArgumentNullException>(() => RitualSystem.Perform(religion, RitualKind.Prayer, null!));
        Assert.Throws<ArgumentNullException>(() => ReligionCalendar.ActiveHoliday(null!, 0L));
        Assert.Throws<ArgumentNullException>(() => ReligionCalendar.BuildYear(null!, 0));
        Assert.Throws<ArgumentNullException>(() => ReligionCalendar.NextHoliday(null!, 0L));
    }

    [Fact]
    public void RequiredCredits_UsesOfferingForTitheOnly()
    {
        RitualDef tithe = ReligionTestKit.MakeRitual(RitualKind.Tithe);
        RitualDef prayer = ReligionTestKit.MakeRitual(RitualKind.Prayer);
        var context = new RitualContext { Believer = new FaithProfile(), OfferingCredits = 300 };
        Assert.Equal(300, RitualSystem.RequiredCredits(tithe, context));
        Assert.Equal(tithe.MinCredits, RitualSystem.RequiredCredits(tithe, new RitualContext { Believer = new FaithProfile() }));
        Assert.Equal(prayer.MinCredits, RitualSystem.RequiredCredits(prayer, context));
        Assert.Throws<ArgumentNullException>(() => RitualSystem.RequiredCredits(null!, context));
    }
}
