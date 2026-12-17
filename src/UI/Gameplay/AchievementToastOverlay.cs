using System;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Rewards;
using DarkSpace.Core.UI;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// PS1-оверлей тостов достижений: рисует «ДОСТИЖЕНИЕ: …» поверх полёта, хаба или меню,
/// показывает награду и иконку-глиф, сам обслуживает очередь и дебаунс сохранения.
/// </summary>
/// <remarks>
/// Ввод не перехватывает (<see cref="Control.MouseFilterEnum.Ignore"/>), внешних ассетов нет.
/// Тосты идут по одному с плавным появлением/исчезновением; одинаковые открытия не дублируются
/// очередью <see cref="Achievements"/>. Пока оверлей в дереве, он вызывает <see cref="Achievements.Tick"/>,
/// а при выходе из дерева сохраняет несохранённые изменения.
/// </remarks>
public partial class AchievementToastOverlay : Control
{
    private const float ToastSeconds = 4.2f;
    private const float FadeInSeconds = 0.22f;
    private const float FadeOutSeconds = 0.45f;
    private const float SlideInset = 4f;
    private const int TitleFontSize = 10;
    private const int RewardFontSize = 8;
    private const int GlyphFontSize = 18;
    private static readonly HudRect ToastZone = HudLayoutZones.TopToast;

    private static readonly Color PanelBg = new(0.012f, 0.017f, 0.032f, 0.94f);
    private static readonly Color TextMain = new(0.92f, 0.96f, 1f);

    private AchievementDefinition? _current;
    private float _elapsed;
    private float _idle;
    private bool _suppressed;

    /// <summary>
    /// Временно не рисовать тосты поверх открытой панели (путеводитель, достижения, настройки,
    /// слоты, пауза). Очередь и таймер текущего тоста замирают и продолжаются после закрытия.
    /// </summary>
    public bool Suppressed
    {
        get => _suppressed;
        set
        {
            if (_suppressed == value)
            {
                return;
            }

            _suppressed = value;
            QueueRedraw();
        }
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ZIndex = 90;
        SetProcess(true);
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        Achievements.Tick(delta);
        if (_suppressed)
        {
            // Панель важнее тоста: очередь и текущий тост ждут её закрытия, а не истекают под ней.
            return;
        }

        float dt = (float)Math.Clamp(delta, 0.0, 0.1);
        if (_current is null)
        {
            // Небольшая пауза между тостами, чтобы очередь не мигала без остановки.
            _idle += dt;
            if (_idle >= 0.25f && Achievements.TryDequeueToast(out AchievementDefinition? next) && next is not null)
            {
                _current = next;
                _elapsed = 0f;
                _idle = 0f;
                AudioDirector.PlayUi(UiCue.Confirm, -3f);
                QueueRedraw();
            }

            return;
        }

        _elapsed += dt;
        if (_elapsed >= ToastSeconds)
        {
            _current = null;
            _elapsed = 0f;
            _idle = 0f;
        }

        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        Achievements.SaveNowIfDirty();
        base._ExitTree();
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (_suppressed || _current is null)
        {
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        float alpha = Mathf.Clamp(_elapsed / FadeInSeconds, 0f, 1f)
            * Mathf.Clamp((ToastSeconds - _elapsed) / FadeOutSeconds, 0f, 1f);
        if (alpha <= 0.01f)
        {
            return;
        }

        Vector2 viewport = Size;
        if (viewport.X < 1f || viewport.Y < 1f)
        {
            viewport = new Vector2(640f, 480f);
        }

        // Тост занимает только верхнюю центральную зону 640×480 (между статусом и целью);
        // на других разрешениях letterbox-преобразование сохраняет раскладку.
        HudViewportTransform transform = HudLayoutModel.ComputeTransform(viewport.X, viewport.Y);
        if (transform.Scale <= 0.0001f)
        {
            return;
        }

        DrawSetTransform(
            new Vector2(transform.OffsetX, transform.OffsetY),
            0f,
            new Vector2(transform.Scale, transform.Scale));

        float width = ToastZone.Width;
        float height = ToastZone.Height - SlideInset;
        float x = ToastZone.X;
        float y = ToastZone.Y + ((1f - alpha) * SlideInset);
        var panel = new Rect2(x, y, width, height);
        Color tierColor = TierColor(_current.Tier);
        DrawRect(panel, new Color(PanelBg.R, PanelBg.G, PanelBg.B, PanelBg.A * alpha));
        DrawRect(panel, new Color(tierColor.R, tierColor.G, tierColor.B, alpha), false, 2f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(3f, 3f), panel.Size - new Vector2(6f, 6f)),
            new Color(0.2f, 0.32f, 0.42f, 0.7f * alpha),
            false,
            1f);

        const float glyphSize = 28f;
        var glyphBox = new Rect2(panel.Position.X + 6f, panel.Position.Y + ((height - glyphSize) * 0.5f), glyphSize, glyphSize);
        DrawRect(glyphBox, new Color(0.03f, 0.05f, 0.08f, 0.95f * alpha));
        DrawRect(glyphBox, new Color(tierColor.R, tierColor.G, tierColor.B, 0.9f * alpha), false, 1f);
        DrawString(
            font,
            new Vector2(glyphBox.Position.X, glyphBox.Position.Y + 20f),
            _current.Glyph,
            HorizontalAlignment.Center,
            glyphBox.Size.X,
            GlyphFontSize,
            new Color(tierColor.R, tierColor.G, tierColor.B, alpha));

        string title = AchievementText.FormatToastTitle(_current);
        DrawString(
            font,
            new Vector2(panel.Position.X + 42f, panel.Position.Y + 17f),
            RunUiFormat.FitSingleLine(font, title, width - 50f, TitleFontSize),
            HorizontalAlignment.Left,
            -1f,
            TitleFontSize,
            new Color(0.49f, 0.99f, 0f, alpha));

        string reward = $"{AchievementText.FormatToastReward(_current)} · {AchievementText.TierName(_current.Tier)}";
        DrawString(
            font,
            new Vector2(panel.Position.X + 42f, panel.Position.Y + 32f),
            RunUiFormat.FitSingleLine(font, reward, width - 50f, RewardFontSize),
            HorizontalAlignment.Left,
            -1f,
            RewardFontSize,
            new Color(TextMain.R, TextMain.G, TextMain.B, alpha));
    }

    /// <summary>Цвет тира достижения для рамки и глифа.</summary>
    /// <param name="tier">Тир достижения.</param>
    public static Color TierColor(AchievementTier tier) => tier switch
    {
        AchievementTier.Bronze => new Color(0.80f, 0.50f, 0.20f),
        AchievementTier.Silver => new Color(0.75f, 0.80f, 0.85f),
        AchievementTier.Gold => new Color(1.0f, 0.82f, 0.28f),
        AchievementTier.Legendary => new Color(0.80f, 0.42f, 1.0f),
        _ => new Color(0.5f, 0.6f, 0.75f),
    };
}
