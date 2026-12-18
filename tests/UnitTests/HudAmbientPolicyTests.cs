using System.Collections.Generic;
using DarkSpace.Core.Quests;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты политики «атмосферных» карточек HUD: пустой трекер заданий и оттихший чат скрываются,
/// карточки-события уступают модалкам и возвращаются после закрытия, а окно события конечно.
/// </summary>
public sealed class HudAmbientPolicyTests
{
    [Fact]
    public void QuestTracker_HiddenWhenJournalIsEmpty()
    {
        Assert.False(HudAmbientPolicy.ShowQuestTracker(0, 0));
        Assert.False(HudAmbientPolicy.ShowQuestTracker(-1, 0));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    [InlineData(3, 2)]
    public void QuestTracker_VisibleWithActiveOrTrackedQuests(int active, int tracked)
    {
        Assert.True(HudAmbientPolicy.ShowQuestTracker(active, tracked));
    }

    [Fact]
    public void EmptyQuestHint_OnlyWhileWindowIsActive()
    {
        Assert.True(HudAmbientPolicy.ShowEmptyQuestHint(0, 0, hintWindowActive: true));
        Assert.False(HudAmbientPolicy.ShowEmptyQuestHint(0, 0, hintWindowActive: false));
        // Есть задания — намёк «пусто» не рисуется даже в окне.
        Assert.False(HudAmbientPolicy.ShowEmptyQuestHint(1, 0, hintWindowActive: true));
    }

    [Fact]
    public void QuestPanel_ReturnsAfterEmptyHintExpiresWhenQuestAppears()
    {
        // Регрессия: плашка журнала раньше считала «разрешено» через собственный Visible и,
        // один раз скрывшись после истечения намёка, больше не показывалась даже с заданием.
        bool hostAllowed = true;

        Assert.True(HudAmbientPolicy.ShowQuestPanel(hostAllowed, 0, 0, hintWindowActive: true));
        Assert.False(HudAmbientPolicy.ShowQuestPanel(hostAllowed, 0, 0, hintWindowActive: false));

        // Игрок взял задание: хост по-прежнему разрешает плашку — она обязана вернуться.
        Assert.True(HudAmbientPolicy.ShowQuestPanel(hostAllowed, 1, 0, hintWindowActive: false));
        Assert.True(HudAmbientPolicy.ShowQuestPanel(hostAllowed, 0, 1, hintWindowActive: false));
    }

    [Fact]
    public void QuestPanel_RespectsHostAndEmptyStates()
    {
        Assert.False(HudAmbientPolicy.ShowQuestPanel(hostAllowed: false, 3, 2, hintWindowActive: true));
        Assert.False(HudAmbientPolicy.ShowQuestPanel(hostAllowed: true, 0, 0, hintWindowActive: false));
        Assert.True(HudAmbientPolicy.ShowQuestPanel(hostAllowed: true, 2, 1, hintWindowActive: false));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(-3, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public void AmbientChat_HiddenWithoutVisibleLines(int visibleLines, bool expected)
    {
        Assert.Equal(expected, HudAmbientPolicy.ShowAmbientChat(visibleLines));
    }

    [Fact]
    public void EventCard_HiddenByAnyModalAndReturnedAfterClose()
    {
        var stack = new OverlayStackModel();

        Assert.True(HudAmbientPolicy.ShowEventCard(hasContent: true, stack));
        Assert.False(HudAmbientPolicy.ShowEventCard(hasContent: false, stack));
        Assert.True(HudAmbientPolicy.AmbientCardsVisible(stack));

        stack.Push(HudOverlayKind.Guide);
        Assert.False(HudAmbientPolicy.ShowEventCard(hasContent: true, stack));
        Assert.False(HudAmbientPolicy.AmbientCardsVisible(stack));

        Assert.True(stack.Remove(HudOverlayKind.Guide));
        Assert.True(HudAmbientPolicy.ShowEventCard(hasContent: true, stack));
        Assert.True(HudAmbientPolicy.AmbientCardsVisible(stack));
    }

    [Fact]
    public void ExpandedChat_AlsoHidesEventCards()
    {
        var stack = new OverlayStackModel();
        stack.Push(HudOverlayKind.Chat);

        Assert.False(HudAmbientPolicy.ShowEventCard(hasContent: true, stack));
    }

    [Fact]
    public void AmbientPolicy_NullStackThrows()
    {
        Assert.Throws<System.ArgumentNullException>(() => HudAmbientPolicy.ShowEventCard(true, null!));
        Assert.Throws<System.ArgumentNullException>(() => HudAmbientPolicy.AmbientCardsVisible(null!));
    }

    [Fact]
    public void TransientCard_ExpiresAfterItsWindow()
    {
        var card = new HudTransientCard(HudAmbientPolicy.EventCardSeconds);

        Assert.False(card.IsVisible);
        card.Show();
        Assert.True(card.IsVisible);
        Assert.Equal(card.VisibleSeconds, card.RemainingSeconds, 3);

        card.Tick(card.VisibleSeconds - 0.1);
        Assert.True(card.IsVisible);
        card.Tick(0.2);
        Assert.False(card.IsVisible);
        Assert.Equal(0.0, card.RemainingSeconds, 3);
    }

    [Fact]
    public void TransientCard_ShowExtendsAndHideStops()
    {
        var card = new HudTransientCard();
        card.Show();
        card.Tick(2.0);
        card.Show();
        Assert.Equal(card.VisibleSeconds, card.RemainingSeconds, 3);

        card.Hide();
        Assert.False(card.IsVisible);
        card.Tick(1.0);
        Assert.False(card.IsVisible);
    }

    [Fact]
    public void TransientCard_IgnoresInvalidDeltaAndClampsWindow()
    {
        var card = new HudTransientCard(1.0);
        // Окно нормализуется до минимума HudHintLifetime (4 с), а не 1 с.
        Assert.Equal(HudHintLifetime.MinVisibleSeconds, card.VisibleSeconds, 3);

        card.Show();
        double before = card.RemainingSeconds;
        card.Tick(double.NaN);
        card.Tick(-5.0);
        Assert.Equal(before, card.RemainingSeconds, 3);
    }

    [Theory]
    [InlineData(0f, 10, HudTextFit.NoWrap)]
    [InlineData(-4f, 10, HudTextFit.NoWrap)]
    [InlineData(0.5f, 10, HudTextFit.NoWrap)]
    [InlineData(9f, 10, HudTextFit.NoWrap)]
    [InlineData(10f, 10, 10f)]
    [InlineData(120f, 10, 120f)]
    public void SafeWrapWidth_DisablesWrapForZeroOrTinyWidth(float width, int fontSize, float expected)
    {
        Assert.Equal(expected, HudTextFit.SafeWrapWidth(width, fontSize));
    }

    [Fact]
    public void SafeWrapWidth_NonFiniteWidthBecomesNoWrap()
    {
        Assert.Equal(HudTextFit.NoWrap, HudTextFit.SafeWrapWidth(float.NaN, 10));
        Assert.Equal(HudTextFit.NoWrap, HudTextFit.SafeWrapWidth(float.PositiveInfinity, 10));
    }

    [Fact]
    public void QuestRuntime_CountsActiveAndTrackedForTracker()
    {
        var runtime = new QuestRuntime(0x51A7UL);
        Assert.Equal(0, runtime.ActiveCount);
        Assert.Equal(0, runtime.TrackedCount);
        Assert.False(HudAmbientPolicy.ShowQuestTracker(runtime.ActiveCount, runtime.TrackedCount));

        QuestOffer offer = BuildOffer();
        Assert.True(runtime.AcceptOffer(offer).Success);
        Assert.Equal(1, runtime.ActiveCount);
        Assert.Equal(0, runtime.TrackedCount);
        Assert.True(HudAmbientPolicy.ShowQuestTracker(runtime.ActiveCount, runtime.TrackedCount));

        QuestEntry entry = runtime.Log.Entries[0];
        Assert.True(runtime.Track(entry.InstanceId).Success);
        Assert.Equal(1, runtime.TrackedCount);
    }

    private static QuestOffer BuildOffer()
    {
        var definition = new QuestDefinition
        {
            Id = "hud-ambient-test",
            Title = "Проверка HUD",
            Summary = "Поручение для теста политики HUD.",
            Type = QuestType.PersonalNpc,
            Kind = QuestKind.Personal,
            Objectives = new List<QuestObjectiveDefinition>
            {
                new()
                {
                    Id = "hud-ambient-objective",
                    Kind = QuestObjectiveKind.Visit,
                    Description = "Навестить заказчика",
                    TargetId = "hud-ambient-site",
                    RequiredCount = 1,
                },
            },
        };

        var offer = new QuestOffer
        {
            OfferId = "hud-ambient-offer",
            IssuerNpcId = 0x3003UL,
            IssuerNpcName = "Тея",
            LocationName = "Станция Тихий Док",
            Definition = definition,
        };
        offer.Normalize();
        return offer;
    }
}