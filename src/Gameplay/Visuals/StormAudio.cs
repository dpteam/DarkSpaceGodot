using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Atmosphere.Storms;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Utils.Logging;
using Godot;

namespace DarkSpace.Gameplay.Visuals;

/// <summary>
/// Проигрыватель процедурного грома в грозе на поверхности: отложенные раскаты (задержка по
/// расстоянию), HRTF-панорама по азимуту удара, шина <c>Combat</c> («Эффекты»).
/// </summary>
/// <remarks>
/// <para>
/// Сэмплы не импортируются: моно-буферы синтезирует <see cref="StormThunder"/> по варианту и
/// близости удара и кэширует лениво (до 6 буферов). Пространственность даёт
/// <see cref="HrtfSpatializer"/> (на LowSpec — <see cref="HrtfSettings.LowSpec"/>), поэтому удар
/// слева слышен левым ухом, а дальний раскат тише и глуше. В headless или при выключенном звуке
/// плееры не создаются, вызовы — no-op.
/// </para>
/// <para>
/// Задержка раската считается в ядре (<see cref="LightningStrike.ThunderDelaySeconds"/>), здесь
/// только очередь «сыграть, когда модельное время дойдёт до <c>DueTime</c>».
/// </para>
/// </remarks>
public partial class StormAudio : Node
{
    private const string EffectsBus = "Combat";
    private const string FallbackBus = "Master";
    private const int VoiceCount = 3;
    private const double RefDistanceMeters = 60.0;
    private const float MaxNearDistanceMeters = 700.0f;

    private readonly record struct PendingThunder(double DueTime, LightningStrike Strike);

    private readonly AudioStreamPlayer?[] _players = new AudioStreamPlayer?[VoiceCount];
    private readonly Dictionary<(int Variant, int NearClass), PcmBuffer> _buffers = new();
    private readonly List<PendingThunder> _pending = new();
    private HrtfSpatializer _hrtf = new(HrtfSettings.Headphones);
    private bool _enabled;
    private bool _lowSpec;
    private string _bus = FallbackBus;
    private int _voiceIndex;
    private int _played;

    /// <summary>Есть ли звук грома в этой сессии (в headless — <see langword="false"/>).</summary>
    public bool Enabled => _enabled;

    /// <summary>Сколько моно-буферов грома уже синтезировано (для логов/QA).</summary>
    public int BakedCount => _buffers.Count;

    /// <summary>Сколько раскатов реально запущено (для QA).</summary>
    public int PlayedCount => _played;

    /// <summary>Задаёт качественный тир до входа в дерево (LowSpec — короткие буферы и мягкий HRTF).</summary>
    /// <param name="lowSpec">Щадящий режим.</param>
    public void Configure(bool lowSpec)
    {
        _lowSpec = lowSpec;
        _hrtf = new HrtfSpatializer(lowSpec ? HrtfSettings.LowSpec : HrtfSettings.Headphones);
    }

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
        for (int i = 0; i < VoiceCount; i++)
        {
            var player = new AudioStreamPlayer
            {
                Name = $"StormThunderVoice{i}",
                Bus = _bus,
                VolumeDb = 0.0f,
                PitchScale = 1.0f,
            };
            AddChild(player);
            _players[i] = player;
        }
    }

    /// <summary>Ставит раскат грома в очередь на момент <paramref name="dueTime"/>.</summary>
    /// <param name="strike">Удар, породивший гром.</param>
    /// <param name="dueTime">Модельное время, когда гром должен прозвучать, секунды.</param>
    public void Schedule(in LightningStrike strike, double dueTime)
    {
        if (!_enabled || !double.IsFinite(dueTime))
        {
            return;
        }

        _pending.Add(new PendingThunder(dueTime, strike));
        if (_pending.Count > 16)
        {
            _pending.RemoveAt(0);
        }
    }

    /// <summary>Проигрывает все раскаты, срок которых наступил к <paramref name="simTime"/>.</summary>
    /// <param name="simTime">Текущее модельное время, секунды.</param>
    public void Advance(double simTime)
    {
        if (!_enabled || _pending.Count == 0)
        {
            return;
        }

        for (int i = _pending.Count - 1; i >= 0; i--)
        {
            PendingThunder item = _pending[i];
            if (item.DueTime > simTime)
            {
                continue;
            }

            _pending.RemoveAt(i);
            // Пропущенные из-за паузы раскаты старше 4 с не играем (не «догоняем» пачкой).
            if (simTime - item.DueTime <= 4.0)
            {
                Play(item.Strike);
            }
        }
    }

    /// <summary>Глушит все голоса и очищает очередь (выход с площадки, пауза, сводка).</summary>
    public void StopAll()
    {
        _pending.Clear();
        if (!_enabled)
        {
            return;
        }

        for (int i = 0; i < _players.Length; i++)
        {
            _players[i]?.Stop();
        }
    }

    private void Play(in LightningStrike strike)
    {
        if (_players.Length == 0)
        {
            return;
        }

        int variant = (int)(strike.JitterSeed % (ulong)(_lowSpec ? 2 : StormThunder.VariantCount));
        float near01 = Mathf.Clamp(1.0f - ((float)strike.DistanceMeters / MaxNearDistanceMeters), 0.0f, 1.0f);
        int nearClass = near01 >= 0.66f ? 2 : near01 >= 0.33f ? 1 : 0;
        PcmBuffer mono = RenderMono(variant, nearClass, near01, (float)strike.Intensity01);
        float elevation = (float)Math.Atan2(Math.Max(0.0, strike.CloudBaseMeters * 0.5), Math.Max(1.0, strike.DistanceMeters));
        PcmBuffer stereo = _hrtf.Spatialize(
            mono,
            (float)strike.AzimuthRad,
            elevation,
            (float)Math.Max(strike.DistanceMeters, 1.0) + 30.0f,
            (float)RefDistanceMeters);
        AudioStreamPlayer? player = _players[_voiceIndex % VoiceCount];
        _voiceIndex++;
        if (player is null)
        {
            return;
        }

        player.Stop();
        player.Stream = CreateStream(stereo);
        player.Bus = _bus;
        player.VolumeDb = -9.0f + (6.0f * Mathf.Clamp((float)strike.Intensity01, 0.0f, 1.0f)) + (_lowSpec ? -2.0f : 0.0f);
        player.PitchScale = 0.9f + (0.2f * near01);
        player.Play();
        _played++;
    }

    private PcmBuffer RenderMono(int variant, int nearClass, float near01, float intensity01)
    {
        (int, int) key = (variant, nearClass);
        if (_buffers.TryGetValue(key, out PcmBuffer? cached))
        {
            return cached;
        }

        PcmBuffer buffer = StormThunder.Render(variant, near01, intensity01, _lowSpec);
        _buffers[key] = buffer;
        if (_buffers.Count == 1)
        {
            Log.Info("StormAudio", $"гром синтезирован: {buffer.Frames} кадров, {buffer.SampleRate} Гц, шина {_bus}, LowSpec {_lowSpec}.");
        }

        return buffer;
    }

    private static AudioStreamWav CreateStream(PcmBuffer buffer) => new()
    {
        Format = AudioStreamWav.FormatEnum.Format16Bits,
        MixRate = buffer.SampleRate,
        Stereo = buffer.IsStereo,
        Data = PcmEncoder.Encode16Le(buffer),
    };
}