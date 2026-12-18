using DarkSpace.Core.Quests;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты единой политики сроков заданий: масштабирование от типа/сложности/целей,
/// клампы, форматирование (минуты/часы) и HUD-остаток.
/// </summary>
public sealed class QuestDeadlineTests
{
    private static QuestDefinition Definition(
        double baseSeconds,
        int difficulty = 0,
        QuestType type = QuestType.Side,
        int required = 1,
        int optional = 0,
        double timeLimit = 0.0)
    {
        var definition = new QuestDefinition
        {
            Id = "test-quest",
            Title = "Тест",
            Type = type,
            Kind = QuestKind.Side,
            Difficulty = difficulty,
            DeadlineSeconds = baseSeconds,
        };
        for (int i = 0; i < required; i++)
        {
            definition.Objectives.Add(new QuestObjectiveDefinition
            {
                Id = "req-" + i,
                Kind = QuestObjectiveKind.Visit,
                TimeLimitSeconds = i == 0 ? timeLimit : 0.0,
            });
        }

        for (int i = 0; i < optional; i++)
        {
            definition.Objectives.Add(new QuestObjectiveDefinition
            {
                Id = "opt-" + i,
                Kind = QuestObjectiveKind.Collect,
                Optional = true,
            });
        }

        return definition;
    }

    [Fact]
    public void Scale_AllCatalogDefinitions_StayWithinPolicyBounds()
    {
        Assert.NotEmpty(QuestCatalog.All);
        foreach (QuestDefinition definition in QuestCatalog.All)
        {
            double scaled = QuestDeadline.Scale(definition);
            double min = QuestDeadline.HasHardTimeLimit(definition)
                ? QuestDeadline.HardLimitMinSeconds
                : QuestDeadline.MinSeconds;
            Assert.InRange(scaled, min, QuestDeadline.MaxSeconds);
            Assert.True(double.IsFinite(scaled), definition.Id);
        }
    }

    [Fact]
    public void Scale_HardTimeLimitedActivity_KeepsAuthoredTightLimit()
    {
        QuestDefinition race = QuestCatalog.Get("race-canyon-circuit")!;
        QuestDefinition sprint = QuestCatalog.Get("race-courier-sprint")!;
        Assert.True(QuestDeadline.HasHardTimeLimit(race));
        Assert.True(QuestDeadline.HasHardTimeLimit(sprint));
        Assert.Equal(180.0, QuestDeadline.Scale(race));
        Assert.Equal(120.0, QuestDeadline.Scale(sprint));
    }

    [Fact]
    public void Scale_HigherDifficulty_GivesLongerDeadline()
    {
        double easy = QuestDeadline.Scale(Definition(600.0, difficulty: 10));
        double hard = QuestDeadline.Scale(Definition(600.0, difficulty: 90));
        Assert.Equal(660.0, easy);
        Assert.Equal(1140.0, hard);
        Assert.True(hard > easy);
    }

    [Fact]
    public void Scale_ExtraRequiredObjectives_AddSixtySecondsEach()
    {
        double one = QuestDeadline.Scale(Definition(300.0, required: 1));
        double three = QuestDeadline.Scale(Definition(300.0, required: 3));
        Assert.Equal(300.0, one);
        Assert.Equal(420.0, three);
        Assert.Equal(2 * QuestDeadline.ExtraObjectiveSeconds, three - one);
    }

    [Fact]
    public void Scale_OptionalObjectives_AddThirtySecondsEach()
    {
        double none = QuestDeadline.Scale(Definition(300.0));
        double two = QuestDeadline.Scale(Definition(300.0, optional: 2));
        Assert.Equal(300.0, none);
        Assert.Equal(360.0, two);
        Assert.Equal(2 * QuestDeadline.OptionalObjectiveSeconds, two - none);
    }

    [Fact]
    public void Scale_TypeFactors_OrderStoryPersonalAndTravelAboveSide()
    {
        double side = QuestDeadline.Scale(Definition(600.0, type: QuestType.Side));
        double story = QuestDeadline.Scale(Definition(600.0, type: QuestType.Story));
        double personal = QuestDeadline.Scale(Definition(600.0, type: QuestType.PersonalNpc));
        double delivery = QuestDeadline.Scale(Definition(600.0, type: QuestType.Delivery));
        Assert.True(story > side);
        Assert.True(personal > side);
        Assert.True(delivery > side);
        Assert.True(story > personal);
        Assert.Equal(750.0, story);
        Assert.Equal(690.0, personal);
        Assert.Equal(660.0, delivery);
    }

    [Fact]
    public void Scale_ClampsToPolicyBounds()
    {
        Assert.Equal(QuestDeadline.MinSeconds, QuestDeadline.Scale(Definition(1.0)));
        Assert.Equal(QuestDeadline.MaxSeconds, QuestDeadline.Scale(Definition(100_000.0)));
        Assert.Equal(QuestDeadline.MaxSeconds, QuestDeadline.Scale(Definition(2000.0, difficulty: 100, required: 50)));
    }

    [Fact]
    public void Scale_MissingDeadlineStaysMissing_AndBrokenBaseUsesDefault()
    {
        // Авторский 0/отрицательный срок — «без срока», политика его не придумывает.
        Assert.Equal(0.0, QuestDeadline.Scale(Definition(0.0)));
        Assert.Equal(0.0, QuestDeadline.Scale(Definition(-500.0)));
        Assert.Equal(QuestDeadline.DefaultSeconds, QuestDeadline.Scale(Definition(double.NaN)));
        Assert.Equal(QuestDeadline.DefaultSeconds, QuestDeadline.Scale(Definition(double.PositiveInfinity)));
    }

    [Fact]
    public void ScaleBase_InvalidFactorAndCounts_AreNormalised()
    {
        double normal = QuestDeadline.ScaleBase(600.0, 0, 1, 0, 1.0);
        double broken = QuestDeadline.ScaleBase(600.0, 0, -10, -5, double.NaN);
        Assert.Equal(normal, broken);
        Assert.Equal(600.0, normal);
    }

    [Fact]
    public void Scale_IsDeterministic()
    {
        QuestDefinition first = Definition(480.0, difficulty: 35, required: 2, optional: 1);
        QuestDefinition second = Definition(480.0, difficulty: 35, required: 2, optional: 1);
        Assert.Equal(QuestDeadline.Scale(first), QuestDeadline.Scale(second));
        Assert.Equal(QuestDeadline.Scale(first), QuestDeadline.Scale(first));
        Assert.Throws<ArgumentNullException>(() => QuestDeadline.Scale(null!));
    }

    [Theory]
    [InlineData(0.0, "00:00")]
    [InlineData(-5.0, "00:00")]
    [InlineData(45.0, "00:45")]
    [InlineData(59.2, "01:00")]
    [InlineData(300.0, "05:00")]
    [InlineData(3600.0, "1:00:00")]
    [InlineData(3661.0, "1:01:01")]
    public void Format_UsesMinutesAndHours(double seconds, string expected)
    {
        Assert.Equal(expected, QuestDeadline.Format(seconds));
    }

    [Fact]
    public void Format_NonFinite_IsZero()
    {
        Assert.Equal("00:00", QuestDeadline.Format(double.NaN));
        Assert.Equal("00:00", QuestDeadline.Format(double.PositiveInfinity));
    }

    [Theory]
    [InlineData(0.0, "0 с")]
    [InlineData(45.0, "45 с")]
    [InlineData(60.0, "1 мин")]
    [InlineData(61.0, "2 мин")]
    [InlineData(720.0, "12 мин")]
    [InlineData(3600.0, "1 ч")]
    [InlineData(3661.0, "1 ч 02 мин")]
    [InlineData(5400.0, "1 ч 30 мин")]
    public void FormatSpan_UsesSecondsMinutesAndHours(double seconds, string expected)
    {
        Assert.Equal(expected, QuestDeadline.FormatSpan(seconds));
    }

    [Fact]
    public void Describe_And_DescribeRemaining_AreReadable()
    {
        Assert.Equal("срок 12:00 (≈12 мин)", QuestDeadline.Describe(720.0));
        Assert.Equal("осталось 04:12 (≈5 мин)", QuestDeadline.DescribeRemaining(252.0));
        Assert.Contains("срок 1:00:00", QuestDeadline.Describe(3600.0));
    }

    [Fact]
    public void GenerateOffers_UseCentralDeadlinePolicy_Deterministically()
    {
        QuestGenerationRequest request = QuestTestKit.Request();
        List<QuestOffer> first = QuestGenerator.GenerateOffers(request, 8);
        List<QuestOffer> second = QuestGenerator.GenerateOffers(QuestTestKit.Request(), 8);
        Assert.NotEmpty(first);
        for (int i = 0; i < first.Count; i++)
        {
            QuestDefinition offer = first[i].Definition;
            QuestDefinition source = QuestCatalog.Get(offer.Id)!;
            Assert.Equal(QuestDeadline.Scale(source), offer.DeadlineSeconds);
            Assert.Equal(first[i].Definition.DeadlineSeconds, second[i].Definition.DeadlineSeconds);
            Assert.InRange(
                offer.DeadlineSeconds,
                QuestDeadline.HasHardTimeLimit(source) ? QuestDeadline.HardLimitMinSeconds : QuestDeadline.MinSeconds,
                QuestDeadline.MaxSeconds);
        }
    }

    [Fact]
    public void PersonalQuest_RescueDeadlineIsShorterThanDream_AndWithinBounds()
    {
        QuestOffer rescue = PersonalQuestGenerator.Generate(
            QuestTestKit.PersonalRequest(theme: PersonalQuestTheme.Rescue));
        QuestOffer dream = PersonalQuestGenerator.Generate(
            QuestTestKit.PersonalRequest(theme: PersonalQuestTheme.Dream));
        Assert.InRange(rescue.Definition.DeadlineSeconds, QuestDeadline.MinSeconds, QuestDeadline.MaxSeconds);
        Assert.InRange(dream.Definition.DeadlineSeconds, QuestDeadline.MinSeconds, QuestDeadline.MaxSeconds);
        Assert.True(rescue.Definition.DeadlineSeconds < dream.Definition.DeadlineSeconds);
        Assert.True(rescue.Definition.DeadlineSeconds > 0.0);
    }

    [Fact]
    public void Runtime_TrackedDeadlineRemaining_CountsDownAndZeroWithoutDeadline()
    {
        var runtime = new QuestRuntime(QuestTestKit.WorldSeed);
        Assert.Equal(0.0, runtime.TrackedDeadlineRemaining());
        Assert.True(runtime.Offer(QuestTestKit.Offer("side-lost-cargo", "tracked")).Success);
        Assert.True(runtime.Accept("tracked").Success);
        Assert.True(runtime.Track("tracked").Success);

        QuestDefinition definition = QuestCatalog.Get("side-lost-cargo")!;
        Assert.Equal(definition.DeadlineSeconds, runtime.TrackedDeadlineRemaining(), 6);
        runtime.AdvanceTime(100.0);
        Assert.Equal(definition.DeadlineSeconds - 100.0, runtime.TrackedDeadlineRemaining(), 6);
    }
}