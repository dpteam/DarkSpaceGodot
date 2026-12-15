using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using DarkSpace.Core.ALife;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Economy;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты Phase 1 A-Life «Живая станция»: детерминизм, контент, лимиты, журнал визитов, чистый код ядра.</summary>
public sealed class LivingStationTests
{
    private const ulong Seed = 0x51A7UL;
    private const string Station = "ТИХАЯ ПРИСТАНЬ";

    private static LivingStationRequest Request(
        ulong worldSeed = Seed,
        int systemIndex = 3,
        string stationName = Station,
        PlanetType hostPlanetType = PlanetType.Desert,
        int runIndex = 0,
        long timeSeconds = 0,
        int visitNumber = 1,
        EconomyType economy = EconomyType.Agricultural,
        FactionType faction = FactionType.FreeClans,
        LivingStationVisitRecord? previous = null)
        => new(
            worldSeed,
            systemIndex,
            stationName,
            hostPlanetType,
            runIndex,
            timeSeconds,
            visitNumber,
            economy,
            faction,
            previous);

    private static string Fingerprint(LivingStationSnapshot s)
    {
        var sb = new StringBuilder();
        sb.Append(s.WorldSeed).Append('|').Append(s.SystemIndex).Append('|').Append(s.StationName).Append('|');
        sb.Append(s.RunIndex).Append('|').Append(s.TimeSeconds).Append('|').Append(s.VisitNumber).Append('|');
        sb.Append((int)s.Economy).Append('|').Append((int)s.Faction).Append('|');
        sb.Append((int)s.Mood).Append('|').Append(s.MoodLabel).Append('|').Append(s.MoodPermille).Append('|');
        sb.Append((int)s.Traffic).Append('|').Append(s.TrafficLabel).Append('|');
        foreach (LivingStationNews n in s.News)
        {
            sb.Append("N:").Append(n.Code).Append(':').Append(n.Category).Append(':').Append(n.Text)
                .Append(':').Append(n.ImportancePermille).Append(':').Append(n.CreatedSecond).Append(';');
        }

        foreach (StationPriceRumor r in s.PriceRumors)
        {
            sb.Append("P:").Append(r.CommodityId).Append(':').Append(r.CommodityName).Append(':')
                .Append(r.Direction).Append(':').Append(r.ConfidencePermille).Append(':').Append(r.Text).Append(';');
        }

        foreach (BartenderRumor b in s.BartenderRumors)
        {
            sb.Append("B:").Append(b.Code).Append(':').Append(b.Text).Append(';');
        }

        foreach (StationVisitChange c in s.WhileAway)
        {
            sb.Append("W:").Append(c.Code).Append(':').Append(c.Text).Append(';');
        }

        sb.Append("E:").Append(s.WhileAwayElapsedSeconds);
        return sb.ToString();
    }

    [Fact]
    public void Generate_SameInputs_IsDeterministic()
    {
        var previous = new LivingStationVisitRecord(
            120,
            0,
            2,
            StationMood.Calm,
            StationTraffic.Steady,
            new[] { "bar", "meteo" });
        LivingStationRequest request = Request(timeSeconds: 900, visitNumber: 3, runIndex: 1, previous: previous);

        LivingStationSnapshot first = LivingStationGenerator.Generate(request);
        LivingStationSnapshot second = LivingStationGenerator.Generate(request);

        Assert.Equal(Fingerprint(first), Fingerprint(second));
        Assert.Equal(first.News.Count, second.News.Count);
        Assert.Equal(first.PriceRumors.Count, second.PriceRumors.Count);
        Assert.Equal(first.BartenderRumors.Count, second.BartenderRumors.Count);
        Assert.Equal(first.WhileAway.Count, second.WhileAway.Count);
        for (int i = 0; i < first.News.Count; i++)
        {
            Assert.Equal(first.News[i], second.News[i]);
        }

        for (int i = 0; i < first.PriceRumors.Count; i++)
        {
            Assert.Equal(first.PriceRumors[i], second.PriceRumors[i]);
        }

        for (int i = 0; i < first.BartenderRumors.Count; i++)
        {
            Assert.Equal(first.BartenderRumors[i], second.BartenderRumors[i]);
        }
    }

    [Fact]
    public void Generate_DifferentSeeds_ProduceDifferentNewsAndRumors()
    {
        var signatures = new HashSet<string>(StringComparer.Ordinal);
        var newsTexts = new HashSet<string>(StringComparer.Ordinal);
        for (ulong seed = 1; seed <= 8; seed++)
        {
            LivingStationSnapshot snapshot = LivingStationGenerator.Generate(Request(worldSeed: seed, timeSeconds: 600, visitNumber: 2));
            signatures.Add(Fingerprint(snapshot));
            foreach (LivingStationNews news in snapshot.News)
            {
                newsTexts.Add(news.Text);
            }
        }

        Assert.True(signatures.Count > 1, "Разные сиды должны давать разные снимки станции.");
        Assert.True(newsTexts.Count >= 4, "Разные сиды должны давать разные новости/слухи.");
        string a = Fingerprint(LivingStationGenerator.Generate(Request(worldSeed: 0x51A7UL, timeSeconds: 600)));
        string b = Fingerprint(LivingStationGenerator.Generate(Request(worldSeed: 0x1234UL, timeSeconds: 600)));
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Generate_DifferentTime_ProducesDifferentNewsAndRumors()
    {
        string t0 = Fingerprint(LivingStationGenerator.Generate(Request(timeSeconds: 0, visitNumber: 1)));
        string t1 = Fingerprint(LivingStationGenerator.Generate(Request(timeSeconds: 900, visitNumber: 1)));
        string t2 = Fingerprint(LivingStationGenerator.Generate(Request(timeSeconds: 1800, visitNumber: 1)));
        Assert.NotEqual(t0, t1);
        Assert.NotEqual(t1, t2);
        Assert.NotEqual(t0, t2);

        LivingStationSnapshot first = LivingStationGenerator.Generate(Request(timeSeconds: 0));
        LivingStationSnapshot later = LivingStationGenerator.Generate(Request(timeSeconds: LivingStationGenerator.NewsCycleSeconds * 3));
        Assert.NotEqual(first.News[0].CreatedSecond, later.News[0].CreatedSecond);
    }

    [Fact]
    public void Generate_DifferentStationNameAndVisitNumber_ChangesSnapshot()
    {
        string a = Fingerprint(LivingStationGenerator.Generate(Request(stationName: "ТИХАЯ ПРИСТАНЬ", visitNumber: 1)));
        string b = Fingerprint(LivingStationGenerator.Generate(Request(stationName: "УСТАЛЫЙ ШТУРМАН", visitNumber: 1)));
        string c = Fingerprint(LivingStationGenerator.Generate(Request(stationName: "ТИХАЯ ПРИСТАНЬ", visitNumber: 2)));
        Assert.NotEqual(a, b);
        Assert.NotEqual(a, c);
    }

    [Fact]
    public void Generate_CollectionsAndTexts_AreBoundedAndValid()
    {
        for (ulong seed = 1; seed <= 64; seed++)
        {
            for (int i = 0; i < 3; i++)
            {
                LivingStationSnapshot s = LivingStationGenerator.Generate(Request(
                    worldSeed: seed,
                    systemIndex: (int)(seed % 17),
                    stationName: i == 0 ? Station : $"СТАНЦИЯ-{seed}-{i}",
                    runIndex: i,
                    timeSeconds: (long)seed * 137 + (i * 317),
                    visitNumber: 1 + i,
                    economy: (EconomyType)((int)(seed + (ulong)i) % 6),
                    faction: (FactionType)((int)(seed + (ulong)i) % 4)));
                Assert.False(string.IsNullOrWhiteSpace(s.MoodLabel));
                Assert.False(string.IsNullOrWhiteSpace(s.TrafficLabel));
                Assert.InRange(s.MoodPermille, 0, 999);
                Assert.InRange(s.News.Count, 2, 4);
                Assert.InRange(s.PriceRumors.Count, 2, 3);
                Assert.InRange(s.BartenderRumors.Count, 2, 3);

                var newsCodes = new HashSet<string>(StringComparer.Ordinal);
                foreach (LivingStationNews news in s.News)
                {
                    Assert.False(string.IsNullOrWhiteSpace(news.Code));
                    Assert.False(string.IsNullOrWhiteSpace(news.Text));
                    Assert.True(news.Text.Length <= LivingStationGenerator.MaxNewsTextLength, $"Слишком длинная новость: {news.Text}");
                    Assert.InRange(news.ImportancePermille, 0, 999);
                    Assert.True(newsCodes.Add(news.Code), $"Повтор кода новости: {news.Code}");
                }

                var commodityIds = new HashSet<int>();
                foreach (StationPriceRumor rumor in s.PriceRumors)
                {
                    Assert.InRange(rumor.CommodityId, 0, CommodityCatalog.Count - 1);
                    Assert.Equal(CommodityCatalog.GetById(rumor.CommodityId).Name, rumor.CommodityName);
                    Assert.False(string.IsNullOrWhiteSpace(rumor.Text));
                    Assert.InRange(rumor.ConfidencePermille, 300, 699);
                    Assert.True(commodityIds.Add(rumor.CommodityId), "Товары в ценовых слухах должны быть уникальны.");
                }

                var themeCodes = new HashSet<string>(StringComparer.Ordinal);
                foreach (BartenderRumor rumor in s.BartenderRumors)
                {
                    Assert.False(string.IsNullOrWhiteSpace(rumor.Text));
                    Assert.True(rumor.Text.Length <= LivingStationGenerator.MaxBartenderLineLength, $"Длинная реплика: {rumor.Text}");
                    Assert.True(themeCodes.Add(rumor.Code), "Темы слухов бармена должны быть уникальны.");
                }
            }
        }
    }

    [Fact]
    public void Generate_BartenderRumors_ReferenceALifeThemes()
    {
        var allCodes = new HashSet<string>(StringComparer.Ordinal);
        var allTexts = new StringBuilder();
        for (ulong seed = 1; seed <= 64; seed++)
        {
            LivingStationSnapshot s = LivingStationGenerator.Generate(Request(worldSeed: seed, timeSeconds: (long)seed * 300));
            foreach (BartenderRumor rumor in s.BartenderRumors)
            {
                allCodes.Add(rumor.Code);
                allTexts.Append(rumor.Text).Append('\n');
            }
        }

        Assert.Contains("traffic", allCodes);
        Assert.Contains("shortage", allCodes);
        Assert.Contains("faction", allCodes);
        Assert.Contains("architect", allCodes);
        Assert.Contains("prihod", allCodes);
        Assert.Contains("Приход", allTexts.ToString());
        Assert.Contains("Архитектор", allTexts.ToString());
    }

    [Fact]
    public void Generate_FirstVisit_WhileAwayEmpty_RepeatVisitNonEmpty()
    {
        LivingStationSnapshot first = LivingStationGenerator.Generate(Request(timeSeconds: 0, visitNumber: 1, runIndex: 0));
        Assert.Empty(first.WhileAway);
        Assert.False(first.HasWhileAway);
        Assert.Equal(0, first.WhileAwayElapsedSeconds);

        LivingStationVisitRecord previous = first.ToVisitRecord();
        Assert.Equal(1, previous.VisitNumber);

        LivingStationSnapshot second = LivingStationGenerator.Generate(Request(
            timeSeconds: 900,
            visitNumber: 2,
            runIndex: 1,
            previous: previous));
        Assert.NotEmpty(second.WhileAway);
        Assert.True(second.HasWhileAway);
        Assert.InRange(second.WhileAway.Count, 1, 3);
        Assert.Equal(900, second.WhileAwayElapsedSeconds);
        Assert.Contains(second.WhileAway, item => item.Code == "shift");
        Assert.All(second.WhileAway, item =>
        {
            Assert.False(string.IsNullOrWhiteSpace(item.Code));
            Assert.False(string.IsNullOrWhiteSpace(item.Text));
        });
    }

    [Fact]
    public void Generate_RepeatVisitWithoutChanges_ShowsFallbackLine()
    {
        LivingStationVisitRecord previous = new(300, 0, 1, StationMood.Calm, StationTraffic.Steady, Array.Empty<string>());
        LivingStationSnapshot current = LivingStationGenerator.Generate(Request(timeSeconds: 300, visitNumber: 1, runIndex: 0, previous: previous));
        Assert.NotEmpty(current.WhileAway);
        Assert.Contains(current.WhileAway, item => item.Code == "same" || item.Code == "news");
    }

    [Fact]
    public void VisitLedger_TracksPreviousPerStation_AndEndToEndWhileAway()
    {
        var ledger = new LivingStationVisitLedger();
        Assert.Equal(0, ledger.Count);
        Assert.Null(ledger.GetPrevious(Seed, 0, 3, Station));

        LivingStationSnapshot first = LivingStationGenerator.Generate(Request(timeSeconds: 0, visitNumber: 1));
        ledger.Record(Seed, 0, 3, Station, first.ToVisitRecord());
        Assert.Equal(1, ledger.Count);
        LivingStationVisitRecord? stored = ledger.GetPrevious(Seed, 0, 3, Station.ToLowerInvariant());
        Assert.NotNull(stored);
        Assert.Equal(first.ToVisitRecord().TimeSeconds, stored!.TimeSeconds);
        Assert.Equal(first.ToVisitRecord().RunIndex, stored.RunIndex);
        Assert.Equal(first.ToVisitRecord().VisitNumber, stored.VisitNumber);
        Assert.Equal(first.ToVisitRecord().Mood, stored.Mood);
        Assert.Equal(first.ToVisitRecord().Traffic, stored.Traffic);
        Assert.Equal(first.ToVisitRecord().NewsCodes, stored.NewsCodes);
        Assert.Null(ledger.GetPrevious(Seed, 0, 4, Station));
        Assert.Null(ledger.GetPrevious(Seed ^ 1UL, 0, 3, Station));

        LivingStationSnapshot second = LivingStationGenerator.Generate(Request(
            timeSeconds: 600,
            visitNumber: (stored?.VisitNumber ?? 0) + 1,
            runIndex: 1,
            previous: stored));
        Assert.NotEmpty(second.WhileAway);

        ledger.Clear();
        Assert.Equal(0, ledger.Count);
        Assert.Null(ledger.GetPrevious(Seed, 0, 3, Station));
    }

    [Fact]
    public void Generate_IsIndependentOfCurrentCulture()
    {
        CultureInfo previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
            string ru = Fingerprint(LivingStationGenerator.Generate(Request(
                timeSeconds: 1234,
                visitNumber: 2,
                runIndex: 1,
                previous: new LivingStationVisitRecord(100, 0, 1, StationMood.Calm, StationTraffic.Quiet, Array.Empty<string>()))));
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            string en = Fingerprint(LivingStationGenerator.Generate(Request(
                timeSeconds: 1234,
                visitNumber: 2,
                runIndex: 1,
                previous: new LivingStationVisitRecord(100, 0, 1, StationMood.Calm, StationTraffic.Quiet, Array.Empty<string>()))));
            Assert.Equal(ru, en);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    [Fact]
    public void Generate_ResolvesUnspecifiedEconomyAndFactionFromSystemStatics()
    {
        (SystemKey stationKey, _, _) = ALifeTestKit.FindKeys();
        SystemStaticInfo info = ALifeSystemStatics.Describe(Seed, stationKey);
        var request = new LivingStationRequest(
            Seed,
            stationKey.SystemIndex,
            Station,
            PlanetType.Desert,
            RunIndex: 0,
            TimeSeconds: 300,
            VisitNumber: 1,
            GalaxyIndex: stationKey.GalaxyIndex);
        LivingStationSnapshot resolved = LivingStationGenerator.Generate(request);
        LivingStationSnapshot explicitSnapshot = LivingStationGenerator.Generate(
            request with { Economy = info.Economy, Faction = info.Faction });
        Assert.Equal(info.Economy, resolved.Economy);
        Assert.Equal(info.Faction, resolved.Faction);
        Assert.Equal(Fingerprint(explicitSnapshot), Fingerprint(resolved));
    }

    [Fact]
    public void Generate_ValidationErrors_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => LivingStationGenerator.Generate(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => LivingStationGenerator.Generate(Request(systemIndex: -1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => LivingStationGenerator.Generate(Request(runIndex: -1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => LivingStationGenerator.Generate(Request(visitNumber: -1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => LivingStationGenerator.Generate(Request(worldSeed: Seed) with { GalaxyIndex = -1 }));
    }

    [Fact]
    public void Generator_DoesNotChangeMarketOrPhase0Defaults()
    {
        Assert.False(new ALifeConfig().Enabled);
        Assert.False(ALifeConfig.Legacy.Enabled);
        var market = new StationMarket(EconomyType.Agricultural, 12345UL);
        int[] buyBefore = new int[CommodityCatalog.Count];
        int[] stockBefore = new int[CommodityCatalog.Count];
        for (int id = 0; id < CommodityCatalog.Count; id++)
        {
            buyBefore[id] = market.BuyPrice(id);
            stockBefore[id] = market.Stock(id);
        }

        for (int i = 0; i < 16; i++)
        {
            LivingStationGenerator.Generate(Request(timeSeconds: i * 730, visitNumber: i + 1));
        }

        for (int id = 0; id < CommodityCatalog.Count; id++)
        {
            Assert.Equal(buyBefore[id], market.BuyPrice(id));
            Assert.Equal(stockBefore[id], market.Stock(id));
        }
    }

    [Fact]
    public void CoreLivingStationSources_DoNotUseSystemClockOrRandom()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string alifeDir = Path.Combine(root!, "src", "Core", "ALife");
        string[] files = Directory.GetFiles(alifeDir, "LivingStation*.cs");
        Assert.NotEmpty(files);

        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
        };
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    private static string? FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}
