using System;
using System.Collections.Generic;
using DarkSpace.Core.Emotes;
using DarkSpace.Core.Station;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class HubPresenceTests
{
    private static HubPresenceSample Sample(
        int id = 1,
        string? name = "Пилот",
        float x = 0f,
        float y = 0f,
        float z = 0f,
        float yaw = 0f,
        string? anim = null)
        => new(id, name, x, y, z, yaw, anim);

    [Fact]
    public void Upsert_NewPlayer_AppearsAtTargetWithNormalizedName()
    {
        var roster = new HubPresenceRoster();
        bool accepted = roster.Upsert(Sample(id: 7, name: "  Вася  ", x: 1.5f, y: 0f, z: -2.0f, yaw: 0.5f), out HubPresenceAvatar? avatar);

        Assert.True(accepted);
        Assert.NotNull(avatar);
        Assert.Equal(1, roster.Count);
        Assert.Equal(7, avatar!.PlayerId);
        Assert.Equal("Вася", avatar.Name);
        Assert.Equal(1.5f, avatar.X);
        Assert.Equal(-2.0f, avatar.Z);
        Assert.Equal(0.5f, avatar.Yaw);
        Assert.Equal(0f, avatar.MoveBlend);
        Assert.False(avatar.HasAnim);
    }

    [Fact]
    public void Upsert_NameFallbackAndTrimming()
    {
        var roster = new HubPresenceRoster();
        roster.Upsert(Sample(id: 42, name: "   "), out HubPresenceAvatar? empty);
        roster.Upsert(Sample(id: 43, name: new string('A', 40)), out HubPresenceAvatar? longName);

        Assert.Equal("ПИЛОТ 42", empty!.Name);
        Assert.Equal(HubPresenceRoster.MaxNameLength, longName!.Name.Length);
    }

    [Fact]
    public void Upsert_InvalidNonFiniteValues_AreRejectedAndDoNotOverwriteState()
    {
        var roster = new HubPresenceRoster();
        Assert.True(roster.Upsert(Sample(id: 1, x: 1f, z: 2f), out _));

        Assert.False(roster.Upsert(Sample(id: 1, x: float.NaN, z: 2f), out HubPresenceAvatar? rejected));
        Assert.Null(rejected);
        Assert.False(roster.Upsert(Sample(id: 1, x: 1f, y: float.PositiveInfinity, z: 2f), out _));
        Assert.False(roster.Upsert(Sample(id: 2, yaw: float.NaN), out _));
        Assert.Equal(1, roster.Count);
        Assert.True(roster.TryGet(1, out HubPresenceAvatar? kept));
        Assert.Equal(1f, kept!.TargetX);
        Assert.Equal(2f, kept.TargetZ);
    }

    [Fact]
    public void Upsert_ClampsCoordinatesToStationBox()
    {
        var roster = new HubPresenceRoster();
        roster.Upsert(Sample(id: 1, x: -999f, y: -50f, z: 999f), out HubPresenceAvatar? low);
        Assert.Equal(HubPresenceRoster.MinX, low!.X);
        Assert.Equal(HubPresenceRoster.MinY, low.Y);
        Assert.Equal(HubPresenceRoster.MaxZ, low.Z);

        roster.Upsert(Sample(id: 2, x: 999f, y: 50f, z: -999f), out HubPresenceAvatar? high);
        Assert.Equal(HubPresenceRoster.MaxX, high!.X);
        Assert.Equal(HubPresenceRoster.MaxY, high.Y);
        Assert.Equal(HubPresenceRoster.MinZ, high.Z);
    }

    [Fact]
    public void NormalizeYaw_WrapsIntoMinusPiToPi()
    {
        float tau = MathF.PI * 2f;
        Assert.Equal(0f, HubPresenceRoster.NormalizeYaw(0f), 5);
        Assert.Equal(0.25f, HubPresenceRoster.NormalizeYaw(0.25f + tau), 4);
        Assert.Equal(0.25f, HubPresenceRoster.NormalizeYaw(0.25f - (2f * tau)), 4);
        Assert.Equal(MathF.PI, HubPresenceRoster.NormalizeYaw(-MathF.PI), 4);
        Assert.Equal(-MathF.PI * 0.5f, HubPresenceRoster.NormalizeYaw(3f * MathF.PI * 0.5f), 4);
        Assert.InRange(HubPresenceRoster.NormalizeYaw(123.456f), -MathF.PI, MathF.PI);
        Assert.Equal(0f, HubPresenceRoster.NormalizeYaw(float.NaN));
    }

    [Fact]
    public void ColorSlot_IsDeterministicAndInRemoteRange()
    {
        Assert.InRange(HubPresenceRoster.ColorSlot(0), 1, 3);
        Assert.InRange(HubPresenceRoster.ColorSlot(-12345), 1, 3);
        Assert.Equal(HubPresenceRoster.ColorSlot(5), HubPresenceRoster.ColorSlot(5));
        var slots = new HashSet<int>
        {
            HubPresenceRoster.ColorSlot(1),
            HubPresenceRoster.ColorSlot(2),
            HubPresenceRoster.ColorSlot(3),
        };
        Assert.Equal(3, slots.Count);
    }

    [Fact]
    public void Advance_SmoothlyInterpolatesPositionTowardTarget()
    {
        var roster = new HubPresenceRoster();
        roster.Upsert(Sample(id: 1, x: 0f, z: 0f), out HubPresenceAvatar? avatar);
        roster.Upsert(Sample(id: 1, x: 1f, z: 0f), out _);

        roster.Advance(0.05f);
        Assert.InRange(avatar!.X, 0.05f, 0.99f);
        Assert.NotEqual(1f, avatar.X);

        for (int i = 0; i < 120; i++)
        {
            roster.Advance(1f / 60f);
        }

        Assert.InRange(avatar.X, 0.99f, 1.0f);
        Assert.InRange(avatar.Z, -0.01f, 0.01f);
    }

    [Fact]
    public void Advance_NonFiniteOrNonPositiveDelta_IsIgnored()
    {
        var roster = new HubPresenceRoster();
        roster.Upsert(Sample(id: 1, x: 0f), out HubPresenceAvatar? avatar);
        roster.Upsert(Sample(id: 1, x: 1f), out _);

        roster.Advance(float.NaN);
        roster.Advance(0f);
        roster.Advance(-1f);
        Assert.Equal(0f, avatar!.X);

        roster.Advance(100f);
        Assert.True(avatar.X > 0f);
    }

    [Fact]
    public void Upsert_LargeJump_TeleportsWithoutTrail()
    {
        var roster = new HubPresenceRoster();
        roster.Upsert(Sample(id: 1, x: 0f, z: 0f), out HubPresenceAvatar? avatar);
        roster.Upsert(Sample(id: 1, x: 10f, z: 0f), out _);

        Assert.Equal(10f, avatar!.X, 3);
        Assert.Equal(0f, avatar.MoveBlend);
        Assert.Equal(0f, avatar.MovingSeconds);
    }

    [Fact]
    public void Advance_WalkBlendRisesWhileMovingAndDecaysAtRest()
    {
        var roster = new HubPresenceRoster();
        roster.Upsert(Sample(id: 1, x: 0f, z: 0f), out HubPresenceAvatar? avatar);
        roster.Upsert(Sample(id: 1, x: 0.2f, z: 0f), out _);
        Assert.True(avatar!.MovingSeconds > 0f);

        for (int i = 0; i < 18; i++)
        {
            roster.Upsert(Sample(id: 1, x: 0.2f + ((i + 1) * 0.1f), z: 0f), out _);
            roster.Advance(1f / 60f);
        }

        Assert.True(avatar.MoveBlend > 0.5f);
        Assert.True(avatar.WalkPhase > 0f);

        for (int i = 0; i < 90; i++)
        {
            roster.Upsert(Sample(id: 1, x: 2.0f, z: 0f), out _);
            roster.Advance(1f / 60f);
        }

        Assert.True(avatar.MoveBlend < 0.05f);
    }

    [Fact]
    public void Advance_YawTakesShortestArcAcrossWrap()
    {
        var roster = new HubPresenceRoster();
        float start = MathF.PI - 0.1f;
        float target = -MathF.PI + 0.1f;
        roster.Upsert(Sample(id: 1, yaw: start), out HubPresenceAvatar? avatar);
        roster.Upsert(Sample(id: 1, yaw: target), out _);

        roster.Advance(0.05f);
        float initialDistance = MathF.Abs(HubPresenceRoster.NormalizeYaw(target - start));
        float afterDistance = MathF.Abs(HubPresenceRoster.NormalizeYaw(target - avatar!.Yaw));
        Assert.True(afterDistance < initialDistance, $"yaw={avatar.Yaw}, dist={afterDistance}");
        Assert.InRange(avatar.Yaw, -MathF.PI, MathF.PI);
    }

    [Fact]
    public void Anim_ValidEmotePlaysAndExpires_UnknownIsIgnored()
    {
        var roster = new HubPresenceRoster();
        roster.Upsert(Sample(id: 1, anim: "not-an-emote"), out HubPresenceAvatar? ignored);
        Assert.Equal(string.Empty, ignored!.AnimId);
        Assert.False(ignored.HasAnim);

        roster.Upsert(Sample(id: 1, anim: "bow"), out _);
        Assert.Equal("bow", ignored.AnimId);
        Assert.True(ignored.HasAnim);
        Assert.True(ignored.AnimDuration > 0f);

        EmoteDefinition bow = EmoteCatalog.FindById("bow")!;
        AdvanceFor(roster, (float)bow.DurationSeconds * 0.5f);
        // Повторный пакет с той же эмоцией не должен перезапускать таймер.
        roster.Upsert(Sample(id: 1, anim: "bow"), out _);
        Assert.InRange(ignored.AnimElapsed, (float)bow.DurationSeconds * 0.48f, (float)bow.DurationSeconds * 0.52f);

        AdvanceFor(roster, (float)bow.DurationSeconds);
        Assert.False(ignored.HasAnim);
        Assert.Equal(string.Empty, ignored.AnimId);
    }

    private static void AdvanceFor(HubPresenceRoster roster, float seconds, float step = 1f / 60f)
    {
        int steps = (int)MathF.Ceiling(seconds / step);
        for (int i = 0; i < steps; i++)
        {
            roster.Advance(step);
        }
    }

    [Fact]
    public void Anim_ChangingEmoteRestartsTimer()
    {
        var roster = new HubPresenceRoster();
        roster.Upsert(Sample(id: 1, anim: "wave"), out HubPresenceAvatar? avatar);
        roster.Advance(0.5f);
        Assert.True(avatar!.AnimElapsed > 0f);
        roster.Upsert(Sample(id: 1, anim: "salute"), out _);
        Assert.Equal("salute", avatar.AnimId);
        Assert.Equal(0f, avatar.AnimElapsed);
    }

    [Fact]
    public void RemoveAndClear_DropPlayers()
    {
        var roster = new HubPresenceRoster();
        roster.Upsert(Sample(id: 1), out _);
        roster.Upsert(Sample(id: 2), out _);
        Assert.Equal(2, roster.Count);
        Assert.True(roster.Remove(1));
        Assert.False(roster.Remove(1));
        Assert.False(roster.Contains(1));
        Assert.True(roster.Contains(2));

        roster.Clear();
        Assert.Equal(0, roster.Count);
        Assert.Empty(roster.Players);
    }
}
