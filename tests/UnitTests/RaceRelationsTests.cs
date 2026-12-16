using System;
using System.Linq;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Npc.Relations;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты отношений рас и авторитета: матрица, ступени, отношение игрока, эффекты и JSON.</summary>
public sealed class RaceRelationsTests
{
    [Fact]
    public void DefaultMatrix_IsDeterministicSymmetricAndBounded()
    {
        var first = new RaceRelationsSystem(77UL);
        var second = new RaceRelationsSystem(77UL);
        Assert.Equal(0, first.RaceCount);

        RaceRelationEntry ab = first.GetRelation(1, 2);
        Assert.Equal(1, ab.FirstIndex);
        Assert.Equal(2, ab.SecondIndex);
        Assert.InRange(ab.Score, -700, 700);
        Assert.InRange(ab.Fear, 0, 1000);
        Assert.Equal(RaceRelationRules.KindFromScore(ab.Score), ab.Kind);
        Assert.Equal(ab.Score >= NpcPoliticsModel.TradeScoreThreshold, ab.TradePact);
        Assert.Equal(2, first.RaceCount);

        // Симметрия и независимость от порядка аргументов.
        RaceRelationEntry ba = first.GetRelation(2, 1);
        Assert.Equal(ab.Score, ba.Score);
        Assert.Equal(ab.Fear, ba.Fear);
        Assert.Equal(ab.Kind, ba.Kind);
        Assert.Equal(ab.TradePact, ba.TradePact);
        Assert.Equal(1, ba.FirstIndex);
        Assert.Equal(2, ba.SecondIndex);

        // Второй экземпляр с тем же сидом даёт ту же матрицу.
        RaceRelationEntry other = second.GetRelation(1, 2);
        Assert.Equal(2, second.RaceCount);
        Assert.Equal(ab.Score, other.Score);
        Assert.Equal(ab.Fear, other.Fear);
        Assert.Equal(ab.TradePact, other.TradePact);

        // Отношение расы к самой себе — союз без страха.
        RaceRelationEntry self = first.GetRelation(3, 3);
        Assert.Equal(1000, self.Score);
        Assert.Equal(0, self.Fear);
        Assert.Equal(RaceRelationKind.Allied, self.Kind);
        Assert.True(self.TradePact);
        Assert.Equal(3, first.RaceCount); // раса 3 создана

        // Имя процедурной расы не пустое и детерминированное.
        Assert.NotNull(first.FindRace(1));
        Assert.Equal(first.FindRace(1)!.Name, second.EnsureRace(1).Name);
        Assert.Null(first.FindRace(15));

        // Все пары 0..5 в допустимых диапазонах.
        for (int a = 0; a < 6; a++)
        {
            for (int b = a + 1; b < 6; b++)
            {
                RaceRelationEntry entry = first.GetRelation(a, b);
                Assert.InRange(entry.Score, -700, 700);
                Assert.InRange(entry.Fear, 0, 1000);
                Assert.Equal(RaceRelationRules.KindFromScore(entry.Score), entry.Kind);
            }
        }

        Assert.Equal(6, first.RaceCount);
        Assert.Equal(15, first.Relations.Count);

        Assert.Throws<ArgumentOutOfRangeException>(() => first.GetRelation(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => first.GetRelation(0, RaceRelationRules.MaxRaces));
        Assert.Throws<ArgumentOutOfRangeException>(() => first.EnsureRace(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => first.EnsureRace(RaceRelationRules.MaxRaces));
    }

    [Fact]
    public void RelationKinds_BoundariesAndSetRelationClamps()
    {
        Assert.Equal(RaceRelationKind.Allied, RaceRelationRules.KindFromScore(600));
        Assert.Equal(RaceRelationKind.Trade, RaceRelationRules.KindFromScore(599));
        Assert.Equal(RaceRelationKind.Trade, RaceRelationRules.KindFromScore(200));
        Assert.Equal(RaceRelationKind.Neutral, RaceRelationRules.KindFromScore(199));
        Assert.Equal(RaceRelationKind.Neutral, RaceRelationRules.KindFromScore(-199));
        Assert.Equal(RaceRelationKind.Cold, RaceRelationRules.KindFromScore(-200));
        Assert.Equal(RaceRelationKind.Cold, RaceRelationRules.KindFromScore(-599));
        Assert.Equal(RaceRelationKind.Hostile, RaceRelationRules.KindFromScore(-600));
        Assert.Equal(RaceRelationKind.Hostile, RaceRelationRules.KindFromScore(-1000));
        foreach (RaceRelationKind kind in Enum.GetValues<RaceRelationKind>())
        {
            Assert.Equal(kind, RaceRelationRules.KindFromScore(RaceRelationRules.ScoreFromKind(kind)));
            Assert.False(string.IsNullOrWhiteSpace(RaceRelationRules.DescribeKind(kind)));
        }

        Assert.Equal(800, RaceRelationRules.ScoreFromKind(RaceRelationKind.Allied));
        Assert.Equal(-800, RaceRelationRules.ScoreFromKind(RaceRelationKind.Hostile));

        var system = new RaceRelationsSystem(88UL);
        system.EnsureRace(0, "Люди", FactionId.EmpireOfDawn);
        system.EnsureRace(1, "Аркани", FactionId.OrderOfKeepers);
        RaceSeat seat = system.EnsureRace(0, "Другое имя");
        Assert.Equal("Люди", seat.Name); // существующее имя не перезаписывается
        Assert.Equal(FactionId.EmpireOfDawn, seat.LawFaction);

        system.SetRelation(0, 1, 750, fear: 200);
        RaceRelationEntry entry = system.GetRelation(0, 1);
        Assert.Equal(750, entry.Score);
        Assert.Equal(200, entry.Fear);
        Assert.True(entry.TradePact);
        Assert.Equal(RaceRelationKind.Allied, entry.Kind);
        Assert.Equal(RaceRelationKind.Allied, system.GetStance(0, 1));

        system.SetRelation(1, 0, -800, fear: 900);
        entry = system.GetRelation(0, 1);
        Assert.Equal(-800, entry.Score);
        Assert.Equal(900, entry.Fear);
        Assert.False(entry.TradePact);
        Assert.Equal(RaceRelationKind.Hostile, entry.Kind);

        system.SetRelation(0, 1, 5000, fear: 5000, tradePact: true);
        entry = system.GetRelation(0, 1);
        Assert.Equal(1000, entry.Score);
        Assert.Equal(1000, entry.Fear);
        Assert.True(entry.TradePact);

        system.SetRelation(0, 1, -5000, fear: -100, tradePact: true);
        entry = system.GetRelation(0, 1);
        Assert.Equal(-1000, entry.Score);
        Assert.Equal(0, entry.Fear);
        Assert.False(entry.TradePact); // при отрицательном счёте пакт невозможен
        Assert.Equal(RaceRelationKind.Hostile, entry.Kind);

        Assert.Throws<ArgumentException>(() => system.SetRelation(0, 0, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => system.SetRelation(0, -1, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => system.SetRelation(RaceRelationRules.MaxRaces, 0, 100));
    }

    [Fact]
    public void PlayerStanding_EffectsPricesAccessToneAndWantedSensitivity()
    {
        var system = new RaceRelationsSystem(99UL);
        system.EnsureRace(0, "Люди", FactionId.EmpireOfDawn);

        // Доверие и уважение: «Авторитет», дешевле цены, доступ ко всему, тёплый тон.
        RaceStanding trusted = system.SetStanding(0, 500, 300, 0, 400);
        Assert.Equal(500, trusted.Respect);
        Assert.Equal(300, trusted.Authority);
        Assert.Equal(400, trusted.Trust);
        RaceStandingEffects good = system.GetEffects(0);
        Assert.Equal(1050, RaceRelationRules.StandingScore(trusted)); // 500 + 400 + 150 − 0
        Assert.Equal("Авторитет", good.Title);
        Assert.Equal(975, good.PricePermille); // 1150 − 125 − 50
        Assert.Equal(1030, good.MissionRewardPermille); // 900 + 100 + 30 − 0
        Assert.True(good.MissionAccess);
        Assert.True(good.DockingAccess);
        Assert.True(good.TradeAccess);
        Assert.Equal(900, good.WantedSensitivityPermille); // 1000 + 0 − 100
        Assert.Equal(NpcDialogueTone.Warm, good.DialogueTone);
        Assert.Equal(0, good.RaceIndex);

        // Изгой: страх, вражда, запрет доступа, дорогие цены.
        RaceStanding outcast = system.SetStanding(0, -700, 0, 700, -800);
        Assert.Equal(-1850, RaceRelationRules.StandingScore(outcast));
        RaceStandingEffects bad = system.GetEffects(0);
        Assert.Equal("Изгой", bad.Title);
        Assert.Equal(1425, bad.PricePermille); // 1150 + 175 + 100
        Assert.Equal(690, bad.MissionRewardPermille); // 900 − 140 + 0 − 70
        Assert.False(bad.MissionAccess);
        Assert.False(bad.DockingAccess);
        Assert.False(bad.TradeAccess);
        Assert.Equal(1280, bad.WantedSensitivityPermille); // 1000 + 140 + 140
        Assert.Equal(NpcDialogueTone.Fearful, bad.DialogueTone);

        // Середняк: «Уважаемый», доступ к миссиям, нейтральный тон.
        RaceStanding mid = system.SetStanding(0, 250, 0, 0, 120);
        RaceStandingEffects middle = system.GetEffects(0);
        Assert.Equal(370, RaceRelationRules.StandingScore(mid));
        Assert.Equal("Уважаемый", middle.Title);
        Assert.Equal(1073, middle.PricePermille); // 1150 − 62 − 15
        Assert.Equal(950, middle.MissionRewardPermille); // 900 + 50
        Assert.True(middle.MissionAccess);
        Assert.True(middle.DockingAccess);
        Assert.True(middle.TradeAccess);
        Assert.Equal(950, middle.WantedSensitivityPermille);
        Assert.Equal(NpcDialogueTone.Neutral, middle.DialogueTone);

        // Границы титулов и тона.
        Assert.Equal("Легенда", RaceRelationRules.TitleFor(system.SetStanding(0, 1000, 1000, 0, 1000)));
        Assert.Equal("Знакомый", RaceRelationRules.TitleFor(system.SetStanding(0, 0, 0, 0, 0)));
        Assert.Equal("Чужак", RaceRelationRules.TitleFor(system.SetStanding(0, -100, 0, 0, -100)));
        Assert.Equal(NpcDialogueTone.Aggressive, RaceRelationRules.DialogueTone(system.SetStanding(0, -600, 0, 0, 0)));
        Assert.Equal(NpcDialogueTone.Dry, RaceRelationRules.DialogueTone(system.SetStanding(0, 0, 0, 0, 0)));

        // Производные эффекты совпадают с чистыми правилами.
        RaceStanding current = system.GetStanding(0);
        RaceStandingEffects effects = system.GetEffects(0);
        RaceStandingEffects rules = RaceRelationRules.BuildEffects(current);
        Assert.Equal(rules.Title, effects.Title);
        Assert.Equal(rules.PricePermille, effects.PricePermille);
        Assert.Equal(rules.MissionRewardPermille, effects.MissionRewardPermille);
        Assert.Equal(rules.MissionAccess, effects.MissionAccess);
        Assert.Equal(rules.DockingAccess, effects.DockingAccess);
        Assert.Equal(rules.TradeAccess, effects.TradeAccess);
        Assert.Equal(rules.WantedSensitivityPermille, effects.WantedSensitivityPermille);
        Assert.Equal(rules.DialogueTone, effects.DialogueTone);

        // ApplyStanding накапливает дельты с клэмпами.
        system.SetStanding(0, 0, 0, 0, 0);
        RaceStanding applied = system.ApplyStanding(0, respect: 5000, authority: -5000, fear: -50, trust: 250);
        Assert.Equal(1000, applied.Respect);
        Assert.Equal(-1000, applied.Authority);
        Assert.Equal(0, applied.Fear);
        Assert.Equal(250, applied.Trust);
        Assert.Equal(869, RaceRelationRules.PricePermille(applied)); // 1150 − 250 − 31
        RaceStanding clamped = system.SetStanding(0, 9000, -9000, 9000, -9000);
        Assert.Equal(1000, clamped.Respect);
        Assert.Equal(-1000, clamped.Authority);
        Assert.Equal(1000, clamped.Fear);
        Assert.Equal(-1000, clamped.Trust);
        Assert.Equal(1000, RaceRelationRules.WantedSensitivityPermille(clamped)); // 1000 + 200 − 200
    }

    [Fact]
    public void Save_JsonRoundTripRestoresMatrixStandingsAndBehavior()
    {
        RaceRelationsSystem system = CreateRichSystem();
        string json = system.ToJson();
        Assert.Contains("\"schemaVersion\": 1", json, StringComparison.Ordinal);

        RaceRelationsSystem restored = RaceRelationsSystem.ReadJson(json);
        Assert.Equal(json, restored.ToJson());
        Assert.Equal(system.RaceCount, restored.RaceCount);
        Assert.Equal(system.Relations.Count, restored.Relations.Count);
        Assert.Equal("Люди", restored.FindRace(0)!.Name);
        Assert.Equal("Аркани", restored.FindRace(1)!.Name);
        Assert.Equal(FactionId.RustRaiders, restored.FindRace(2)!.LawFaction);

        RaceRelationEntry originalRelation = system.GetRelation(0, 1);
        RaceRelationEntry restoredRelation = restored.GetRelation(0, 1);
        Assert.Equal(originalRelation.Score, restoredRelation.Score);
        Assert.Equal(originalRelation.Fear, restoredRelation.Fear);
        Assert.Equal(originalRelation.TradePact, restoredRelation.TradePact);
        Assert.Equal(system.GetRelation(1, 2).Score, restored.GetRelation(1, 2).Score);

        RaceStandingEffects originalEffects = system.GetEffects(0);
        RaceStandingEffects restoredEffects = restored.GetEffects(0);
        Assert.Equal(originalEffects.Title, restoredEffects.Title);
        Assert.Equal(originalEffects.PricePermille, restoredEffects.PricePermille);
        Assert.Equal(originalEffects.WantedSensitivityPermille, restoredEffects.WantedSensitivityPermille);
        Assert.Equal(originalEffects.DialogueTone, restoredEffects.DialogueTone);

        // После восстановления изменения идут одинаково.
        system.ApplyStanding(1, 100, 50, 0, 80);
        restored.ApplyStanding(1, 100, 50, 0, 80);
        system.SetRelation(0, 2, -650, 400);
        restored.SetRelation(0, 2, -650, 400);
        Assert.Equal(system.ToJson(), restored.ToJson());

        // Снимок независим от системы.
        RaceRelationsSnapshot snapshot = system.CaptureSnapshot();
        int relationCount = snapshot.Relations.Count;
        int standingsCount = snapshot.Standings.Count;
        Assert.Equal(3, snapshot.Races.Count);
        Assert.Equal(standingsCount, snapshot.Standings.Count);
        Assert.Equal(3, snapshot.Effects.Count);
        system.ApplyStanding(0, -900, 0, 500, -900);
        Assert.Equal(standingsCount, snapshot.Standings.Count);
        Assert.Equal(relationCount, snapshot.Relations.Count);
        Assert.True(snapshot.Races[0].Name == "Люди");
        Assert.Throws<ArgumentNullException>(() => RaceRelationRules.BuildEffects(null!));
    }

    [Fact]
    public void Save_NormalizesDuplicatesInvalidReferencesAndClamps()
    {
        RaceRelationsSystem system = CreateRichSystem();
        RaceRelationsSaveState save = system.CaptureSave();
        int originalSeats = save.Seats.Count;
        int originalRelations = save.Relations.Count;

        save.Seats.Add(new RaceSeat { Index = 0, Name = "Дубликат" });
        save.Seats.Add(new RaceSeat { Index = 1, Name = "" });
        save.Seats.Add(new RaceSeat { Index = -5, Name = "Минус" });
        save.Seats[0].Name = new string('s', 120);
        save.Seats[0].Index = 0;

        save.Relations.Add(new RaceRelationEntry { FirstIndex = 7, SecondIndex = 9, Score = 100 });
        save.Relations.Add(new RaceRelationEntry { FirstIndex = 1, SecondIndex = 0, Score = 999 });
        save.Relations.Add(new RaceRelationEntry { FirstIndex = 2, SecondIndex = 2, Score = 999 });
        save.Relations[0].Score = 5000;
        save.Relations[0].Fear = -50;
        save.Relations[0].TradePact = false;

        save.Standings.Add(new RaceStanding { RaceIndex = 0, Respect = 9999 });
        save.Standings.Add(new RaceStanding { RaceIndex = 7, Respect = 10 });
        save.Standings[0].Trust = -9999;
        save.Standings[0].Fear = 99999;

        string json = RaceRelationsSaveState.ToJson(save);
        RaceRelationsSaveState normalized = RaceRelationsSaveState.FromJson(json);
        Assert.Equal(originalSeats, normalized.Seats.Count);
        Assert.Equal(48, normalized.Seats[0].Name.Length);
        Assert.Equal(originalRelations, normalized.Relations.Count);
        Assert.All(normalized.Seats, seat =>
        {
            Assert.InRange(seat.Index, 0, RaceRelationRules.MaxRaces - 1);
            Assert.True(seat.Name.Length <= 48);
            Assert.NotEmpty(seat.Name);
        });
        Assert.Equal(originalSeats, normalized.Seats.Select(s => s.Index).Distinct().Count());
        Assert.Equal(normalized.Seats.Count, normalized.Standings.Count);
        RaceRelationEntry first = normalized.Relations[0];
        Assert.Equal(1000, first.Score);
        Assert.Equal(0, first.Fear);
        Assert.False(first.TradePact);
        Assert.All(normalized.Relations, entry =>
        {
            Assert.True(entry.FirstIndex < entry.SecondIndex);
            Assert.InRange(entry.Score, -1000, 1000);
            Assert.InRange(entry.Fear, 0, 1000);
        });
        RaceStanding normalizedStanding = normalized.Standings.Single(s => s.RaceIndex == 0);
        Assert.Equal(-1000, normalizedStanding.Trust);
        Assert.Equal(1000, normalizedStanding.Fear);

        RaceRelationsSystem restored = RaceRelationsSystem.Restore(normalized);
        Assert.Equal(normalized.Seats.Count, restored.RaceCount);
        Assert.Equal(normalized.Relations.Count, restored.Relations.Count);

        // Отсутствующее отношение игрока создаётся нейтральным при нормализации.
        RaceRelationsSaveState missing = system.CaptureSave();
        missing.Standings.RemoveAt(0);
        RaceRelationsSaveState normalizedMissing = RaceRelationsSaveState.FromJson(RaceRelationsSaveState.ToJson(missing));
        Assert.Equal(normalizedMissing.Seats.Count, normalizedMissing.Standings.Count);
        RaceStanding filled = normalizedMissing.Standings.Single(s => s.RaceIndex == 0);
        Assert.Equal(0, filled.Respect);
        Assert.Equal(0, filled.Authority);
        Assert.Equal(0, filled.Fear);
        Assert.Equal(0, filled.Trust);
    }

    [Fact]
    public void Save_BrokenJsonWrongVersionAndCulture()
    {
        Assert.Throws<ArgumentNullException>(() => RaceRelationsSaveState.ToJson(null!));
        Assert.Throws<ArgumentNullException>(() => RaceRelationsSaveState.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => RaceRelationsSaveState.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => RaceRelationsSaveState.FromJson("  "));
        Assert.Throws<InvalidDataException>(() => RaceRelationsSaveState.FromJson("{bad"));
        Assert.Throws<InvalidDataException>(() => RaceRelationsSaveState.FromJson("null"));
        Assert.Throws<InvalidDataException>(() => RaceRelationsSaveState.FromJson("[]"));

        string valid = CreateRichSystem().ToJson();
        string wrongVersion = valid.Replace("\"schemaVersion\": 1", "\"schemaVersion\": 2", StringComparison.Ordinal);
        Assert.NotEqual(valid, wrongVersion);
        Assert.Throws<InvalidDataException>(() => RaceRelationsSystem.ReadJson(wrongVersion));

        Assert.False(RaceRelationsSaveState.TryFromJson(null, out RaceRelationsSaveState? _));
        Assert.False(RaceRelationsSaveState.TryFromJson("{bad", out RaceRelationsSaveState? _));
        Assert.False(RaceRelationsSystem.TryReadJson("{bad", out RaceRelationsSystem? _));
        Assert.False(RaceRelationsSystem.TryReadJson(wrongVersion, out RaceRelationsSystem? _));
        Assert.True(RaceRelationsSaveState.TryFromJson(valid, out RaceRelationsSaveState? parsed));
        Assert.NotNull(parsed);
        Assert.True(RaceRelationsSystem.TryReadJson(valid, out RaceRelationsSystem? system));
        Assert.NotNull(system);

        Assert.Throws<ArgumentNullException>(() => RaceRelationsSystem.Restore(null!));
        RaceRelationsSaveState state = CreateRichSystem().CaptureSave();
        state.SchemaVersion = 9;
        Assert.Throws<InvalidDataException>(() => RaceRelationsSystem.Restore(state));

        var cultureSystem = CreateRichSystem();
        Assert.Equal(cultureSystem.ToJson(), CreateRichSystem().ToJson());
    }

    private static RaceRelationsSystem CreateRichSystem()
    {
        var system = new RaceRelationsSystem(4040UL);
        system.EnsureRace(0, "Люди", FactionId.EmpireOfDawn);
        system.EnsureRace(1, "Аркани", FactionId.OrderOfKeepers);
        system.EnsureRace(2, "Ржавцы", FactionId.RustRaiders);
        system.SetRelation(0, 1, 700, 150);
        system.SetRelation(1, 2, -500, 350, false);
        system.SetStanding(0, 500, 300, 0, 400);
        system.SetStanding(2, -700, 0, 700, -800);
        return system;
    }
}
