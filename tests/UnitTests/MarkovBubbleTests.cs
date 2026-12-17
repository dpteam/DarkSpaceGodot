using System;
using System.Collections.Generic;
using System.Text;
using DarkSpace.Core.MarkovReasoning;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты текстовых облачков: LOD, лимиты, приоритеты, язык и подавление.</summary>
public sealed class MarkovBubbleTests
{
    private static SpeechBubbleSource Source(
        ulong speakerId,
        string text,
        float x = 0f,
        float z = 3f,
        int priority = 500,
        int understanding = 1000,
        bool important = false,
        string? translation = null)
        => new()
        {
            SpeakerId = speakerId,
            SpeakerName = "NPC " + speakerId,
            Text = text,
            Translation = translation,
            Position = new AudioPoint(x, 0.0, z),
            Priority = priority,
            Understanding = understanding,
            IsImportant = important,
            DurationSeconds = 5,
        };

    [Fact]
    public void Lod_ResolvesByDistance()
    {
        var settings = new SpeechBubbleSettings
        {
            FullDistanceMeters = 6f,
            DimmedDistanceMeters = 14f,
            EllipsisDistanceMeters = 26f,
        };
        Assert.Equal(BubbleLod.Full, SpeechBubbleModel.ResolveLod(1f, settings));
        Assert.Equal(BubbleLod.Full, SpeechBubbleModel.ResolveLod(6f, settings));
        Assert.Equal(BubbleLod.Dimmed, SpeechBubbleModel.ResolveLod(10f, settings));
        Assert.Equal(BubbleLod.Ellipsis, SpeechBubbleModel.ResolveLod(20f, settings));
        Assert.Equal(BubbleLod.Hidden, SpeechBubbleModel.ResolveLod(40f, settings));
        Assert.Equal(BubbleLod.Hidden, SpeechBubbleModel.ResolveLod(float.NaN, settings));
    }

    [Fact]
    public void Plan_NearBubbleShowsFullText()
    {
        var context = new SpeechBubbleContext();
        SpeechBubblePlan plan = SpeechBubbleModel.Plan(
            new[] { Source(1UL, "Смена тянется с утра.") },
            context);
        SpeechBubble bubble = Assert.Single(plan.Bubbles);
        Assert.Equal(BubbleLod.Full, bubble.Lod);
        Assert.Equal(1000, bubble.OpacityPermille);
        Assert.Equal("Смена тянется с утра.", bubble.DisplayText);
        Assert.True(bubble.Understood);
        Assert.Equal(0, plan.HiddenCount);
    }

    [Fact]
    public void Plan_LongTextIsShortenedWithEllipsis()
    {
        var builder = new StringBuilder();
        for (int i = 0; i < 40; i++)
        {
            builder.Append("слово ");
        }

        SpeechBubblePlan plan = SpeechBubbleModel.Plan(
            new[] { Source(1UL, builder.ToString().Trim()) },
            new SpeechBubbleContext());
        SpeechBubble bubble = Assert.Single(plan.Bubbles);
        Assert.True(bubble.Truncated);
        Assert.EndsWith("…", bubble.DisplayText);
        Assert.True(bubble.DisplayText.Length <= 72);
    }

    [Fact]
    public void Plan_GlobalStatesSuppressAllBubbles()
    {
        var cases = new (SpeechBubbleContext Context, BubbleSuppressionReason Reason)[]
        {
            (new SpeechBubbleContext { InCombat = true }, BubbleSuppressionReason.Combat),
            (new SpeechBubbleContext { Paused = true }, BubbleSuppressionReason.Paused),
            (new SpeechBubbleContext { ModalOpen = true }, BubbleSuppressionReason.Modal),
            (new SpeechBubbleContext { PlayerDead = true }, BubbleSuppressionReason.PlayerDead),
        };
        foreach ((SpeechBubbleContext context, BubbleSuppressionReason expected) in cases)
        {
            SpeechBubblePlan plan = SpeechBubbleModel.Plan(
                new[] { Source(1UL, "Смена тянется с утра.") },
                context);
            Assert.Empty(plan.Bubbles);
            Assert.Equal(expected, plan.Suppression);
            Assert.Equal(1, plan.HiddenCount);
        }
    }

    [Fact]
    public void Plan_LimitsBubblesDeduplicatesSpeakersAndPrioritizes()
    {
        var settings = new SpeechBubbleSettings { MaxBubbles = 3 };
        var sources = new List<SpeechBubbleSource>();
        for (int i = 1; i <= 8; i++)
        {
            sources.Add(Source((ulong)i, "Реплика про смену номер " + i + ".", z: i, priority: 100 + (i * 20)));
        }

        sources.Add(Source(1UL, "Повторная реплика того же говорящего.", z: 1f, priority: 990));
        sources.Add(Source(9UL, "Очень важная реплика про блокаду.", z: 20f, priority: 900, important: true));
        SpeechBubblePlan plan = SpeechBubbleModel.Plan(sources, new SpeechBubbleContext(), settings);
        Assert.Equal(3, plan.Bubbles.Count);
        var speakers = new HashSet<ulong>();
        foreach (SpeechBubble bubble in plan.Bubbles)
        {
            Assert.True(speakers.Add(bubble.SpeakerId));
        }

        Assert.Contains(plan.Bubbles, bubble => bubble.SpeakerId == 9UL && bubble.Priority == 1000);
        Assert.True(plan.HiddenCount > 0);
    }

    [Fact]
    public void Plan_UnknownLanguageWithoutTranslationCollapsesToEllipsis()
    {
        SpeechBubblePlan plan = SpeechBubbleModel.Plan(
            new[] { Source(1UL, "Ксено-речь без перевода.", understanding: 100) },
            new SpeechBubbleContext());
        SpeechBubble bubble = Assert.Single(plan.Bubbles);
        Assert.False(bubble.Understood);
        Assert.False(bubble.Translated);
        Assert.Equal("…", bubble.DisplayText);
    }

    [Fact]
    public void Plan_TranslationIsDisplayed()
    {
        var source = Source(1UL, "Ксено-речь про груз.", understanding: 100, translation: "Перевод про груз.");
        SpeechBubblePlan plan = SpeechBubbleModel.Plan(new[] { source }, new SpeechBubbleContext());
        SpeechBubble bubble = Assert.Single(plan.Bubbles);
        Assert.True(bubble.Translated);
        Assert.Equal("Перевод про груз.", bubble.DisplayTranslation);
        Assert.NotEqual("…", bubble.DisplayText);
    }

    [Fact]
    public void Plan_ComputesBearingToSpeaker()
    {
        SpeechBubblePlan plan = SpeechBubbleModel.Plan(
            new[] { Source(1UL, "Реплика справа.", x: 5f, z: 0f) },
            new SpeechBubbleContext { ListenerYawRad = 0f });
        SpeechBubble bubble = Assert.Single(plan.Bubbles);
        Assert.InRange(bubble.BearingRad, 1.5f, 1.6f);
    }
}