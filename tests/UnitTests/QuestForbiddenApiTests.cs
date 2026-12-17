using DarkSpace.Core.Quests;
using DarkSpace.Core.Simulation.Missions;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Запрещённые API в ядре заданий и неизменность существующих контрактов «Смены».</summary>
public sealed class QuestForbiddenApiTests
{
    private static string RepoRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(dir))
        {
            if (File.Exists(Path.Combine(dir, "DarkSpace.sln")))
            {
                return dir;
            }

            dir = Directory.GetParent(dir)?.FullName;
        }

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }

    [Fact]
    public void CoreQuestSources_DoNotUseForbiddenApisOrGodot()
    {
        string dir = Path.Combine(RepoRoot(), "src", "Core", "Quests");
        string[] files = Directory.GetFiles(dir, "*.cs");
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
            "Guid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
            "GD.Print",
            "Thread.Sleep",
            "Stopwatch",
            "Environment.TickCount",
            "DarkSpace.Core.Simulation",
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

    [Fact]
    public void CoreQuestSources_DoNotContainAbsoluteUserPathsOrRealBrands()
    {
        string dir = Path.Combine(RepoRoot(), "src", "Core", "Quests");
        string[] forbidden = { "C:\\Users\\", "E:\\_DPT", "http://", "https://" };
        foreach (string file in Directory.GetFiles(dir, "*.cs"))
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Fact]
    public void ExistingMissionContracts_RemainIntactAndSeparate()
    {
        string dir = Path.Combine(RepoRoot(), "src", "Core", "Quests");
        Assert.True(Directory.Exists(dir));
        Assert.NotNull(typeof(QuestService));
        Assert.NotNull(typeof(QuestGenerator));
        Assert.NotNull(typeof(PersonalQuestGenerator));
        Assert.NotNull(typeof(QuestCatalog));
        Assert.NotNull(typeof(QuestChainCatalog));
        Assert.NotNull(typeof(QuestSaveState));
        Assert.Equal(3, Enum.GetValues<MissionType>().Length);
        Assert.Equal(3, MissionGenerator.OfferCount);
        Assert.Equal(300.0, MissionGenerator.DeadlineFor(MissionType.Delivery, 1.388, 0));
        Assert.Equal(240.0, MissionGenerator.DeadlineFor(MissionType.Survey, 0.96, 0));
        Assert.Equal(360.0, MissionGenerator.DeadlineFor(MissionType.Supply, 0.96, 0));
        Assert.Equal("05:00", MissionDeadline.Format(300.0));

        // Новый каталог заданий не использует контрактные типы MissionOffer/MissionState.
        foreach (QuestDefinition definition in QuestCatalog.All)
        {
            Assert.DoesNotContain("mission-", definition.Id, StringComparison.OrdinalIgnoreCase);
        }
    }
}
