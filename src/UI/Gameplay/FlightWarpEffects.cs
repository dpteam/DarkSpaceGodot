using System;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Utils;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Полноэкранные визуальные эффекты «Каскадёра» поверх 3D-вида и под HUD: фиолетовый тинт и
/// виньетка на зарядке, радиальные полосы и вспышки на стадиях транзита, белая вспышка при
/// переходе стадий. Рисуется процедурно в <see cref="_Draw"/> без шейдеров и текстур.
/// </summary>
/// <remarks>
/// <para>
/// Контрол живёт первым ребёнком полётного <c>CanvasLayer</c> «Hud» (слой 1), поэтому эффект
/// рисуется поверх 3D-сцены, но под прицелом/панелями HUD; он не перекрывает оверлей посадки
/// (слой 0, непрозрачный только в посадке, когда «Каскадёр» недоступен), <c>WarpOverlay</c> (90)
/// и <c>Ps1Overlay</c> (100). При обычном импульсе/суперкруизе и в кулдауне ничего не рисует.
/// </para>
/// <para>
/// Состояние задаётся раз в кадр через <see cref="UpdateEffect"/>(снимок, delta); при смене фазы
/// «Каскадёра» на стадию транзита запускается короткая белая вспышка. Никаких правил симуляции
/// здесь нет — только чтение <see cref="SimulationSnapshot.CascadeDrive"/>.
/// </para>
/// </remarks>
public partial class FlightWarpEffects : Control
{
    private const int StreakCount = 22;
    private const float FlashDecayPerSecond = 4.5f;

    private static readonly Color ChargeTint = new(0.42f, 0.22f, 0.85f);
    private static readonly Color TransitTint = new(0.70f, 0.88f, 1.0f);
    private static readonly Color StreakColor = new(0.92f, 0.96f, 1.0f);

    private readonly float[] _angles = new float[StreakCount];
    private readonly float[] _offsets = new float[StreakCount];
    private readonly float[] _speeds = new float[StreakCount];
    private readonly float[] _lengths = new float[StreakCount];

    private SimulationSnapshot? _snapshot;
    private CascadeDrivePhase _previousPhase = CascadeDrivePhase.Idle;
    private float _time;
    private float _flash;

    /// <summary>Текущая сила белой вспышки (0..1) — для отладки/проверки.</summary>
    public float FlashStrength => _flash;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var rng = new DeterministicRandom(0x57415046UL, 0xEFF3C7UL);
        for (int i = 0; i < StreakCount; i++)
        {
            _angles[i] = rng.NextFloat(0.0f, Mathf.Tau);
            _offsets[i] = rng.NextFloat(0.0f, 1.0f);
            _speeds[i] = rng.NextFloat(0.55f, 1.45f);
            _lengths[i] = rng.NextFloat(24.0f, 84.0f);
        }
    }

    /// <summary>
    /// Обновляет состояние эффекта на кадр: копит время, гасит вспышку и ловит переход фазы
    /// «Каскадёра» на стадию транзита.
    /// </summary>
    /// <param name="snapshot">Текущий дискретный снимок симуляции (или <see langword="null"/>).</param>
    /// <param name="delta">Длительность кадра, секунды.</param>
    public void UpdateEffect(SimulationSnapshot? snapshot, double delta)
    {
        float dt = (float)Math.Clamp(delta, 0.0, 0.1);
        _time += dt;
        _flash = Mathf.Max(0.0f, _flash - (dt * FlashDecayPerSecond));
        _snapshot = snapshot;
        if (snapshot is null)
        {
            _previousPhase = CascadeDrivePhase.Idle;
            return;
        }

        CascadeDrivePhase phase = snapshot.CascadeDrive.Phase;
        if (phase != _previousPhase)
        {
            if (phase is CascadeDrivePhase.Stage1 or CascadeDrivePhase.Stage2 or CascadeDrivePhase.Stage3)
            {
                _flash = Mathf.Max(_flash, 0.85f);
            }
            else if (phase == CascadeDrivePhase.Charging)
            {
                _flash = Mathf.Max(_flash, 0.12f);
            }

            _previousPhase = phase;
        }

        if (Visible)
        {
            QueueRedraw();
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        SimulationSnapshot? snapshot = _snapshot;
        if (snapshot is null)
        {
            return;
        }

        CascadeDriveSnapshot cascade = snapshot.CascadeDrive;
        CascadeDrivePhase phase = cascade.Phase;
        bool charging = phase == CascadeDrivePhase.Charging;
        bool transiting = phase is CascadeDrivePhase.Stage1 or CascadeDrivePhase.Stage2 or CascadeDrivePhase.Stage3;
        if (!charging && !transiting && _flash <= 0.004f)
        {
            return;
        }

        // В посадке/взлёте эффект не рисуем, чтобы не перекрывать оверлей полосы L.
        if (snapshot.Landing.Phase != LandingPhase.None)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1.0f || size.Y < 1.0f)
        {
            size = new Vector2(640.0f, 480.0f);
        }

        float scale = Mathf.Min(size.X / 640.0f, size.Y / 480.0f);
        if (scale <= 0.0001f)
        {
            return;
        }

        Vector2 offset = new(
            Mathf.Round((size.X - (640.0f * scale)) * 0.5f),
            Mathf.Round((size.Y - (480.0f * scale)) * 0.5f));
        DrawSetTransform(offset, 0.0f, new Vector2(scale, scale));
        var full = new Rect2(0.0f, 0.0f, 640.0f, 480.0f);
        var center = new Vector2(320.0f, 240.0f);

        if (charging)
        {
            float progress = (float)Math.Clamp(cascade.ChargeProgress, 0.0, 1.0);
            float pulse = 0.5f + (0.5f * Mathf.Sin(_time * 11.0f));
            float tintAlpha = 0.045f + (0.11f * progress) + (0.02f * pulse * progress);
            DrawRect(full, WithAlpha(ChargeTint, tintAlpha));
            DrawVignette(new Color(0.18f, 0.08f, 0.42f), 0.22f + (0.28f * progress));
            float streakAlpha = 0.07f + (0.20f * progress) + (0.06f * pulse);
            DrawStreaks(center, streakAlpha, 0.35f + (0.55f * progress), 0.15f + (0.25f * progress), new Color(0.78f, 0.62f, 1.0f));
        }
        else if (transiting)
        {
            float stageProgress = (float)Math.Clamp(cascade.StageProgress, 0.0, 1.0);
            float tintAlpha = 0.14f + (0.16f * stageProgress);
            DrawRect(full, WithAlpha(TransitTint, tintAlpha));
            DrawVignette(new Color(0.10f, 0.22f, 0.45f), 0.40f);
            DrawStreaks(center, 0.42f + (0.28f * stageProgress), 1.0f, 0.85f, StreakColor);
        }

        if (_flash > 0.004f)
        {
            float alpha = Mathf.Clamp(_flash, 0.0f, 1.0f);
            DrawRect(full, new Color(0.96f, 0.98f, 1.0f, alpha));
        }
    }

    private void DrawStreaks(Vector2 center, float alpha, float speedScale, float lengthScale, Color color)
    {
        float a = Mathf.Clamp(alpha, 0.0f, 1.0f);
        for (int i = 0; i < StreakCount; i++)
        {
            float angle = _angles[i];
            var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float t = Mathf.PosMod((_time * _speeds[i] * speedScale) + _offsets[i], 1.0f);
            float near = 26.0f + (t * t * 420.0f);
            float far = near + (_lengths[i] * lengthScale * (0.35f + (0.65f * t)));
            Vector2 p1 = center + (dir * near);
            Vector2 p2 = center + (dir * far);
            DrawLine(p1, p2, WithAlpha(color, a * 0.55f), 1.0f);
            DrawLine(p1, p2, WithAlpha(color, a * 0.25f), 2.0f);
        }
    }

    private void DrawVignette(Color color, float alpha)
    {
        // Виньетка из полупрозрачных полос у краёв экрана (без шейдеров и градиентных текстур).
        const int bands = 7;
        float step = 18.0f;
        for (int i = 0; i < bands; i++)
        {
            float a = alpha * (float)(bands - i) / (bands * 2.0f);
            float d = i * step;
            DrawRect(new Rect2(0.0f, d, 640.0f, step), WithAlpha(color, a));
            DrawRect(new Rect2(0.0f, 480.0f - d - step, 640.0f, step), WithAlpha(color, a));
            DrawRect(new Rect2(d, 0.0f, step, 480.0f), WithAlpha(color, a));
            DrawRect(new Rect2(640.0f - d - step, 0.0f, step, 480.0f), WithAlpha(color, a));
        }
    }

    private static Color WithAlpha(Color color, float alpha)
        => new(color.R, color.G, color.B, Mathf.Clamp(alpha, 0.0f, 1.0f));
}
