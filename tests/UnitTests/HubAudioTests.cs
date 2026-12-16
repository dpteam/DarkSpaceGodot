using System;
using System.Collections.Generic;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Karaoke;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class HubAudioTests
{
    private static readonly Dictionary<HubCue, (float PeakDb, float MinDuration, float MaxDuration)> Expected = new()
    {
        [HubCue.StepTile] = (-18f, 0.06f, 0.11f),
        [HubCue.StepLand] = (-12f, 0.10f, 0.20f),
        [HubCue.DoorOpen] = (-15f, 0.30f, 0.55f),
        [HubCue.DoorClose] = (-14f, 0.28f, 0.50f),
        [HubCue.GateOpen] = (-12f, 0.45f, 0.80f),
        [HubCue.GateClose] = (-12f, 0.40f, 0.75f),
        [HubCue.KaraokeTick] = (-18f, 0.03f, 0.08f),
        [HubCue.KaraokeStart] = (-14f, 0.12f, 0.30f),
        [HubCue.KaraokeHitPerfect] = (-12f, 0.10f, 0.25f),
        [HubCue.KaraokeHitGreat] = (-14f, 0.08f, 0.20f),
        [HubCue.KaraokeHitGood] = (-16f, 0.07f, 0.18f),
        [HubCue.KaraokeMiss] = (-16f, 0.10f, 0.22f),
        [HubCue.KaraokeCombo] = (-12f, 0.20f, 0.40f),
        [HubCue.KaraokeApplause] = (-12f, 1.2f, 1.8f),
    };

    [Fact]
    public void HubSynth_AllCuesHaveExpectedLevelDurationAndNoClipping()
    {
        foreach (HubCue cue in Enum.GetValues<HubCue>())
        {
            Assert.True(Expected.ContainsKey(cue), $"нет ожиданий для {cue}");
            var spec = Expected[cue];
            PcmBuffer buffer = AudioBank.RenderHub(cue);
            Assert.Equal(HubSynth.SampleRate, buffer.SampleRate);
            Assert.Equal(1, buffer.Channels);
            double duration = buffer.Frames / (double)buffer.SampleRate;
            Assert.InRange(duration, spec.MinDuration, spec.MaxDuration);
            double peakDb = PcmOps.ToDb(buffer.Peak());
            Assert.InRange(peakDb, spec.PeakDb - 0.15, spec.PeakDb + 0.15);
            Assert.True(peakDb <= -1.0, $"{cue}: peak {peakDb} above −1 dBFS");
            Assert.True(buffer.Rms() > 1e-4f, $"{cue}: silent");
            Assert.True(buffer.DcOffset() < 0.01f, $"{cue}: DC {buffer.DcOffset()}");
            for (int i = 0; i < buffer.Frames; i++)
            {
                Assert.True(float.IsFinite(buffer.Left[i]), $"{cue}: non-finite sample");
            }
        }
    }

    [Fact]
    public void HubSynth_IsDeterministic_AndStepVariantsDiffer()
    {
        Assert.Equal(1, HubSynth.VariantCount(HubCue.DoorOpen));
        Assert.Equal(4, HubSynth.VariantCount(HubCue.StepTile));
        Assert.Equal(1, HubSynth.VariantCount(HubCue.StepLand));

        byte[] first = PcmEncoder.Encode16Le(AudioBank.RenderHub(HubCue.GateOpen));
        byte[] second = PcmEncoder.Encode16Le(AudioBank.RenderHub(HubCue.GateOpen));
        Assert.Equal(first, second);

        var variants = new HashSet<string>();
        for (int v = 0; v < 4; v++)
        {
            PcmBuffer step = AudioBank.RenderHub(HubCue.StepTile, v);
            Assert.InRange(PcmOps.ToDb(step.Peak()), -18.15, -17.85);
            variants.Add(Convert.ToHexString(PcmEncoder.Encode16Le(step)));
        }

        Assert.Equal(4, variants.Count);
        // Вариант нормализуется по модулю.
        Assert.Equal(
            PcmEncoder.Encode16Le(AudioBank.RenderHub(HubCue.StepTile, 1)),
            PcmEncoder.Encode16Le(AudioBank.RenderHub(HubCue.StepTile, 5)));
        Assert.Equal(
            PcmEncoder.Encode16Le(AudioBank.RenderHub(HubCue.StepTile, 0)),
            PcmEncoder.Encode16Le(AudioBank.RenderHub(HubCue.StepTile, -4)));
    }

    [Fact]
    public void KaraokeSynth_LoopsAreSeamlessAudibleAndSongSpecific()
    {
        var distinct = new HashSet<string>();
        for (int songIndex = 0; songIndex < KaraokeCatalog.SongCount; songIndex++)
        {
            KaraokeSongDefinition song = KaraokeCatalog.Get(songIndex);
            PcmBuffer loop = AudioBank.RenderKaraokeLoop(songIndex);
            Assert.Equal(KaraokeSynth.SampleRate, loop.SampleRate);
            Assert.Equal(1, loop.Channels);
            int expectedFrames = (int)Math.Round(KaraokeSynth.LoopBeats * 60.0 / song.Bpm * KaraokeSynth.SampleRate);
            Assert.Equal(expectedFrames, loop.Frames);

            double peakDb = PcmOps.ToDb(loop.Peak());
            Assert.InRange(peakDb, -9.2, -8.8);
            double rmsDb = PcmOps.ToDb(loop.Rms());
            Assert.InRange(rmsDb, -30.0, -12.0);
            Assert.True(loop.DcOffset() < 0.01f, $"{song.Id}: DC {loop.DcOffset()}");
            float seam = LoopTools.SeamDiscontinuity(loop);
            Assert.True(seam <= 0.06f, $"{song.Id}: seam {seam}");
            for (int i = 0; i < loop.Frames; i += 97)
            {
                Assert.True(float.IsFinite(loop.Left[i]), $"{song.Id}: non-finite sample");
            }

            distinct.Add(Convert.ToHexString(PcmEncoder.Encode16Le(loop)));
        }

        Assert.Equal(KaraokeCatalog.SongCount, distinct.Count);
        // Нормализация индекса и детерминизм.
        Assert.Equal(
            PcmEncoder.Encode16Le(AudioBank.RenderKaraokeLoop(2)),
            PcmEncoder.Encode16Le(AudioBank.RenderKaraokeLoop(2 + KaraokeCatalog.SongCount)));
        Assert.Equal(
            PcmEncoder.Encode16Le(AudioBank.RenderKaraokeLoop(0)),
            PcmEncoder.Encode16Le(AudioBank.RenderKaraokeLoop(-KaraokeCatalog.SongCount)));
    }

    [Fact]
    public void FootstepTracker_EmitsByDistanceCyclesVariantsAndRespectsGround()
    {
        var tracker = new HubFootstepTracker();
        const float dt = 1f / 60f;
        int events = 0;
        var variants = new List<int>();
        for (int i = 0; i < 120; i++)
        {
            if (tracker.Update(dt, 3.1f, grounded: true, verticalSpeedBeforeMove: 0f, out HubFootstepEvent step))
            {
                Assert.False(step.IsLanding);
                Assert.Equal(events % 4, step.Variant);
                Assert.InRange(step.PitchScale, 0.9f, 1.1f);
                Assert.InRange(step.VolumeOffsetDb, -5f, 2f);
                variants.Add(step.Variant);
                events++;
            }
        }

        float stride = HubFootstepTracker.StrideForSpeed(3.1f);
        int expected = (int)Math.Floor((3.1f * dt * 120) / stride);
        Assert.InRange(events, expected - 1, expected + 1);
        Assert.True(events >= 8, $"too few steps: {events}");
        Assert.Equal(0, variants[0]);
        Assert.Equal(1, variants[1]);

        // Медленный шаг тише и ниже по тону, бег — быстрее и громче.
        tracker.Reset();
        float walkDb = 0f;
        float sprintDb = 0f;
        float walkPitch = 0f;
        float sprintPitch = 0f;
        int walkSteps = 0;
        int sprintSteps = 0;
        for (int i = 0; i < 120; i++)
        {
            if (tracker.Update(dt, 1.0f, true, 0f, out HubFootstepEvent slow))
            {
                walkDb = slow.VolumeOffsetDb;
                walkPitch = slow.PitchScale;
                walkSteps++;
            }
        }

        tracker.Reset();
        for (int i = 0; i < 120; i++)
        {
            if (tracker.Update(dt, 5.0f, true, 0f, out HubFootstepEvent fast))
            {
                sprintDb = fast.VolumeOffsetDb;
                sprintPitch = fast.PitchScale;
                sprintSteps++;
            }
        }

        Assert.True(sprintSteps > walkSteps);
        Assert.True(sprintDb > walkDb);
        Assert.True(sprintPitch > walkPitch);
        Assert.True(HubFootstepTracker.StrideForSpeed(5.0f) > HubFootstepTracker.StrideForSpeed(1.0f));
        Assert.True(HubFootstepTracker.StrideForSpeed(float.NaN) >= HubFootstepTracker.MinStrideMeters);
    }

    [Fact]
    public void FootstepTracker_NoStepsInAir_AndSingleLandingThud()
    {
        var tracker = new HubFootstepTracker();
        Assert.False(tracker.Update(1f / 60f, 0.0f, true, 0f, out _));
        Assert.False(tracker.Update(1f / 60f, 0.2f, true, 0f, out _));
        Assert.False(tracker.Update(0f, 3.1f, true, 0f, out _));
        Assert.False(tracker.Update(float.NaN, 3.1f, true, 0f, out _));

        // В воздухе даже при «скорости» шагов нет.
        for (int i = 0; i < 30; i++)
        {
            Assert.False(tracker.Update(1f / 60f, 4.0f, grounded: false, verticalSpeedBeforeMove: 1.0f, out _));
        }

        // Приземление после падения: один «тук», затем обычные шаги.
        Assert.True(tracker.Update(1f / 60f, 2.0f, grounded: true, verticalSpeedBeforeMove: -3.5f, out HubFootstepEvent landing));
        Assert.True(landing.IsLanding);
        Assert.InRange(landing.PitchScale, 0.8f, 0.95f);
        Assert.True(landing.VolumeOffsetDb > 0f);
        Assert.False(tracker.Update(1f / 60f, 2.0f, true, 0f, out _)); // второго «тука» нет

        // Мягкое приземление без падения (вертикальная скорость мала) — без звука.
        tracker.Reset();
        Assert.False(tracker.Update(1f / 60f, 4.0f, false, 0f, out _));
        Assert.False(tracker.Update(1f / 60f, 0.0f, true, -0.4f, out _));

        // Reset обнуляет счётчик и накопленную дистанцию.
        tracker.Reset();
        Assert.Equal(0, tracker.StepCount);
        Assert.Equal(0f, tracker.PendingDistance);
        Assert.False(tracker.Update(1f / 60f, 6.0f, true, 0f, out _)); // 0.1 м < длина шага
        Assert.Equal(0, tracker.StepCount);
        Assert.InRange(tracker.PendingDistance, 0.09f, 0.11f);
    }

    [Fact]
    public void RoomAudio_ClassifiesTransitionsAndGateMotions()
    {
        Assert.True(HubRoomAudio.IsCorridor("corridor_bar"));
        Assert.False(HubRoomAudio.IsCorridor("bar"));
        Assert.False(HubRoomAudio.IsCorridor(""));
        Assert.False(HubRoomAudio.IsCorridor(null));

        Assert.Equal(HubDoorSoundKind.None, HubRoomAudio.ClassifyTransition("", "bar"));
        Assert.Equal(HubDoorSoundKind.None, HubRoomAudio.ClassifyTransition(null, "bar"));
        Assert.Equal(HubDoorSoundKind.None, HubRoomAudio.ClassifyTransition("bar", ""));
        Assert.Equal(HubDoorSoundKind.None, HubRoomAudio.ClassifyTransition("bar", "bar"));
        Assert.Equal(HubDoorSoundKind.DoorOpen, HubRoomAudio.ClassifyTransition("corridor_bar", "bar"));
        Assert.Equal(HubDoorSoundKind.DoorOpen, HubRoomAudio.ClassifyTransition("corridor_west", "mission_office"));
        Assert.Equal(HubDoorSoundKind.DoorClose, HubRoomAudio.ClassifyTransition("bar", "corridor_bar"));
        Assert.Equal(HubDoorSoundKind.DoorClose, HubRoomAudio.ClassifyTransition("gate_hall", "corridor_east"));
        Assert.Equal(HubDoorSoundKind.None, HubRoomAudio.ClassifyTransition("bar", "chapel"));
        Assert.Equal(HubDoorSoundKind.None, HubRoomAudio.ClassifyTransition("corridor_bar", "corridor_west"));

        Assert.Equal(HubDoorSoundKind.None, HubRoomAudio.GateMotionCue(false, false));
        Assert.Equal(HubDoorSoundKind.None, HubRoomAudio.GateMotionCue(true, true));
        Assert.Equal(HubDoorSoundKind.GateOpen, HubRoomAudio.GateMotionCue(false, true));
        Assert.Equal(HubDoorSoundKind.GateClose, HubRoomAudio.GateMotionCue(true, false));
    }

    [Fact]
    public void DoorAudioGate_ThrottlesAndResets()
    {
        var gate = new HubDoorAudioGate();
        Assert.Equal(HubDoorSoundKind.DoorOpen, gate.TryTransition("corridor_bar", "bar"));
        Assert.InRange(gate.CooldownSeconds, HubRoomAudio.MinCueIntervalSeconds - 0.001f, HubRoomAudio.MinCueIntervalSeconds + 0.001f);

        // Сразу после звука — тишина, даже для створок и посадки.
        Assert.Equal(HubDoorSoundKind.None, gate.TryTransition("bar", "corridor_bar"));
        Assert.Equal(HubDoorSoundKind.None, gate.TryGateMotion(false, true));
        Assert.Equal(HubDoorSoundKind.None, gate.TryCue(HubDoorSoundKind.GateClose));

        gate.Advance(0.5f);
        Assert.Equal(HubDoorSoundKind.None, gate.TryGateMotion(false, true));
        gate.Advance(0.45f);
        Assert.Equal(HubDoorSoundKind.GateOpen, gate.TryGateMotion(false, true));
        Assert.Equal(HubDoorSoundKind.None, gate.TryTransition("bar", "corridor_bar"));

        // Переход внутри одного типа зоны не занимает кулдаун.
        gate.Advance(2f);
        Assert.Equal(HubDoorSoundKind.None, gate.TryTransition("bar", "chapel"));
        Assert.Equal(0f, gate.CooldownSeconds);
        Assert.Equal(HubDoorSoundKind.GateClose, gate.TryCue(HubDoorSoundKind.GateClose));

        gate.Reset();
        Assert.Equal(0f, gate.CooldownSeconds);
        Assert.Equal(HubDoorSoundKind.DoorClose, gate.TryTransition("bar", "corridor_bar"));
        gate.Advance(float.NaN);
        gate.Advance(-1f);
        Assert.True(gate.CooldownSeconds > 0f);
    }
}
