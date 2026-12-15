using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using DarkSpace.Core.Emotes;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class EmoteCatalogTests
{
    [Fact]
    public void Catalog_HasEightDistinctEmotesInWheelOrder()
    {
        Assert.Equal(8, EmoteCatalog.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var kinds = new HashSet<EmoteAnimationKind>();
        for (int i = 0; i < EmoteCatalog.Count; i++)
        {
            EmoteDefinition emote = EmoteCatalog.Items[i];
            Assert.Equal(i, emote.Index);
            Assert.True(ids.Add(emote.Id), $"дубликат id: {emote.Id}");
            Assert.True(kinds.Add(emote.Kind), $"дубликат анимации: {emote.Kind}");
            Assert.InRange(emote.ShortLabel.Length, 2, 8);
            Assert.False(string.IsNullOrWhiteSpace(emote.Title));
            Assert.False(string.IsNullOrWhiteSpace(emote.Description));
            Assert.False(string.IsNullOrWhiteSpace(emote.ChatAction));
            Assert.InRange(emote.DurationSeconds, 1.0, 6.0);
            Assert.Equal(i, EmoteCatalog.Get(i)!.Index);
        }
    }

    [Fact]
    public void Catalog_GetAndNormalize_WrapAndHandleInvalid()
    {
        Assert.Equal(0, EmoteCatalog.NormalizeIndex(8));
        Assert.Equal(7, EmoteCatalog.NormalizeIndex(-1));
        Assert.Equal(0, EmoteCatalog.Get(8)!.Index);
        Assert.Equal("facepalm", EmoteCatalog.Get(-1)!.Id);
        Assert.Null(EmoteCatalog.FindById("nope"));
        Assert.Null(EmoteCatalog.FindById(null));
        Assert.Equal("wave", EmoteCatalog.FindById("wave")!.Id);
    }

    [Theory]
    [InlineData(0f, -1f, 0)]
    [InlineData(1f, -1f, 1)]
    [InlineData(1f, 0f, 2)]
    [InlineData(1f, 1f, 3)]
    [InlineData(0f, 1f, 4)]
    [InlineData(-1f, 1f, 5)]
    [InlineData(-1f, 0f, 6)]
    [InlineData(-1f, -1f, 7)]
    [InlineData(0f, -0.4f, 0)]
    [InlineData(0f, -0.2f, -1)]
    [InlineData(0f, 0f, -1)]
    public void SelectSlot_MapsDirectionClockwiseFromTop(float dx, float dy, int expected)
    {
        int? slot = EmoteWheelMath.SelectSlot(dx, dy, 8);
        if (expected < 0)
        {
            Assert.Null(slot);
        }
        else
        {
            Assert.Equal(expected, slot);
        }
    }

    [Fact]
    public void SelectSlot_HandlesCountsAndNonFiniteInputs()
    {
        Assert.Null(EmoteWheelMath.SelectSlot(1f, 0f, 0));
        Assert.Null(EmoteWheelMath.SelectSlot(1f, 0f, -4));
        Assert.Null(EmoteWheelMath.SelectSlot(float.NaN, 0f, 8));
        Assert.Null(EmoteWheelMath.SelectSlot(1f, float.PositiveInfinity, 8));
        Assert.Equal(0, EmoteWheelMath.SelectSlot(0f, -1f, 4));
        Assert.Equal(1, EmoteWheelMath.SelectSlot(1f, 0f, 4));
        Assert.Equal(0, EmoteWheelMath.SelectSlot(0f, -1f, 1));
    }

    [Fact]
    public void SlotCenterAngle_MatchesSelectSlotDirection()
    {
        for (int i = 0; i < EmoteCatalog.Count; i++)
        {
            float angle = EmoteWheelMath.SlotCenterAngle(i, EmoteCatalog.Count);
            float dx = MathF.Cos(angle);
            float dy = MathF.Sin(angle);
            Assert.Equal(i, EmoteWheelMath.SelectSlot(dx, dy, EmoteCatalog.Count));
        }
    }

    [Fact]
    public void ChatAndBannerText_AreDeterministicAndCultureInvariant()
    {
        CultureInfo previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("ru-RU");
            EmoteDefinition wave = EmoteCatalog.Items[0];
            string bannerRu = EmoteCatalog.BannerText(wave);
            string netRu = EmoteCatalog.NetChatLine(wave);
            string lineRu = EmoteCatalog.CompanionLine("Иван", wave);

            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            Assert.Equal(bannerRu, EmoteCatalog.BannerText(wave));
            Assert.Equal(netRu, EmoteCatalog.NetChatLine(wave));
            Assert.Equal(lineRu, EmoteCatalog.CompanionLine("Иван", wave));
            Assert.Contains("ПРИВЕТ", bannerRu);
            Assert.StartsWith("[ЭМОТА]", netRu);
            Assert.StartsWith("Иван ", lineRu);
            Assert.StartsWith("Пилот ", EmoteCatalog.CompanionLine("   ", wave));
            for (int i = 0; i < EmoteCatalog.Count; i++)
            {
                Assert.True(EmoteCatalog.NetChatLine(EmoteCatalog.Items[i]).Length <= 120);
                Assert.True(EmoteCatalog.BannerText(EmoteCatalog.Items[i]).Length <= 120);
            }
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }
}
