using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Surface;
using DarkSpace.Core.Utils.Logging;
using Godot;

namespace DarkSpace.Gameplay.Visuals;

/// <summary>
/// Проигрыватель процедурных шагов и дыхания в прогулке по поверхности планеты.
/// </summary>
/// <remarks>
/// <para>
/// Живёт внутри <c>SurfaceWorldView</c> рядом со сценой участка. Сэмплы не импортируются: звук
/// синтезируется <see cref="SurfaceFootstepSynth"/> по типу грунта и номеру варианта и бейкается
/// лениво (один <see cref="AudioStreamWav"/> на пару «грунт + вариант»). Внешних ассетов нет.
/// </para>
/// <para>
/// Шаги идут на шину <c>Combat</c> (группа «Эффекты»), поэтому громкость и Mute уважаются
/// настройками звука; в headless или при отключённом звуке (<see cref="AudioDirector.IsAvailable"/>)
/// плееры не создаются вовсе и вызовы становятся no-op. Низкие требования к CPU: буферы по
/// 0.06–0.22 с и пул из четырёх голосов.
/// </para>
/// </remarks>
public partial class SurfaceFootstepAudio : Node
{
    private const string EffectsBus = "Combat";
    private const string FallbackBus = "Master";
    private const int PlayerCount = 4;

    private readonly AudioStreamPlayer?[] _players = new AudioStreamPlayer?[PlayerCount];
    private readonly Dictionary<(SurfaceGroundKind Ground, int Variant), AudioStreamWav> _stepStreams = new();
    private readonly HashSet<SurfaceGroundKind> _loggedGrounds = new();
    private readonly AudioStreamWav?[] _breathStreams = new AudioStreamWav?[SurfaceFootstepSynth.BreathVariantCount];
    private int _playerIndex;
    private int _breathVariant;
    private bool _enabled;
    private string _bus = FallbackBus;

    /// <summary>Есть ли звук шагов в этой сессии (в headless — <see langword="false"/>).</summary>
    public bool Enabled => _enabled;

    /// <summary>Сколько буферов шагов уже синтезировано (для логов/QA).</summary>
    public int BakedStepCount => _stepStreams.Count;

    /// <inheritdoc />
    public override void _Ready()
    {
        _enabled = AudioDirector.Instance is { IsAvailable: true }
            && !string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);
        if (!_enabled)
        {
            return;
        }

        _bus = AudioServer.GetBusIndex(EffectsBus) >= 0 ? EffectsBus : FallbackBus;
        for (int i = 0; i < PlayerCount; i++)
        {
            var player = new AudioStreamPlayer
            {
                Name = $"SurfaceStepVoice{i}",
                Bus = _bus,
                VolumeDb = 0.0f,
                PitchScale = 1.0f,
            };
            AddChild(player);
            _players[i] = player;
        }

        Log.Info("SurfaceFootstepAudio", $"шаги поверхности готовы: шина {_bus}, голосов {PlayerCount}.");
    }

    /// <summary>Проигрывает шаг/приземление по типу грунта.</summary>
    /// <param name="step">Событие шага из <see cref="SurfaceFootstepTracker"/>.</param>
    public void PlayStep(in SurfaceStepEvent step)
    {
        if (!_enabled)
        {
            return;
        }

        AudioStreamWav? stream = StepStream(step.Ground, step.Variant);
        Play(stream, step.VolumeOffsetDb, step.PitchScale);
    }

    /// <summary>Проигрывает короткий вдох уставшего скафандра.</summary>
    /// <param name="intensity">Тяжесть дыхания 0..1.</param>
    public void PlayBreath(float intensity)
    {
        if (!_enabled)
        {
            return;
        }

        int variant = _breathVariant % SurfaceFootstepSynth.BreathVariantCount;
        _breathVariant++;
        AudioStreamWav? stream = _breathStreams[variant];
        if (stream is null)
        {
            stream = CreateStream(SurfaceFootstepSynth.RenderBreath(variant, intensity));
            _breathStreams[variant] = stream;
        }

        Play(stream, -14.0f + (6.0f * Mathf.Clamp(intensity, 0.0f, 1.0f)), 1.0f + (0.08f * Mathf.Clamp(intensity, 0.0f, 1.0f)));
    }

    /// <summary>Глушит все голоса (выход из прогулки, пауза, сводка).</summary>
    public void StopAll()
    {
        if (!_enabled)
        {
            return;
        }

        for (int i = 0; i < _players.Length; i++)
        {
            _players[i]?.Stop();
        }
    }

    private AudioStreamWav? StepStream(SurfaceGroundKind ground, int variant)
    {
        int v = variant % SurfaceFootstepSynth.VariantCount;
        if (v < 0)
        {
            v += SurfaceFootstepSynth.VariantCount;
        }

        if (_stepStreams.TryGetValue((ground, v), out AudioStreamWav? cached))
        {
            return cached;
        }

        AudioStreamWav stream = CreateStream(SurfaceFootstepSynth.RenderStep(ground, v));
        _stepStreams[(ground, v)] = stream;
        if (_stepStreams.Count == 1 || !_loggedGrounds.Contains(ground))
        {
            _loggedGrounds.Add(ground);
            Log.Info("SurfaceFootstepAudio", $"Шаг по грунту «{ground}» синтезирован (вариант {v}, буферов {_stepStreams.Count}).");
        }

        return stream;
    }

    private void Play(AudioStreamWav? stream, float volumeDb, float pitchScale)
    {
        if (stream is null || _players.Length == 0)
        {
            return;
        }

        AudioStreamPlayer? player = _players[_playerIndex % PlayerCount];
        _playerIndex++;
        if (player is null)
        {
            return;
        }

        player.Stop();
        player.Stream = stream;
        player.Bus = _bus;
        player.VolumeDb = float.IsFinite(volumeDb) ? volumeDb : 0.0f;
        player.PitchScale = Mathf.Clamp(pitchScale, 0.25f, 4.0f);
        player.Play();
    }

    private static AudioStreamWav CreateStream(PcmBuffer buffer)
    {
        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = buffer.SampleRate,
            Stereo = buffer.IsStereo,
            Data = PcmEncoder.Encode16Le(buffer),
        };
    }
}