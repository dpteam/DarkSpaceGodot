using System;
using DarkSpace.Core.Npc.Sleep;
using Godot;

namespace DarkSpace.Gameplay.Audio;

/// <summary>Событие подтверждённого крика (с микрофона или fallback-кнопкой).</summary>
/// <param name="Peak01">Пиковая громкость 0…1.</param>
/// <param name="DurationSeconds">Длительность крика, секунды.</param>
/// <param name="FromMicrophone">Источник: <see langword="true"/> — захват микрофона, <see langword="false"/> — кнопка «Крик».</param>
public readonly record struct MicrophoneShoutEvent(float Peak01, float DurationSeconds, bool FromMicrophone);

/// <summary>
/// Опциональный захват микрофона для модуля сна NPC (Godot-адаптер поверх чистого
/// <see cref="MicrophoneShoutDetector"/>).
/// </summary>
/// <remarks>
/// <para>
/// Использует реальные API Godot 4.7.1: <see cref="AudioStreamMicrophone"/> +
/// <see cref="AudioEffectCapture"/> на отдельной шине <see cref="CaptureBusName"/> и
/// <see cref="AudioServer.GetInputDeviceList"/>/<see cref="AudioServer.SetInputDeviceActive"/>.
/// Захват включается только при <see cref="NpcSleepSettings.MicrophoneEnabled"/> (opt-in).
/// </para>
/// <para>
/// В headless, без устройства ввода, при выключенном <c>audio/driver/enable_input</c> или
/// любой ошибке компонент тихо деградирует: <see cref="CaptureAvailable"/> = false,
/// <see cref="DegradedReason"/> содержит причину, исключений и спама в лог нет. В этом случае
/// работает fallback-кнопка «Крик» (<see cref="TriggerFallbackShout"/>).
/// </para>
/// <para>
/// Сырой звук никуда не пишется и не передаётся: из буфера считается только RMS-уровень
/// за кадр и сразу отбрасывается. Шина захвата уведена в −80 дБ, чтобы не было обратной связи.
/// </para>
/// </remarks>
public partial class MicrophoneShoutInput : Node
{
    /// <summary>Имя отдельной шины захвата микрофона.</summary>
    public const string CaptureBusName = "NpcSleepMicCapture";

    /// <summary>Максимум кадров, читаемых из буфера за один опрос (анти-хич).</summary>
    public const int MaxFramesPerPoll = 4096;

    /// <summary>Минимальный шаг времени для детектора, секунды.</summary>
    public const double MinFrameSeconds = 0.005;

    private const float SilentBusDb = -80.0f;

    private readonly MicrophoneShoutDetector _detector = new(null, enabled: false);
    private AudioStreamPlayer? _player;
    private AudioEffectCapture? _capture;
    private int _busIndex = -1;
    private int _effectIndex = -1;
    private bool _busOwned;
    private bool _inputActivated;
    private bool _captureTried;
    private string _device = "Default";
    private int _lastShoutCount;

    /// <summary>Удалось ли запустить захват микрофона.</summary>
    public bool CaptureAvailable { get; private set; }

    /// <summary>Причина деградации (пусто, если захват доступен или ещё не пробовали).</summary>
    public string DegradedReason { get; private set; } = string.Empty;

    /// <summary>Включён ли микрофон в настройках.</summary>
    public bool MicrophoneEnabled => _detector.Enabled;

    /// <summary>Чистый детектор крика (для тестов/UI).</summary>
    public MicrophoneShoutDetector Detector => _detector;

    /// <summary>Событие подтверждённого крика (микрофон или fallback).</summary>
    public event Action<MicrophoneShoutEvent>? ShoutDetected;

    /// <summary>Применяет настройки: вкл/выкл, устройство и пороги; запускает или останавливает захват.</summary>
    /// <param name="settings">Настройки сна NPC.</param>
    public void Configure(NpcSleepSettings? settings)
    {
        _detector.ApplySettings(settings);
        _device = string.IsNullOrWhiteSpace(settings?.MicrophoneDevice) ? "Default" : settings!.MicrophoneDevice.Trim();
        _lastShoutCount = _detector.DetectionCount;
        if (!_detector.Enabled)
        {
            ReleaseCapture();
            DegradedReason = "микрофон выключен в настройках";
            return;
        }

        if (!_captureTried || !CaptureAvailable)
        {
            TryStartCapture();
        }
    }

    /// <summary>Пытается запустить захват (если микрофон включён); при ошибке тихо деградирует.</summary>
    /// <returns><see langword="true"/>, если захват активен.</returns>
    public bool TryStartCapture()
    {
        _captureTried = true;
        if (!_detector.Enabled)
        {
            DegradedReason = "микрофон выключен в настройках";
            return false;
        }

        if (CaptureAvailable)
        {
            return true;
        }

        if (OS.HasFeature("headless"))
        {
            DegradedReason = "headless-режим: захват микрофона отключён";
            return false;
        }

        if (!IsInsideTree())
        {
            DegradedReason = "компонент ещё не в дереве сцены";
            return false;
        }

        try
        {
            if (!ProjectSettings.GetSetting("audio/driver/enable_input", false).AsBool())
            {
                DegradedReason = "audio/driver/enable_input выключен в настройках проекта";
                return false;
            }

            string[]? devices = AudioServer.GetInputDeviceList();
            if (devices is null || devices.Length == 0)
            {
                DegradedReason = "устройства ввода не найдены";
                return false;
            }

            if (!string.Equals(_device, "Default", StringComparison.OrdinalIgnoreCase))
            {
                bool found = false;
                for (int i = 0; i < devices.Length; i++)
                {
                    if (string.Equals(devices[i], _device, StringComparison.OrdinalIgnoreCase))
                    {
                        found = true;
                        break;
                    }
                }

                if (found)
                {
                    AudioServer.InputDevice = _device;
                }
            }

            _busIndex = AudioServer.GetBusIndex(CaptureBusName);
            if (_busIndex < 0)
            {
                AudioServer.AddBus(AudioServer.BusCount);
                _busIndex = AudioServer.BusCount - 1;
                AudioServer.SetBusName(_busIndex, CaptureBusName);
                _busOwned = true;
            }

            // Шина не должна звучать в колонках (иначе микрофон даст обратную связь).
            AudioServer.SetBusVolumeDb(_busIndex, SilentBusDb);
            AudioServer.SetBusMute(_busIndex, false);

            _capture = new AudioEffectCapture { BufferLength = 0.25f };
            AudioServer.AddBusEffect(_busIndex, _capture, 0);
            _effectIndex = 0;

            _player = new AudioStreamPlayer
            {
                Name = "NpcSleepMicPlayer",
                Stream = new AudioStreamMicrophone(),
                Bus = CaptureBusName,
            };
            AddChild(_player);
            _player.Play();

            Error error = AudioServer.SetInputDeviceActive(true);
            if (error != Error.Ok)
            {
                DegradedReason = $"не удалось включить аудиовход ({error})";
                ReleaseCapture();
                return false;
            }

            _inputActivated = true;
            _capture.ClearBuffer();
            CaptureAvailable = true;
            DegradedReason = string.Empty;
            return true;
        }
        catch (Exception ex)
        {
            DegradedReason = $"ошибка захвата: {ex.GetType().Name}";
            ReleaseCapture();
            return false;
        }
    }

    /// <summary>Останавливает захват и освобождает шину/эффект/плеер (безопасно вызывать повторно).</summary>
    public void ReleaseCapture()
    {
        CaptureAvailable = false;
        try
        {
            if (_inputActivated)
            {
                AudioServer.SetInputDeviceActive(false);
                _inputActivated = false;
            }

            if (_player is not null && IsInstanceValid(_player))
            {
                _player.Stop();
                _player.QueueFree();
            }

            _player = null;
            if (_busIndex >= 0 && _effectIndex >= 0)
            {
                AudioServer.RemoveBusEffect(_busIndex, _effectIndex);
            }

            _effectIndex = -1;
            if (_busOwned && _busIndex >= 0 && _busIndex < AudioServer.BusCount)
            {
                AudioServer.RemoveBus(_busIndex);
            }

            _busOwned = false;
            _busIndex = -1;
        }
        catch (Exception)
        {
            // Тихая деградация: при выходе из дерева/смене аудиодрайвера шина может уже не существовать.
        }

        _capture = null;
    }

    /// <summary>Запускает калибровку фонового шума (если захват идёт — очищает буфер).</summary>
    public void BeginCalibration()
    {
        _detector.BeginCalibration();
        if (CaptureAvailable && _capture is not null)
        {
            try
            {
                _capture.ClearBuffer();
            }
            catch (Exception)
            {
                // Игнорируем: буфер мог быть уже освобождён.
            }
        }
    }

    /// <summary>Симулирует «крик» кнопкой/клавишей без микрофона и поднимает <see cref="ShoutDetected"/>.</summary>
    /// <returns>Сигнал для передачи в <see cref="WakeRequest"/>.</returns>
    public MicrophoneShoutEvent TriggerFallbackShout()
    {
        _detector.TriggerFallbackShout();
        (float peak, float duration) = MicrophoneShoutDetector.FallbackShout(_detector.Thresholds);
        var result = new MicrophoneShoutEvent(peak, duration, FromMicrophone: false);
        ShoutDetected?.Invoke(result);
        return result;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!CaptureAvailable || _capture is null || !_detector.Enabled)
        {
            return;
        }

        try
        {
            int available = _capture.GetFramesAvailable();
            if (available <= 0)
            {
                return;
            }

            int frames = Math.Min(available, MaxFramesPerPoll);
            Vector2[] buffer = _capture.GetBuffer(frames);
            if (buffer is null || buffer.Length == 0)
            {
                return;
            }

            double sum = 0.0;
            for (int i = 0; i < buffer.Length; i++)
            {
                double mono = (buffer[i].X + buffer[i].Y) * 0.5;
                sum += mono * mono;
            }

            double rms = Math.Sqrt(sum / buffer.Length);
            float level = (float)Math.Clamp(rms, 0.0, 1.0);
            double rate = Math.Max(1, AudioServer.GetInputMixRate());
            double frameSeconds = Math.Clamp(buffer.Length / rate, MinFrameSeconds, 0.1);
            if (delta > 0.0 && delta < frameSeconds)
            {
                frameSeconds = Math.Max(MinFrameSeconds, delta);
            }

            ShoutDetectorStatus status = _detector.FeedLevel(level, frameSeconds);
            if (status == ShoutDetectorStatus.Detected && _detector.DetectionCount > _lastShoutCount)
            {
                _lastShoutCount = _detector.DetectionCount;
                ShoutDetected?.Invoke(new MicrophoneShoutEvent(_detector.LastPeak01, _detector.LastDetectedDurationSeconds, FromMicrophone: true));
            }
        }
        catch (Exception)
        {
            // Ошибка чтения буфера/смены устройства — тихо деградируем до fallback-кнопки.
            DegradedReason = "ошибка чтения буфера микрофона";
            ReleaseCapture();
        }
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        ReleaseCapture();
    }
}
