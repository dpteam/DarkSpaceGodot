using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Law;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты UI-политики розыска (форматирование, полоса/звёзды, доступность кнопок, подтверждения,
/// отказ в стыковке) и локальной сессии Phase 1 (триггеры, затухание, сброс, сохранение).
/// </summary>
public sealed class WantedUiTests
{
    private static WantedIncidentResult Hit(WantedSystem system, WantedReason reason, int witnesses = 4, int cameras = 2, long second = 0)
        => system.ReportIncident(
            new WantedIncident
            {
                Reason = reason,
                Jurisdiction = system.Jurisdiction,
                Area = LawAreaKind.StationInterior,
                Witnesses = witnesses,
                Cameras = cameras,
                LocationLabel = "Буфет",
            },
            second);

    [Fact]
    public void Formatting_StarsLinesAndClock()
    {
        Assert.Equal("#####", WantedUiPolicy.Stars(5, 5));
        Assert.Equal("##---", WantedUiPolicy.Stars(2, 5));
        Assert.Equal("-----", WantedUiPolicy.Stars(0, 5));
        Assert.Equal("######", WantedUiPolicy.Stars(9, 6));
        Assert.Equal("ЧИСТ", WantedUiPolicy.HudLine(0, 5, "Чист"));
        Assert.Equal("РОЗЫСК 2/5 · В РОЗЫСКЕ", WantedUiPolicy.HudLine(2, 5, "В розыске"));
        Assert.Equal("Розыск: нет", WantedUiPolicy.HubLine(0, 5, "Чист"));
        Assert.Equal("Розыск 3/5 · Преследуемый", WantedUiPolicy.HubLine(3, 5, "Преследуемый"));
        Assert.Equal("01:05", WantedUiPolicy.Clock(65));
        Assert.Equal("00:00", WantedUiPolicy.Clock(-5));
        Assert.Equal("4425 кр.", WantedUiPolicy.Credits(4425));
        Assert.Equal("12.3", WantedUiPolicy.Heat(12345));
        Assert.Equal("остынет за ≈ 2 мин (без новых нарушений)", WantedUiPolicy.DecayLabel(240000, 120000));
        Assert.Equal("остынет за ≈ 1 ч (без новых нарушений)", WantedUiPolicy.DecayLabel(300 * 60000L, 300000));
        Assert.Equal(string.Empty, WantedUiPolicy.DecayLabel(0, 120000));
        Assert.Equal("затухание остановлено юрисдикцией", WantedUiPolicy.DecayLabel(1000, 0));
    }

    [Fact]
    public void BlinkOn_AlternatesWithConfiguredPeriod()
    {
        double period = WantedUiPolicy.ChaseBlinkPeriodSeconds;
        Assert.True(WantedUiPolicy.BlinkOn(0.0));
        Assert.True(WantedUiPolicy.BlinkOn(period * 0.99));
        Assert.False(WantedUiPolicy.BlinkOn(period * 1.01));
        Assert.True(WantedUiPolicy.BlinkOn(period * 2.01));
        Assert.True(WantedUiPolicy.BlinkOn(-3.0));
        Assert.True(WantedUiPolicy.BlinkOn(double.NaN));
    }

    [Fact]
    public void NeedsConfirmation_OnlyRiskyMethods()
    {
        Assert.True(WantedUiPolicy.NeedsConfirmation(WantedResetMethod.Hideout));
        Assert.True(WantedUiPolicy.NeedsConfirmation(WantedResetMethod.Bribe));
        Assert.True(WantedUiPolicy.NeedsConfirmation(WantedResetMethod.TransponderSwap));
        Assert.True(WantedUiPolicy.NeedsConfirmation(WantedResetMethod.FrontierExit));
        Assert.False(WantedUiPolicy.NeedsConfirmation(WantedResetMethod.Amnesty));
        Assert.False(WantedUiPolicy.NeedsConfirmation(WantedResetMethod.PrisonSentence));
        Assert.False(WantedUiPolicy.NeedsConfirmation(WantedResetMethod.Time));
    }

    [Fact]
    public void Build_CleanPlayer_ShowsNoWantedAndLockedButtons()
    {
        var system = new WantedSystem(42UL);
        system.SetJurisdiction(LawJurisdictionKind.Frontier);
        WantedUiModel model = WantedUiPolicy.Build(system, new WantedUiInput { Credits = 10000 });

        Assert.False(model.HasWanted);
        Assert.Equal(0, model.Level);
        Assert.Equal(5, model.MaxLevel);
        Assert.Equal("-----", model.Stars);
        Assert.Equal("ЧИСТ", model.HudLine);
        Assert.Equal("Розыск: нет", model.HubLine);
        Assert.True(model.DockAllowed);
        Assert.Equal(string.Empty, model.DockRefusalReason);
        Assert.Equal(0, model.EvidenceCount);
        Assert.Equal(0, model.ProgressPermille);
        Assert.Equal("штрафов нет", model.FineLabel);
        Assert.Equal("поиска нет", model.SearchLabel);
        Assert.Empty(model.DecayLabel);
        Assert.Equal(Enum.GetValues<WantedResetMethod>().Length - 1, model.Methods.Count);
        Assert.DoesNotContain(model.Methods, m => m.Method == WantedResetMethod.Time);
        foreach (WantedUiMethod method in model.Methods)
        {
            Assert.False(method.Available);
            Assert.False(string.IsNullOrWhiteSpace(method.StatusLabel));
        }

        Assert.Equal("гарантированно", MethodOf(model, WantedResetMethod.Amnesty).ChanceLabel);
    }

    [Fact]
    public void Build_WantedPlayer_ListsEvidenceMethodsAndRefusal()
    {
        var system = new WantedSystem(77UL);
        system.SetJurisdiction(LawJurisdictionKind.Frontier);
        Hit(system, WantedReason.NpcMurder);
        Assert.True(system.Level >= 3);

        WantedUiModel model = WantedUiPolicy.Build(system, new WantedUiInput { Credits = 10000 });
        Assert.True(model.HasWanted);
        Assert.Equal(system.Level, model.Level);
        Assert.True(model.Chase);
        Assert.False(model.DockAllowed);
        Assert.Contains("Розыск", model.DockRefusalReason);
        Assert.Contains("закрывает стыковку", model.DockRefusalReason);
        Assert.Equal("СТЫКОВКА ЗАПРЕЩЕНА: РОЗЫСК 3/5", WantedUiPolicy.ShortDockRefusal(system.GetResponsePlan(), system.Config.MaxLevel));
        Assert.Contains("Розыск 3/5", model.DockRefusalReason);
        Assert.NotEmpty(model.Evidence);
        Assert.Contains("Убийство", model.Evidence[0].Line);
        Assert.Contains("камера", model.Evidence[0].Line);
        Assert.Contains("Буфет", model.Evidence[0].Line);
        Assert.InRange(model.ProgressPermille, 0, 1000);
        Assert.Equal(system.HeatMilli, model.HeatMilli);
        Assert.True(model.FineDueCredits > 0);
        Assert.StartsWith("штраф ", model.FineLabel);
        Assert.StartsWith("поиск ", model.SearchLabel);
        Assert.True(model.DecayMilliPerMinute > 0);
        Assert.NotEmpty(model.DecayLabel);
        Assert.StartsWith("РОЗЫСК ", model.HudLine);

        WantedUiMethod bribe = MethodOf(model, WantedResetMethod.Bribe);
        var context = new WantedResetContext { Credits = 10000 };
        Assert.Equal(system.GetResetChance(WantedResetMethod.Bribe, context), bribe.ChancePermille);
        Assert.Equal(system.GetResetCost(WantedResetMethod.Bribe, context), bribe.CostCredits);
        Assert.True(bribe.ConfirmRequired);
        Assert.NotEmpty(bribe.RiskText);
        Assert.Contains("Взятка", bribe.Line);
        Assert.Contains("кр.", bribe.Line);
        Assert.True(bribe.Available);
    }

    [Fact]
    public void Build_BribeAvailability_DependsOnCreditsAndJurisdiction()
    {
        var system = new WantedSystem(78UL);
        system.SetJurisdiction(LawJurisdictionKind.Frontier);
        Hit(system, WantedReason.UnauthorizedFire, witnesses: 2, cameras: 2);

        WantedUiModel poor = WantedUiPolicy.Build(system, new WantedUiInput { Credits = 10 });
        WantedUiMethod poorBribe = MethodOf(poor, WantedResetMethod.Bribe);
        Assert.False(poorBribe.Available);
        Assert.Equal("Не хватает кредитов.", poorBribe.StatusLabel);

        WantedUiModel rich = WantedUiPolicy.Build(system, new WantedUiInput { Credits = 100000 });
        Assert.True(MethodOf(rich, WantedResetMethod.Bribe).Available);

        // В столичном мире взятки не берут: кнопка недоступна даже с деньгами.
        system.SetJurisdiction(LawJurisdictionKind.CoreWorld);
        WantedUiModel strict = WantedUiPolicy.Build(system, new WantedUiInput { Credits = 100000 });
        WantedUiMethod strictBribe = MethodOf(strict, WantedResetMethod.Bribe);
        Assert.False(strictBribe.Available);
        Assert.Equal("Здесь взятки не берут.", strictBribe.StatusLabel);

        // Hideout без укрытия недоступен; в укрытии — доступен.
        WantedUiMethod noHideout = MethodOf(rich, WantedResetMethod.Hideout);
        Assert.False(noHideout.Available);
        WantedUiModel hidden = WantedUiPolicy.Build(system, new WantedUiInput { Credits = 100000, InHideout = true });
        Assert.False(MethodOf(hidden, WantedResetMethod.Hideout).Available); // тишины ещё нет
    }

    [Fact]
    public void DescribeReset_IsPureAndReportsCooldownAfterBribe()
    {
        var system = new WantedSystem(79UL);
        system.SetJurisdiction(LawJurisdictionKind.Frontier);
        Hit(system, WantedReason.UnauthorizedFire, witnesses: 2, cameras: 2);
        var context = new WantedResetContext { Credits = 50000, InHideout = true };

        long heatBefore = system.HeatMilli;
        int levelBefore = system.Level;
        int attemptsBefore = system.CaptureSave().ResetAttempts;
        WantedResetOption option = system.DescribeReset(WantedResetMethod.Bribe, context);
        Assert.Equal(heatBefore, system.HeatMilli);
        Assert.Equal(levelBefore, system.Level);
        Assert.Equal(attemptsBefore, system.CaptureSave().ResetAttempts);
        Assert.Equal(0, system.GetResetCooldownSeconds(WantedResetMethod.Bribe));
        Assert.True(option.Available);
        Assert.Null(option.Rejection);
        Assert.Equal(string.Empty, option.Reason);
        Assert.True(option.Risky);
        Assert.NotEmpty(option.RiskText);

        // На чистом игроке тот же способ недоступен с понятной причиной.
        var clean = new WantedSystem(79UL);
        WantedResetOption nothing = clean.DescribeReset(WantedResetMethod.Bribe, context);
        Assert.False(nothing.Available);
        Assert.Equal(WantedResetStatus.NotEligible, nothing.Rejection);
        Assert.Equal("Сбрасывать нечего.", nothing.Reason);

        // Форсируем провал взятки: кулдаун должен отразиться в опции.
        var failing = new WantedSystem(80UL, new WantedConfig { BribeChanceBasePermille = 0, BribeChanceLevelPenalty = 0 });
        failing.SetJurisdiction(LawJurisdictionKind.Frontier);
        Hit(failing, WantedReason.UnauthorizedFire, witnesses: 2, cameras: 2);
        WantedResetResult failed = failing.TryReset(WantedResetMethod.Bribe, context);
        Assert.Equal(WantedResetStatus.Failed, failed.Status);
        WantedResetOption cooling = failing.DescribeReset(WantedResetMethod.Bribe, context);
        Assert.False(cooling.Available);
        Assert.Equal(WantedResetStatus.Cooldown, cooling.Rejection);
        Assert.True(cooling.CooldownRemainingSeconds > 0);
        Assert.Equal(failing.GetResetCooldownSeconds(WantedResetMethod.Bribe), cooling.CooldownRemainingSeconds);
        Assert.Equal("Способ ещё на кулдауне.", cooling.Reason);
        Assert.True(failing.DecayMilliPerMinute > 0);
    }

    [Fact]
    public void Formatting_IsCultureIndependent()
    {
        CultureInfo previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            Assert.Equal("4425 кр.", WantedUiPolicy.Credits(4425));
            Assert.Equal("12.3", WantedUiPolicy.Heat(12345));
            Assert.Equal("01:05", WantedUiPolicy.Clock(65));
            Assert.Equal("РОЗЫСК 2/5 · В РОЗЫСКЕ", WantedUiPolicy.HudLine(2, 5, "В розыске"));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Session_Jurisdiction_IsDeterministicPerSeedAndSystem()
    {
        var seen = new HashSet<LawJurisdictionKind>();
        for (int system = 0; system < 64; system++)
        {
            LawJurisdictionKind first = WantedSessionRules.JurisdictionFor(1234UL, 0, system);
            LawJurisdictionKind second = WantedSessionRules.JurisdictionFor(1234UL, 0, system);
            Assert.Equal(first, second);
            seen.Add(first);
        }

        Assert.True(seen.Count >= 3);
        Assert.Equal(
            WantedSessionRules.JurisdictionFor(777UL, 1, 5),
            WantedSessionRules.JurisdictionFor(777UL, 1, 5));
    }

    [Fact]
    public void Session_PlayerActionsRaiseWantedAndNotices()
    {
        WantedSession session = WantedSession.Create(9001UL, 0, 3);
        session.Law.SetJurisdiction(LawJurisdictionKind.Frontier);
        session.SetContext(atStation: true, "Станция «Утренняя Звезда»");
        Assert.False(session.HasWanted);
        Assert.Empty(session.DrainNotices());

        WantedIncidentResult fire = session.ReportPlayerAction(WantedPlayerAction.StationWeaponFire);
        Assert.Equal(WantedIncidentStatus.Recorded, fire.Status);
        Assert.True(fire.NewLevel > fire.PreviousLevel);
        Assert.True(session.HasWanted);
        IReadOnlyList<WantedSessionNotice> notices = session.DrainNotices();
        Assert.NotEmpty(notices);
        Assert.Contains(notices, n => n.Kind == WantedNoticeKind.Danger && n.Text.Contains("РОЗЫСК УСИЛЕН"));
        Assert.Contains(notices, n => n.Kind == WantedNoticeKind.Warning && n.Text.Contains("Штраф"));
        Assert.Contains(notices, n => n.Kind == WantedNoticeKind.Danger && n.Text.Contains("ОХРАНА"));
        Assert.Empty(session.DrainNotices());

        // Повторные выстрелы поднимают уровень до запрета стыковки (3+).
        for (int i = 0; i < 6 && session.Law.GetResponsePlan().DockAccess; i++)
        {
            session.ReportPlayerAction(WantedPlayerAction.StationWeaponFire);
        }

        Assert.True(session.Level >= 3);
        Assert.False(session.CheckDocking(out WantedDockDecision decision));
        Assert.False(decision.Allowed);
        Assert.Contains("стыковку", decision.Reason);
        Assert.Contains(session.DrainNotices(), n => n.Kind == WantedNoticeKind.Danger && n.Text.Contains("СТЫКОВКА ЗАПРЕЩЕНА"));
    }

    [Fact]
    public void Session_PiracyLeavesEvidenceInSpace_AndDecayRestoresClean()
    {
        WantedSession session = WantedSession.Create(9002UL, 0, 4);
        session.Law.SetJurisdiction(LawJurisdictionKind.Frontier);
        session.SetContext(atStation: false, "Сектор 7");

        WantedIncidentResult piracy = session.ReportPlayerAction(WantedPlayerAction.PiracyAttack);
        Assert.Equal(WantedIncidentStatus.Recorded, piracy.Status);
        Assert.Equal(WantedReason.Piracy, piracy.Evidence!.Reason);
        Assert.Equal(LawAreaKind.SystemSpace, piracy.Evidence.Area);
        Assert.True(session.Level >= 2);
        for (int i = 0; i < 4 && session.Law.GetResponsePlan().DockAccess; i++)
        {
            session.ReportPlayerAction(WantedPlayerAction.PiracyAttack);
        }

        Assert.False(session.CheckDocking(out _));

        // Затухание: через достаточно долгое время без нарушений розыск снимается.
        session.DrainNotices();
        session.AdvanceSeconds(20000);
        Assert.Equal(0, session.Level);
        Assert.False(session.HasWanted);
        Assert.Contains(session.DrainNotices(), n => n.Kind == WantedNoticeKind.Good && n.Text.Contains("РОЗЫСК СНЯТ"));
        Assert.True(session.CheckDocking(out WantedDockDecision decision));
        Assert.True(decision.Allowed);
    }

    [Fact]
    public void Session_Scan_IsConsumedOnlyWhenDue()
    {
        WantedSession session = WantedSession.Create(9003UL, 0, 5);
        session.Law.SetJurisdiction(LawJurisdictionKind.Frontier);
        session.SetContext(atStation: false, "Сектор 1");
        Assert.False(session.TryConsumeScan(out string idle));
        Assert.Equal(string.Empty, idle);

        session.ReportPlayerAction(WantedPlayerAction.PiracyAttack);
        session.DrainNotices();
        bool scanned = false;
        for (int i = 0; i < 120 && !scanned; i++)
        {
            session.AdvanceSeconds(1);
            scanned = session.TryConsumeScan(out string scanMessage);
            if (scanned)
            {
                Assert.Contains("ПАТРУЛЬ СКАНИРУЕТ", scanMessage);
            }
        }

        Assert.True(scanned);
        Assert.Contains(session.DrainNotices(), n => n.Kind == WantedNoticeKind.Warning && n.Text.Contains("ПАТРУЛЬ"));
    }

    [Fact]
    public void Session_ResetSpendsCreditsAndClearsWanted()
    {
        var config = new WantedConfig
        {
            BribeChanceBasePermille = 1000,
            BribeChanceLevelPenalty = 0,
            HideoutChanceBasePermille = 1000,
            HideoutChanceLevelPenalty = 0,
        };
        WantedSession session = WantedSession.Create(9004UL, 0, 6, config: config);
        session.Law.SetJurisdiction(LawJurisdictionKind.Frontier);
        session.SetContext(atStation: true, "Станция");
        session.Credits = 100000;
        session.ReportPlayerAction(WantedPlayerAction.StationWeaponFire);
        session.DrainNotices();
        Assert.True(session.HasWanted);
        long creditsBefore = session.Credits;

        WantedResetResult reset = session.TryReset(WantedResetMethod.Bribe);
        Assert.Equal(WantedResetStatus.Applied, reset.Status);
        Assert.Equal(0, session.Level);
        Assert.True(session.Credits < creditsBefore);
        Assert.Equal(creditsBefore - reset.CostCredits, session.Credits);
        Assert.Contains(session.DrainNotices(), n => n.Kind == WantedNoticeKind.Good && n.Text.Contains("СБРОС РОЗЫСКА"));

        // Повторный сброс без розыска — честный отказ с причиной.
        WantedResetResult again = session.TryReset(WantedResetMethod.Bribe);
        Assert.Equal(WantedResetStatus.NotEligible, again.Status);
        Assert.NotEmpty(again.Message);
    }

    [Fact]
    public void Session_JsonRoundTrip_AndSaveGameAdditiveBlock()
    {
        WantedSession session = WantedSession.Create(9005UL, 2, 11);
        session.Law.SetJurisdiction(LawJurisdictionKind.Corporate);
        session.SetContext(atStation: true, "Док");
        session.ReportPlayerAction(WantedPlayerAction.PiracyAttack);
        session.AdvanceSeconds(15);
        string json = session.CaptureJson();

        SaveGame save = SaveGame.CreateNew("Пилот", 9005UL);
        Assert.Null(save.Wanted);
        save.Wanted = json;
        string serialized = SaveSerializer.ToJson(save);
        SaveGame? restoredSave = SaveSerializer.FromJson(serialized);
        Assert.NotNull(restoredSave);
        Assert.Equal(json, restoredSave!.Wanted);
        Assert.Equal(SaveGame.CurrentVersion, restoredSave.Version);

        Assert.True(WantedSession.TryRestore(restoredSave.Wanted, 0, 11, out WantedSession? restored));
        Assert.NotNull(restored);
        Assert.Equal(session.Level, restored!.Level);
        Assert.Equal(session.Law.HeatMilli, restored.Law.HeatMilli);
        Assert.Equal(session.Jurisdiction, restored.Jurisdiction);
        Assert.Equal(session.Law.FineDueCredits, restored.Law.FineDueCredits);

        // Старое сохранение без блока розыска читается и даёт «розыска нет».
        string legacy = SaveSerializer.ToJson(SaveGame.CreateNew("Пилот", 9005UL));
        Assert.DoesNotContain("Wanted", legacy);
        SaveGame? legacySave = SaveSerializer.FromJson(legacy);
        Assert.NotNull(legacySave);
        Assert.Null(legacySave!.Wanted);
        Assert.False(WantedSession.TryRestore(legacySave.Wanted, 0, 11, out WantedSession? none));
        Assert.Null(none);

        // Битый JSON розыска не роняет восстановление.
        Assert.False(WantedSession.TryRestore("{ не json", 0, 11, out WantedSession? broken));
        Assert.Null(broken);
    }

    [Fact]
    public void Session_CorruptWantedJson_KeepsOldSaveReadable()
    {
        SaveGame save = SaveGame.CreateNew("Пилот", 1UL);
        save.Wanted = "не json";
        SaveGame? restored = SaveSerializer.FromJson(SaveSerializer.ToJson(save));
        Assert.NotNull(restored);
        Assert.Equal("не json", restored!.Wanted);
        Assert.False(WantedSession.TryRestore(restored.Wanted, 0, 0, out WantedSession? session));
        Assert.Null(session);
    }

    private static WantedUiMethod MethodOf(WantedUiModel model, WantedResetMethod method)
    {
        foreach (WantedUiMethod candidate in model.Methods)
        {
            if (candidate.Method == method)
            {
                return candidate;
            }
        }

        throw new InvalidOperationException($"Способ {method} отсутствует в модели.");
    }
}