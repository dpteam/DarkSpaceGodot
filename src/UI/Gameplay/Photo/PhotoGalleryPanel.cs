using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.Photo;
using DarkSpace.Core.Utils;
using DarkSpace.UI.Gameplay.Hub;
using DarkSpace.UI.Input;
using Godot;
using GodotInput = Godot.Input;

namespace DarkSpace.UI.Gameplay.Photo;

/// <summary>
/// Панель галереи кадров фоторежима (640×480): сетка 3×2 миниатюр, метаданные кадра,
/// текст публикации и действия «в буфер / подпись / убрать».
/// </summary>
/// <remarks>
/// <para>
/// Миниатюры рисуются процедурно из сида мира и имени файла (<see cref="DeterministicRandom"/>):
/// ни PNG, ни внешних текстур панель не читает, поэтому галерея одинаково выглядит на любой
/// платформе и в headless-тестах ядра.
/// </para>
/// <para>
/// Ввод приходит от <c>PhotoModeOverlay</c> через <see cref="HandleInput"/>: панель живёт на том же
/// слое фоторежима и не переключает сцену. Клавиатура: стрелки/WASD — выбор, Enter — текст в буфер,
/// C — подпись, Delete — убрать, PageUp/PageDown — страницы, Esc/O — назад. Мышь: клик — выбор,
/// повторный клик — копирование, колесо — страницы, ПКМ — назад. Геймпад: D-pad/стик — выбор,
/// A — текст, Y — подпись, X — убрать, LB/RB — страницы, B/Start — назад.
/// </para>
/// </remarks>
public partial class PhotoGalleryPanel : Control
{
    private const float DesignWidth = 640f;
    private const float DesignHeight = 480f;
    private const float Margin = 20f;
    private const float HeaderBottom = 52f;
    private const float FooterHeight = 46f;
    private const float ShareHeight = 76f;
    private const float CardGap = 10f;
    private const float CardLabelHeight = 22f;
    private const float ThumbInset = 5f;
    private const float ToastSeconds = 2.6f;
    private const float JoyNavDelay = 0.22f;
    private const float JoyNavThreshold = 0.7f;
    private const int HeaderFontSize = 15;
    private const int SubFontSize = 9;
    private const int LabelFontSize = 8;
    private const int ShareFontSize = 8;
    private const int HintFontSize = 8;
    private const int MaxShareLines = 4;

    private static readonly Color Backdrop = new(0.005f, 0.008f, 0.018f, 0.985f);
    private static readonly Color PanelFill = new(0.014f, 0.024f, 0.043f, 0.94f);
    private static readonly Color SelectedFill = new(0.05f, 0.12f, 0.08f, 0.96f);
    private static readonly Color Accent = new(0.49f, 0.99f, 0.30f, 1f);
    private static readonly Color Cyan = new(0.35f, 0.85f, 0.98f, 1f);
    private static readonly Color TextMain = new(0.86f, 0.93f, 0.98f, 1f);
    private static readonly Color TextDim = new(0.55f, 0.68f, 0.80f, 1f);
    private static readonly Color BorderDim = new(0.20f, 0.32f, 0.42f, 0.75f);

    // Детерминированные палитры миниатюр: подбираются по сиду кадра, а не по системному времени.
    private static readonly Color[] SkyTops =
    {
        new(0.05f, 0.09f, 0.20f),
        new(0.12f, 0.05f, 0.18f),
        new(0.03f, 0.12f, 0.14f),
        new(0.16f, 0.09f, 0.06f),
        new(0.06f, 0.06f, 0.16f),
    };

    private static readonly Color[] SkyBottoms =
    {
        new(0.16f, 0.30f, 0.52f),
        new(0.34f, 0.16f, 0.34f),
        new(0.09f, 0.32f, 0.34f),
        new(0.42f, 0.24f, 0.12f),
        new(0.16f, 0.22f, 0.44f),
    };

    private readonly List<HitCell> _cells = new();
    private PhotoGalleryModel _model = new();
    private float _toastTimer;
    private float _joyCooldown;
    private string _toast = string.Empty;
    private int _hoverIndex = -1;

    /// <summary>Привязывает модель галереи фоторежима (альбом общий с оверлеем).</summary>
    /// <param name="model">Модель галереи.</param>
    public void Bind(PhotoGalleryModel model)
    {
        _model = model ?? throw new ArgumentNullException(nameof(model));
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_model.IsOpen)
        {
            if (Visible)
            {
                Visible = false;
                _hoverIndex = -1;
                QueueRedraw();
            }

            return;
        }

        if (!Visible)
        {
            Visible = true;
        }

        float dt = (float)Math.Max(0.0, delta);
        if (_toastTimer > 0f)
        {
            _toastTimer = MathF.Max(0f, _toastTimer - dt);
            if (_toastTimer <= 0f)
            {
                _toast = string.Empty;
            }
        }

        HandleStickRepeat(dt);
        QueueRedraw();
    }

    /// <summary>
    /// Обрабатывает ввод галереи. Возвращает <see langword="true"/>, если событие использовано
    /// (тогда оверлей гасит его, чтобы фоторежим не реагировал дважды).
    /// </summary>
    /// <param name="event">Событие ввода.</param>
    public bool HandleInput(InputEvent @event)
    {
        if (!_model.IsOpen || @event is null)
        {
            return false;
        }

        switch (@event)
        {
            case InputEventKey key when key.Pressed && !key.Echo:
                Key code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
                HandleKey(code, key.ShiftPressed);
                return true;

            case InputEventMouseMotion:
                _hoverIndex = HitTest(GetLocalMousePosition());
                QueueRedraw();
                return true;

            case InputEventMouseButton button when button.Pressed:
                return HandleMouse(button);

            case InputEventJoypadButton joy when joy.Pressed:
                HandleJoyButton(joy.ButtonIndex);
                return true;

            default:
                return false;
        }
    }

    private void HandleKey(Key code, bool shift)
    {
        switch (code)
        {
            case Key.Escape:
            case Key.F10:
            case Key.O:
                CloseGallery();
                return;

            case Key.Left:
            case Key.A:
                Move(-1, 0);
                return;

            case Key.Right:
            case Key.D:
                Move(1, 0);
                return;

            case Key.Up:
            case Key.W:
                Move(0, -1);
                return;

            case Key.Down:
            case Key.S:
                Move(0, 1);
                return;

            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
                CopyShareText();
                return;

            case Key.C:
                CycleCaption(shift ? -1 : 1);
                return;

            case Key.J:
                CopyAlbumJson();
                return;

            case Key.Delete:
            case Key.Backspace:
                RemoveSelected();
                return;

            case Key.Pageup:
            case Key.Q:
                ChangePage(-1);
                return;

            case Key.Pagedown:
            case Key.E:
                ChangePage(1);
                return;

            case Key.Home:
                SelectByIndex(0);
                return;

            case Key.End:
                SelectByIndex(_model.Count - 1);
                return;
        }
    }

    private bool HandleMouse(InputEventMouseButton button)
    {
        switch (button.ButtonIndex)
        {
            case MouseButton.Left:
                int hit = HitTest(GetLocalMousePosition());
                if (hit < 0)
                {
                    return true;
                }

                if (hit == _model.SelectedIndex)
                {
                    CopyShareText();
                }
                else
                {
                    SelectByIndex(hit);
                }

                return true;

            case MouseButton.Right:
                CloseGallery();
                return true;

            case MouseButton.WheelUp:
                ChangePage(-1);
                return true;

            case MouseButton.WheelDown:
                ChangePage(1);
                return true;

            default:
                return false;
        }
    }

    private void HandleJoyButton(JoyButton button)
    {
        switch (button)
        {
            case JoyButton.B:
            case JoyButton.Start:
            case JoyButton.Back:
                CloseGallery();
                break;

            case JoyButton.A:
                CopyShareText();
                break;

            case JoyButton.X:
                RemoveSelected();
                break;

            case JoyButton.Y:
                CycleCaption(1);
                break;

            case JoyButton.DpadLeft:
                Move(-1, 0);
                break;

            case JoyButton.DpadRight:
                Move(1, 0);
                break;

            case JoyButton.DpadUp:
                Move(0, -1);
                break;

            case JoyButton.DpadDown:
                Move(0, 1);
                break;

            case JoyButton.LeftShoulder:
                ChangePage(-1);
                break;

            case JoyButton.RightShoulder:
                ChangePage(1);
                break;
        }
    }

    private void Move(int deltaX, int deltaY)
    {
        if (_model.MoveSelection(deltaX, deltaY))
        {
            AudioDirector.PlayUi(UiCue.Hover, -8f);
        }
        else
        {
            AudioDirector.PlayUi(UiCue.Denied, -12f);
        }
    }

    private void SelectByIndex(int index)
    {
        if (_model.Select(index))
        {
            AudioDirector.PlayUi(UiCue.Hover, -8f);
        }
    }

    private void ChangePage(int direction)
    {
        bool moved = direction < 0 ? _model.PreviousPage() : _model.NextPage();
        if (moved)
        {
            AudioDirector.PlayUi(UiCue.Click, -8f);
        }
        else
        {
            AudioDirector.PlayUi(UiCue.Denied, -12f);
        }
    }

    private void CycleCaption(int direction)
    {
        if (_model.Count == 0)
        {
            Toast("В АЛЬБОМЕ ПОКА НЕТ КАДРОВ");
            AudioDirector.PlayUi(UiCue.Denied, -10f);
            return;
        }

        if (_model.CycleCaption(_model.SelectedIndex, direction))
        {
            string caption = _model.Selected?.Caption ?? string.Empty;
            Toast(caption.Length == 0 ? "ПОДПИСЬ УБРАНА" : "ПОДПИСЬ: " + caption);
            AudioDirector.PlayUi(UiCue.ToggleOn, -8f);
        }
    }

    private void RemoveSelected()
    {
        if (_model.Count == 0)
        {
            Toast("В АЛЬБОМЕ ПОКА НЕТ КАДРОВ");
            AudioDirector.PlayUi(UiCue.Denied, -10f);
            return;
        }

        if (_model.RemoveSelected())
        {
            Toast("КАДР УБРАН ИЗ АЛЬБОМА (ФАЙЛ НА ДИСКЕ ОСТАЛСЯ)");
            AudioDirector.PlayUi(UiCue.Confirm, -6f);
        }
    }

    private void CopyShareText()
    {
        string text = _model.BuildShareText();
        if (text.Length == 0)
        {
            Toast("В АЛЬБОМЕ ПОКА НЕТ КАДРОВ");
            AudioDirector.PlayUi(UiCue.Denied, -10f);
            return;
        }

        if (IsHeadless())
        {
            Toast("БУФЕР ОБМЕНА НЕДОСТУПЕН В HEADLESS-РЕЖИМЕ");
            AudioDirector.PlayUi(UiCue.Denied, -10f);
            return;
        }

        DisplayServer.ClipboardSet(text);
        Toast("ТЕКСТ КАДРА СКОПИРОВАН В БУФЕР");
        AudioDirector.PlayUi(UiCue.Confirm, -6f);
    }

    private void CopyAlbumJson()
    {
        if (_model.Count == 0)
        {
            Toast("В АЛЬБОМЕ ПОКА НЕТ КАДРОВ");
            AudioDirector.PlayUi(UiCue.Denied, -10f);
            return;
        }

        if (IsHeadless())
        {
            Toast("БУФЕР ОБМЕНА НЕДОСТУПЕН В HEADLESS-РЕЖИМЕ");
            AudioDirector.PlayUi(UiCue.Denied, -10f);
            return;
        }

        DisplayServer.ClipboardSet(_model.ExportJson());
        Toast("JSON АЛЬБОМА СКОПИРОВАН В БУФЕР");
        AudioDirector.PlayUi(UiCue.Confirm, -6f);
    }

    private void CloseGallery()
    {
        _model.Close();
        _toastTimer = 0f;
        _toast = string.Empty;
        _hoverIndex = -1;
        AudioDirector.PlayUi(UiCue.Back, -6f);
        QueueRedraw();
    }

    private void Toast(string text)
    {
        _toast = text;
        _toastTimer = ToastSeconds;
        QueueRedraw();
    }

    private static bool IsHeadless() =>
        string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase)
        || OS.HasFeature("headless");

    private void HandleStickRepeat(float deltaSeconds)
    {
        _joyCooldown = MathF.Max(0f, _joyCooldown - deltaSeconds);
        int deltaX = 0;
        int deltaY = 0;
        foreach (int device in GodotInput.GetConnectedJoypads())
        {
            float x = GodotInput.GetJoyAxis(device, JoyAxis.LeftX);
            float y = GodotInput.GetJoyAxis(device, JoyAxis.LeftY);
            if (float.IsFinite(x) && MathF.Abs(x) > JoyNavThreshold)
            {
                deltaX = MathF.Sign(x) > 0f ? 1 : -1;
            }

            if (float.IsFinite(y) && MathF.Abs(y) > JoyNavThreshold)
            {
                deltaY = MathF.Sign(y) > 0f ? 1 : -1;
            }

            break;
        }

        if (deltaX == 0 && deltaY == 0)
        {
            _joyCooldown = 0f;
            return;
        }

        if (_joyCooldown > 0f)
        {
            return;
        }

        Move(deltaX, deltaY);
        _joyCooldown = JoyNavDelay;
    }

    private int HitTest(Vector2 localPosition)
    {
        EnsureLayout();
        for (int i = 0; i < _cells.Count; i++)
        {
            if (_cells[i].Card.HasPoint(localPosition))
            {
                return _cells[i].Index;
            }
        }

        return -1;
    }

    private void EnsureLayout()
    {
        _cells.Clear();
        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(DesignWidth, DesignHeight);
        }

        float gridTop = HeaderBottom;
        float shareTop = size.Y - FooterHeight - ShareHeight;
        float gridBottom = shareTop - CardGap;
        float gridWidth = size.X - (Margin * 2f);
        if (gridWidth <= 0f || gridBottom <= gridTop)
        {
            return;
        }

        float cardWidth = (gridWidth - (CardGap * (PhotoGalleryCatalog.Columns - 1))) / PhotoGalleryCatalog.Columns;
        float cardHeight = (gridBottom - gridTop - (CardGap * (PhotoGalleryCatalog.Rows - 1))) / PhotoGalleryCatalog.Rows;
        cardHeight = MathF.Min(cardHeight, cardWidth * 0.8f);
        if (cardWidth <= 0f || cardHeight <= CardLabelHeight + (ThumbInset * 2f))
        {
            return;
        }

        int pageStart = _model.PageIndex * PhotoGalleryCatalog.PageSize;
        for (int slot = 0; slot < PhotoGalleryCatalog.PageSize; slot++)
        {
            int index = pageStart + slot;
            if (index >= _model.Count)
            {
                break;
            }

            int column = slot % PhotoGalleryCatalog.Columns;
            int row = slot / PhotoGalleryCatalog.Columns;
            var card = new Rect2(
                Margin + (column * (cardWidth + CardGap)),
                gridTop + (row * (cardHeight + CardGap)),
                cardWidth,
                cardHeight);
            var thumb = new Rect2(
                card.Position + new Vector2(ThumbInset, ThumbInset),
                new Vector2(card.Size.X - (ThumbInset * 2f), card.Size.Y - CardLabelHeight - (ThumbInset * 2f)));
            _cells.Add(new HitCell(card, thumb, index));
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_model.IsOpen)
        {
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        EnsureLayout();
        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(DesignWidth, DesignHeight);
        }

        DrawRect(new Rect2(Vector2.Zero, size), Backdrop);
        DrawString(font, new Vector2(Margin, 32f), "ГАЛЕРЕЯ КАДРОВ", HorizontalAlignment.Left, -1f, HeaderFontSize, TextMain);
        string counter = _model.Count == 0
            ? "0 / " + _model.Capacity
            : $"КАДР {_model.SelectedIndex + 1} / {_model.Count}  ·  СТР. {_model.PageIndex + 1} / {_model.PageCount}";
        DrawString(font, new Vector2(size.X - Margin - 280f, 30f), counter, HorizontalAlignment.Right, 280f, SubFontSize, TextDim);
        DrawRect(new Rect2(Margin, 42f, size.X - (Margin * 2f), 1f), BorderDim);

        if (_model.Count == 0)
        {
            DrawEmptyState(font, size);
        }
        else
        {
            for (int i = 0; i < _cells.Count; i++)
            {
                DrawCard(font, _cells[i]);
            }
        }

        DrawShareBox(font, size);
        DrawFooter(font, size);
        DrawToast(font, size);
    }

    private void DrawEmptyState(Font font, Vector2 size)
    {
        float centerY = (HeaderBottom + size.Y - FooterHeight - ShareHeight) * 0.5f;
        const string title = "АЛЬБОМ ПУСТ";
        const string hint = "СДЕЛАЙТЕ КАДР: ENTER / ЛКМ / A В ФОТОРЕЖИМЕ";
        Vector2 titleSize = font.GetStringSize(title, HorizontalAlignment.Left, -1f, 14);
        DrawString(font, new Vector2((size.X - titleSize.X) * 0.5f, centerY), title, HorizontalAlignment.Left, -1f, 14, TextDim);
        Vector2 hintSize = font.GetStringSize(hint, HorizontalAlignment.Left, -1f, 9);
        DrawString(font, new Vector2((size.X - hintSize.X) * 0.5f, centerY + 22f), hint, HorizontalAlignment.Left, -1f, 9, BorderDim);
    }

    private void DrawCard(Font font, HitCell cell)
    {
        PhotoAlbumEntry entry = _model.Entries[cell.Index];
        bool selected = cell.Index == _model.SelectedIndex;
        bool hover = cell.Index == _hoverIndex;
        DrawRect(cell.Card, selected ? SelectedFill : PanelFill);
        DrawThumbnail(cell.Thumb, entry);
        if (selected)
        {
            DrawRect(cell.Card, Accent, false, 2f);
        }
        else if (hover)
        {
            DrawRect(cell.Card, Cyan, false, 1.5f);
        }
        else
        {
            DrawRect(cell.Card, BorderDim, false, 1f);
        }

        float labelTop = cell.Card.Position.Y + cell.Card.Size.Y - CardLabelHeight;
        DrawRect(new Rect2(cell.Card.Position.X, labelTop, cell.Card.Size.X, CardLabelHeight), new Color(0.008f, 0.014f, 0.028f, 0.92f));
        string place = StationHubUiTheme.FitSingleLine(font, entry.Place, cell.Card.Size.X - 10f, LabelFontSize);
        DrawString(font, new Vector2(cell.Card.Position.X + 5f, labelTop + 10f), place, HorizontalAlignment.Left, -1f, LabelFontSize, selected ? TextMain : TextDim);
        string meta = PhotoPoseCatalog.ShortLabel(entry.Pose) + " · " + entry.TimeLabel;
        meta = StationHubUiTheme.FitSingleLine(font, meta, cell.Card.Size.X - 10f, LabelFontSize - 1);
        DrawString(font, new Vector2(cell.Card.Position.X + 5f, labelTop + 19f), meta, HorizontalAlignment.Left, -1f, LabelFontSize - 1, selected ? Cyan : BorderDim);
    }

    private void DrawThumbnail(Rect2 thumb, PhotoAlbumEntry entry)
    {
        if (thumb.Size.X <= 2f || thumb.Size.Y <= 2f)
        {
            return;
        }

        DrawRect(thumb, new Color(0.01f, 0.015f, 0.03f));
        ulong seed = SeedHelper.Combine(entry.WorldSeed, SeedHelper.FromString(entry.FileName));
        var random = new DeterministicRandom(seed);
        int palette = random.NextInt(SkyTops.Length);
        Color top = SkyTops[palette];
        Color bottom = SkyBottoms[palette];

        // Небо: пять полос вместо дорогого градиента — дешёво для LowSpec.
        const int bands = 5;
        float bandHeight = thumb.Size.Y / bands;
        for (int i = 0; i < bands; i++)
        {
            Color band = top.Lerp(bottom, (i + 0.5f) / bands);
            DrawRect(new Rect2(thumb.Position.X, thumb.Position.Y + (i * bandHeight), thumb.Size.X, bandHeight + 0.5f), band);
        }

        // Звёзды.
        int stars = 9 + random.NextInt(8);
        for (int i = 0; i < stars; i++)
        {
            float x = thumb.Position.X + 2f + (random.NextFloat() * MathF.Max(1f, thumb.Size.X - 4f));
            float y = thumb.Position.Y + 2f + (random.NextFloat() * MathF.Max(1f, thumb.Size.Y - 4f));
            float alpha = 0.35f + (random.NextFloat() * 0.55f);
            DrawRect(new Rect2(x, y, 1f, 1f), new Color(0.9f, 0.95f, 1f, alpha));
        }

        // Планета: центр и радиус ограничены прямоугольником миниатюры (у Control нет клиппинга в _Draw).
        float planetRadius = thumb.Size.Y * (0.14f + (random.NextFloat() * 0.12f));
        float planetX = thumb.Position.X + planetRadius + (random.NextFloat() * MathF.Max(1f, thumb.Size.X - (planetRadius * 2f)));
        float planetY = thumb.Position.Y + planetRadius + (random.NextFloat() * MathF.Max(1f, thumb.Size.Y - (planetRadius * 2.4f)));
        uint planetRgb = PhotoFrameCatalog.FindSticker(PhotoStickerKind.Planet)?.Rgb ?? 0x8CC8FF;
        Color planetColor = ToColor(planetRgb, 0.55f + (random.NextFloat() * 0.25f));
        DrawCircle(new Vector2(planetX, planetY), planetRadius, planetColor);
        if (random.NextFloat() > 0.5f)
        {
            DrawArc(
                new Vector2(planetX, planetY),
                planetRadius * 1.5f,
                MathF.PI * 0.12f,
                MathF.PI * 0.88f,
                16,
                ToColor(planetRgb, 0.45f),
                1.2f);
        }

        // Корабль-силуэт.
        float shipX = thumb.Position.X + (thumb.Size.X * 0.7f);
        float shipY = thumb.Position.Y + (thumb.Size.Y * 0.66f);
        float shipScale = MathF.Max(3f, thumb.Size.Y * 0.08f);
        DrawColoredPolygon(new[]
        {
            new Vector2(shipX, shipY - shipScale),
            new Vector2(shipX + (shipScale * 0.7f), shipY + (shipScale * 0.8f)),
            new Vector2(shipX - (shipScale * 0.7f), shipY + (shipScale * 0.8f)),
        }, new Color(0.80f, 0.88f, 0.95f, 0.85f));

        // Колобок в позе кадра — процедурный значок в углу миниатюры.
        float bodyRadius = MathF.Max(4f, thumb.Size.Y * 0.10f);
        var bodyCenter = new Vector2(thumb.Position.X + bodyRadius + 6f, thumb.Position.Y + thumb.Size.Y - bodyRadius - 6f);
        Color poseColor = ToColor(PhotoPoseCatalog.Rgb(entry.Pose), 0.92f);
        DrawCircle(bodyCenter, bodyRadius, poseColor);
        DrawCircle(bodyCenter + new Vector2(-bodyRadius * 0.34f, -bodyRadius * 0.18f), MathF.Max(1f, bodyRadius * 0.18f), new Color(0.04f, 0.05f, 0.08f, 0.9f));
        DrawCircle(bodyCenter + new Vector2(bodyRadius * 0.34f, -bodyRadius * 0.18f), MathF.Max(1f, bodyRadius * 0.18f), new Color(0.04f, 0.05f, 0.08f, 0.9f));

        // Тонкий контур рамки кадра, чтобы стиль читался и в альбоме.
        PhotoFrameDefinition? frame = PhotoFrameCatalog.FindFrame(entry.Frame);
        if (frame is not null && frame.Index != (int)PhotoFrameStyle.None)
        {
            DrawRect(thumb.Grow(-2f), ToColor(frame.Rgb, 0.35f), false, 1f);
        }
    }

    private void DrawShareBox(Font font, Vector2 size)
    {
        float shareTop = size.Y - FooterHeight - ShareHeight;
        var box = new Rect2(Margin, shareTop, size.X - (Margin * 2f), ShareHeight);
        DrawRect(box, PanelFill);
        DrawRect(box, BorderDim, false, 1f);
        DrawRect(new Rect2(box.Position, new Vector2(3f, box.Size.Y)), Cyan);
        DrawString(font, new Vector2(box.Position.X + 12f, box.Position.Y + 16f), "ТЕКСТ ПУБЛИКАЦИИ", HorizontalAlignment.Left, -1f, 8, Cyan);

        string share = _model.BuildShareText();
        if (share.Length == 0)
        {
            DrawString(
                font,
                new Vector2(box.Position.X + 12f, box.Position.Y + 34f),
                "ВЫБЕРИТЕ КАДР — ENTER / A СКОПИРУЕТ ТЕКСТ В БУФЕР",
                HorizontalAlignment.Left,
                -1f,
                8,
                TextDim);
            return;
        }

        string fitted = RunUiFormat.FitMultiline(font, share, box.Size.X - 24f, ShareFontSize, MaxShareLines, out int lineCount);
        DrawMultilineString(
            font,
            new Vector2(box.Position.X + 12f, box.Position.Y + 29f),
            fitted,
            HorizontalAlignment.Left,
            box.Size.X - 24f,
            ShareFontSize,
            Math.Max(1, lineCount),
            TextMain);
    }

    private void DrawFooter(Font font, Vector2 size)
    {
        bool pad = Controls.HintDevice != InputDeviceKind.KeyboardMouse;
        string hint = pad
            ? "D-PAD/СТИК — ВЫБОР · A — ТЕКСТ В БУФЕР · Y — ПОДПИСЬ · X — УБРАТЬ\nLB/RB — СТРАНИЦА · B/START — НАЗАД"
            : "СТРЕЛКИ/WASD — ВЫБОР · ENTER — ТЕКСТ В БУФЕР · C — ПОДПИСЬ · DEL — УБРАТЬ · J — JSON\n"
                + "PAGEUP/PAGEDOWN — СТРАНИЦА · КОЛЕСО — СТРАНИЦА · ESC/O — НАЗАД";
        DrawMultilineString(
            font,
            new Vector2(Margin, size.Y - FooterHeight + 16f),
            hint,
            HorizontalAlignment.Left,
            size.X - (Margin * 2f),
            HintFontSize,
            2,
            TextDim);
    }

    private void DrawToast(Font font, Vector2 size)
    {
        if (_toastTimer <= 0f || _toast.Length == 0)
        {
            return;
        }

        float fade = Mathf.Clamp(_toastTimer * 2f, 0f, 1f);
        const int fontSize = 10;
        Vector2 measured = font.GetStringSize(_toast, HorizontalAlignment.Left, -1f, fontSize);
        float width = Mathf.Clamp(measured.X + 30f, 220f, size.X - 60f);
        const float height = 30f;
        float x = (size.X - width) * 0.5f;
        float y = size.Y - FooterHeight - ShareHeight - height - 10f;
        var box = new Rect2(x, y, width, height);
        DrawRect(box, new Color(0.012f, 0.02f, 0.04f, 0.96f * fade));
        DrawRect(box, new Color(Accent.R, Accent.G, Accent.B, 0.85f * fade), false, 1.5f);
        DrawString(
            font,
            new Vector2(x + 15f, y + 20f),
            StationHubUiTheme.FitSingleLine(font, _toast, width - 30f, fontSize),
            HorizontalAlignment.Left,
            -1f,
            fontSize,
            new Color(1f, 1f, 1f, fade));
    }

    private static Color ToColor(uint rgb, float alpha) => new(
        ((rgb >> 16) & 0xFF) / 255f,
        ((rgb >> 8) & 0xFF) / 255f,
        (rgb & 0xFF) / 255f,
        alpha);

    private readonly record struct HitCell(Rect2 Card, Rect2 Thumb, int Index);
}