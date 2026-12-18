using System;
using System.Collections.Generic;
using DarkSpace.Core.Secrets.CosmeticsLoot;
using DarkSpace.Core.UI;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// PS1-HUD-тост секретных находок: «ОСКОЛОК 2 / 3 · руины», «НАХОДКА: …» или
/// «ПОВТОР НАХОДКИ: … · +N осколков». Сам рисует плашку, обслуживает очередь и затухание.
/// </summary>
/// <remarks>
/// <para>
/// Ввод не перехватывает (<see cref="Control.MouseFilterEnum.Ignore"/>), внешних ассетов и шрифтов
/// нет. Очередь ограничена, чтобы быстрое сканирование не забивало экран; текст и акцент строятся
/// из <see cref="SecretCosmeticsLootEvent"/>, поэтому пустые события не создают тост.
/// </para>
/// <para>
/// Как и тост достижений, плашка живёт в верхней центральной зоне логической сетки 640×480 и
/// масштабируется вместе с HUD, не ломая бесшовный полёт/поверхность.
/// </para>
/// </remarks>
public partial class SecretCosmeticsLootToast : Control
{
    /// <summary>Максимум тостов в очереди (защита от спама быстрым сканированием).</summary>
    public const int MaxQueuedToasts = 6;

    private const float ToastSeconds = 3.4f;
    private const float FadeInSeconds = 0.2f;
    private const float FadeOutSeconds = 0.45f;
    private const float SlideInset = 4f;
    private const float IdleSeconds = 0.2f;
    private const int TitleFontSize = 10;
    private const int SubtitleFontSize = 8;
    private const float GlyphWidth = 30f;

    private static readonly HudRect ToastZone = HudLayoutZones.TopToast;
    private static readonly Color PanelBg = new(0.012f, 0.017f, 0.032f, 0.94f);
    private static readonly Color TextMain = new(0.92f, 0.96f, 1f);

    private readonly Queue<ToastItem> _queue = new();

    private ToastItem? _current;
    private float _elapsed;
    private float _idle;
    private bool _suppressed;

    /// <summary>Временно не рисовать тосты поверх открытой панели; очередь замирает.</summary>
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

    /// <summary>Сколько тостов ждёт в очереди (для тестов и отладки).</summary>
    public int PendingCount => _queue.Count + (_current is null ? 0 : 1);

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ZIndex = 92;
        SetProcess(true);
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (_suppressed)
        {
            return;
        }

        float dt = (float)Math.Clamp(delta, 0.0, 0.1);
        if (_current is null)
        {
            _idle += dt;
            if (_idle >= IdleSeconds && _queue.Count > 0)
            {
                _current = _queue.Dequeue();
                _elapsed = 0f;
                _idle = 0f;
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

    /// <summary>
    /// Ставит в очередь тост по событию лута. Пустые события (сканирование пустого места,
    /// ошибки границ) не создают плашку.
    /// </summary>
    /// <param name="lootEvent">Событие лута.</param>
    /// <returns><see langword="true"/>, если тост добавлен в очередь.</returns>
    public bool Push(SecretCosmeticsLootEvent lootEvent)
    {
        string text = SecretCosmeticsLootHints.ToastText(lootEvent);
        if (text.Length == 0)
        {
            return false;
        }

        return PushText(text, AccentFor(lootEvent.Kind));
    }

    /// <summary>Ставит в очередь произвольный текст с акцентным цветом.</summary>
    /// <param name="text">Текст тоста.</param>
    /// <param name="accent">Цвет рамки и глифа.</param>
    /// <returns><see langword="true"/>, если тост добавлен в очередь.</returns>
    public bool PushText(string text, Color accent)
    {
        if (string.IsNullOrWhiteSpace(text) || _queue.Count >= MaxQueuedToasts)
        {
            return false;
        }

        _queue.Enqueue(new ToastItem(text, accent));
        QueueRedraw();
        return true;
    }

    /// <summary>Очищает очередь и текущий тост.</summary>
    public void Clear()
    {
        _queue.Clear();
        _current = null;
        _elapsed = 0f;
        _idle = 0f;
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (_suppressed || _current is not ToastItem toast)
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
        Color accent = toast.Accent;
        DrawRect(panel, new Color(PanelBg.R, PanelBg.G, PanelBg.B, PanelBg.A * alpha));
        DrawRect(panel, new Color(accent.R, accent.G, accent.B, alpha), false, 2f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(3f, 3f), panel.Size - new Vector2(6f, 6f)),
            new Color(0.2f, 0.32f, 0.42f, 0.7f * alpha),
            false,
            1f);

        float glyphSize = height - 8f;
        var glyphBox = new Rect2(
            panel.Position.X + 5f,
            panel.Position.Y + 4f,
            glyphSize,
            glyphSize);
        DrawRect(glyphBox, new Color(0.03f, 0.05f, 0.08f, 0.95f * alpha));
        DrawRect(glyphBox, new Color(accent.R, accent.G, accent.B, 0.9f * alpha), false, 1f);
        DrawString(
            font,
            new Vector2(glyphBox.Position.X, glyphBox.Position.Y + glyphSize - 5f),
            "◇",
            HorizontalAlignment.Center,
            glyphBox.Size.X,
            Math.Max(9, (int)glyphSize - 8),
            new Color(accent.R, accent.G, accent.B, alpha));

        DrawString(
            font,
            new Vector2(panel.Position.X + GlyphWidth + 6f, panel.Position.Y + height * 0.5f + 3f),
            RunUiFormat.FitSingleLine(font, toast.Text, width - GlyphWidth - 14f, TitleFontSize),
            HorizontalAlignment.Left,
            -1f,
            TitleFontSize,
            new Color(TextMain.R, TextMain.G, TextMain.B, alpha));

        DrawString(
            font,
            new Vector2(panel.Position.X + GlyphWidth + 6f, panel.Position.Y + height - 4f),
            "СЕКРЕТНЫЕ НАХОДКИ · находки не продаются",
            HorizontalAlignment.Left,
            width - GlyphWidth - 14f,
            SubtitleFontSize,
            new Color(accent.R, accent.G, accent.B, 0.85f * alpha));
    }

    private static Color AccentFor(SecretCosmeticsLootDiscoveryKind kind) => kind switch
    {
        SecretCosmeticsLootDiscoveryKind.Fragment => new Color(0f, 0.9f, 0.9f),
        SecretCosmeticsLootDiscoveryKind.Acquired => new Color(0.49f, 0.99f, 0f),
        SecretCosmeticsLootDiscoveryKind.Duplicate => new Color(1f, 0.82f, 0.28f),
        SecretCosmeticsLootDiscoveryKind.AlreadyLooted => new Color(0.5f, 0.6f, 0.75f),
        _ => new Color(0.5f, 0.6f, 0.75f),
    };

    private readonly record struct ToastItem(string Text, Color Accent);
}